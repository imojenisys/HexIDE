using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Avalonia.Input;
using Avalonia.Labs.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Serilog;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Profiles;

namespace HexIDE.Keymaps;

public sealed class KeymapService : IKeymapService
{
    // Commands are static, so menu observers follow changes from any service instance.
    internal static event Action? GesturesChanged;

    private readonly Dictionary<string, IReadOnlyList<KeyGesture>> _defaults;
    private readonly string _overridesPath;
    private readonly bool _isWindows;
    private Dictionary<string, IReadOnlyList<KeyGesture>>? _activeBaseline;
    private IReadOnlyList<BindingMove> _baselineMoves = [];
    private IReadOnlyList<BindingMove> _effectiveMoves = [];
    private Action? _reportNextMove;
    private bool _migrationNoticeShowing;

    private readonly Dictionary<string, string> _packPaths = new(StringComparer.OrdinalIgnoreCase);

    private sealed record BindingMove(string Retired, string Command, KeyGesture Gesture)
    {
        public string Id => $"{Retired}:{Gesture}";
    }

    public string ActiveKeymap { get; private set; } = "Default";

    public bool HasProfileKeymap { get; private set; }

    public IReadOnlyList<string> AvailableKeymaps { get; }

    public KeymapService() : this(HexIDE.IDE.UserDataPath.For("keymaps")) { }

    internal KeymapService(string packDirectory) : this(packDirectory, OperatingSystem.IsWindows()) { }

    internal KeymapService(string packDirectory, bool isWindows)
    {
        _isWindows = isWindows;
        _overridesPath = Path.Combine(packDirectory, "overrides", "bindings.json");
        var names = new List<string> { "Default", "VB6" };
        try
        {
            if (!Static.IsRecoveryMode && Directory.Exists(packDirectory))
            {
                foreach (var path in Directory.EnumerateFiles(packDirectory, "*.json")
                             .OrderBy(path => path, StringComparer.Ordinal))
                {
                    var name = Path.GetFileNameWithoutExtension(path);
                    if (names.Contains(name, StringComparer.OrdinalIgnoreCase))
                        continue;
                    _packPaths.Add(name, path);
                    names.Add(name);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "KeymapService: Failed to discover keymaps in '{Directory}'", packDirectory);
        }
        AvailableKeymaps = names.AsReadOnly();

        // Snapshot factory defaults before any Apply() call.
        // Must happen before the first Apply(), guaranteed by DI construction order.
        _defaults = new Dictionary<string, IReadOnlyList<KeyGesture>>(CommandKeyMapping.Table.Count);
        foreach (var (name, cmd) in CommandKeyMapping.Table)
            _defaults[name] = name == nameof(ApplicationCommands.BreakProjectCommand)
                ? cmd.Gestures.Where(g => g.Key != Key.Cancel || !cmd.Gestures.Contains(
                    new KeyGesture(Key.Pause, g.KeyModifiers))).ToArray()
                : [..cmd.Gestures];
    }

    internal void Apply(ProfileSnapshot profile, SettingsService settings)
    {
        if (profile.Keymap is not { } payload || settings.HasExplicitKeymapChoice)
        {
            Apply(settings.ActiveKeymap);
            return;
        }

        var moves = new List<BindingMove>();
        var (pack, bindings) = PrepareProfileKeymap(profile.Source, payload, moves);
        foreach (var (name, command) in CommandKeyMapping.Table)
        {
            command.Gestures.Clear();
            foreach (var gesture in bindings.TryGetValue(name, out var binding) ? binding : _defaults[name])
                command.Gestures.Add(gesture);
        }
        HasProfileKeymap = true;
        ActiveKeymap = pack.Name;
        CompleteApply(moves);
    }

    internal static (KeymapPackRecord Pack, Dictionary<string, IReadOnlyList<KeyGesture>> Bindings)
        PrepareProfileKeymap(string source, ProfilePayload payload) => PrepareProfileKeymap(source, payload, null);

    private static (KeymapPackRecord Pack, Dictionary<string, IReadOnlyList<KeyGesture>> Bindings)
        PrepareProfileKeymap(string source, ProfilePayload payload, List<BindingMove>? moves)
    {
        try
        {
            var pack = payload.Content.Deserialize(KeymapJsonContext.Default.KeymapPackRecord) ?? throw new JsonException();
            var bindings = ReadBindings(pack, moves, name =>
                Log.Warning("KeymapService: Unknown command '{Name}' in bundle '{Source}', file '{File}'",
                    name, source, payload.File));
            return (pack, bindings);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException or InvalidOperationException)
        {
            throw new ProfileLoadException(source, payload.File, ProfileError.InvalidPayload, ex);
        }
    }

    public void Apply(string keymapName)
    {
        HasProfileKeymap = false;
        ActiveKeymap = keymapName;

        // Step 1: Reset all commands to factory defaults.
        foreach (var (name, cmd) in CommandKeyMapping.Table)
        {
            cmd.Gestures.Clear();
            foreach (var g in _defaults[name])
                cmd.Gestures.Add(g);
        }

        var moves = new List<BindingMove>();
        if (keymapName == "Default")
        {
            Log.Debug("KeymapService: Applied Default keymap (factory gestures restored)");
            CompleteApply(moves);
            return;
        }

        try
        {
            using var stream = _packPaths.TryGetValue(keymapName, out var path)
                ? File.OpenRead(path)
                : keymapName == "VB6"
                    ? AssetLoader.Open(new Uri("avares://HexIDE/Keymaps/Packs/VB6.json"))
                    : throw new InvalidOperationException($"Unknown keymap '{keymapName}'.");
            var pack = JsonSerializer.Deserialize(stream, KeymapJsonContext.Default.KeymapPackRecord)
                       ?? throw new InvalidOperationException($"Keymap pack '{keymapName}' deserialized to null.");

            var bindings = ReadBindings(pack, moves, name =>
                Log.Warning("KeymapService: Unknown command '{Name}' in pack '{Pack}'", name, keymapName));
            ApplyBindings(bindings);

            // Step 2: Conflict scan — warn if any gesture is claimed by more than one command.
            var conflicts = CommandKeyMapping.Table
                .Where(kvp => kvp.Value.Gestures.Count > 0)
                .SelectMany(kvp => kvp.Value.Gestures.Select(g => (Gesture: g.ToString(), Command: kvp.Key)))
                .GroupBy(x => x.Gesture)
                .Where(g => g.Count() > 1);

            foreach (var conflict in conflicts)
                Log.Warning("KeymapService: Gesture '{Gesture}' is bound to multiple commands: {Commands}",
                    conflict.Key, string.Join(", ", conflict.Select(x => x.Command)));

            Log.Debug("KeymapService: Applied keymap '{Name}'", keymapName);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "KeymapService: Failed to apply keymap '{Name}', reverting to Default", keymapName);
            ActiveKeymap = "Default";
            Apply("Default");
            return;
        }

        CompleteApply(moves);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<KeyGesture>> GetPackBindings(string keymapName)
    {
        if (keymapName == ActiveKeymap && _activeBaseline is not null)
            return new Dictionary<string, IReadOnlyList<KeyGesture>>(_activeBaseline);
        var result = new Dictionary<string, IReadOnlyList<KeyGesture>>(_defaults);
        if (keymapName == "Default") return result;
        using var stream = _packPaths.TryGetValue(keymapName, out var path)
            ? File.OpenRead(path)
            : keymapName == "VB6"
                ? AssetLoader.Open(new Uri("avares://HexIDE/Keymaps/Packs/VB6.json"))
                : throw new InvalidOperationException($"Unknown keymap '{keymapName}'.");
        var pack = JsonSerializer.Deserialize(stream, KeymapJsonContext.Default.KeymapPackRecord)
                   ?? throw new JsonException();
        foreach (var (name, gestures) in ReadBindings(pack))
            result[name] = gestures;
        return result;
    }

    public IReadOnlyDictionary<string, string> LoadOverrides() => LoadOverrides(preserveRetiredNames: false);

    IReadOnlyDictionary<string, string> IKeymapService.LoadOverridesForEditing() => LoadOverrides(preserveRetiredNames: true);

    private IReadOnlyDictionary<string, string> LoadOverrides(bool preserveRetiredNames)
    {
        if (Static.IsRecoveryMode || !File.Exists(_overridesPath)) return new Dictionary<string, string>();
        try { return ParseOverrides(File.ReadAllText(_overridesPath), preserveRetiredNames); }
        catch (Exception ex)
        {
            Log.Warning(ex, "KeymapService: Failed to read overrides '{Path}'", _overridesPath);
            return new Dictionary<string, string>();
        }
    }

    internal static Dictionary<string, string> ParseOverrides(string json, bool preserveRetiredNames = false)
    {
        var pack = JsonSerializer.Deserialize(json, KeymapJsonContext.Default.KeymapPackRecord)
                   ?? throw new JsonException();
        if (pack.Bindings is null) throw new JsonException();
        return ReadBindings(pack, preserveRetiredNames: preserveRetiredNames).ToDictionary(pair => pair.Key,
            pair => pair.Value.Count == 0 ? "" : pair.Value[0].ToString());
    }

    internal static string SerializeOverrides(IReadOnlyDictionary<string, string> bindings) =>
        JsonSerializer.Serialize(new KeymapPackRecord("Overrides", null, new(bindings)),
            new KeymapJsonContext(new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).KeymapPackRecord);

    public void SaveOverrides(IReadOnlyDictionary<string, string> bindings)
    {
        if (!Static.IsRecoveryMode)
            AtomicFileWriter.WriteRecoverableText(_overridesPath, SerializeOverrides(bindings));
    }

    public void RefreshOverrides()
    {
        if (_activeBaseline is not null)
            foreach (var (name, gestures) in _activeBaseline)
            {
                var command = CommandKeyMapping.Table[name];
                command.Gestures.Clear();
                foreach (var gesture in gestures) command.Gestures.Add(gesture);
            }
        CompleteApply(_baselineMoves);
    }

    private void CompleteApply(IReadOnlyList<BindingMove> moves)
    {
        // Keep shadowed pack moves so they can be reported if an override is removed.
        _baselineMoves = moves;
        _activeBaseline = CommandKeyMapping.Table.ToDictionary(p => p.Key,
            p => (IReadOnlyList<KeyGesture>)p.Value.Gestures.ToArray());
        _effectiveMoves = ApplyUserOverrides(moves);
        // Windows sends VK_CANCEL for Ctrl+Break; keep this derived alias out of the editable baseline.
        var gestures = ApplicationCommands.BreakProjectCommand.Gestures;
        var cancel = new KeyGesture(Key.Cancel, KeyModifiers.Control);
        if (_isWindows && gestures.Contains(new KeyGesture(Key.Pause, KeyModifiers.Control)) && !gestures.Contains(cancel))
            gestures.Add(cancel);
        _reportNextMove?.Invoke();
        GesturesChanged?.Invoke();
    }

    private IReadOnlyList<BindingMove> ApplyUserOverrides(IReadOnlyList<BindingMove> moves)
    {
        if (Static.IsRecoveryMode || !File.Exists(_overridesPath))
            return moves;

        try
        {
            using var stream = File.OpenRead(_overridesPath);
            var pack = JsonSerializer.Deserialize(stream, KeymapJsonContext.Default.KeymapPackRecord)
                       ?? throw new JsonException();
            var overrideMoves = new List<BindingMove>();
            var bindings = ReadBindings(pack, overrideMoves, name =>
                Log.Warning("KeymapService: Unknown command '{Name}' in overrides '{Path}'", name, _overridesPath));
            // Validate every binding before changing any command.
            ApplyBindings(bindings);
            return [..moves.Where(move => !bindings.ContainsKey(move.Command)), ..overrideMoves];
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "KeymapService: Failed to apply user overrides '{Path}', keeping selected pack", _overridesPath);
            return moves;
        }
    }

    private static Dictionary<string, IReadOnlyList<KeyGesture>> ReadBindings(KeymapPackRecord pack,
        List<BindingMove>? moves = null, Action<string>? unknown = null, bool preserveRetiredNames = false)
    {
        var result = new Dictionary<string, IReadOnlyList<KeyGesture>>();
        if (pack.Bindings is null) return result;
        foreach (var (name, value) in pack.Bindings)
        {
            var command = CommandKeyMapping.ResolveName(name);
            if (!CommandKeyMapping.Table.ContainsKey(command))
            {
                unknown?.Invoke(name);
                continue;
            }
            var gesture = string.IsNullOrEmpty(value) ? null : KeyGesture.Parse(value);
            // The replacement's own binding takes precedence within the same layer.
            if (command != name && pack.Bindings.ContainsKey(command)) continue;
            result[preserveRetiredNames ? name : command] = gesture is null ? [] : [gesture];
            if (command != name && gesture is not null)
                moves?.Add(new BindingMove(name, command, gesture));
        }
        return result;
    }

    private static void ApplyBindings(Dictionary<string, IReadOnlyList<KeyGesture>> bindings)
    {
        foreach (var (name, gestures) in bindings)
        {
            var command = CommandKeyMapping.Table[name];
            command.Gestures.Clear();
            foreach (var gesture in gestures) command.Gestures.Add(gesture);
        }
    }

    internal void ReportMigrationNoticesTo(SettingsService settings, IStatusBarService status,
        ILocalizationService localization, InputElement? shell = null)
    {
        _reportNextMove = () =>
        {
            if (_migrationNoticeShowing ||
                _effectiveMoves.FirstOrDefault(move => !settings.HasKeymapMigrationNotice(move.Id) &&
                    (shell is null || WinsShellGesture(shell, move))) is not { } move)
                return;
            var format = localization.GetString("Str.StatusBar.KeyBindingMoved");
            var message = string.Format(format, move.Gesture,
                CommandDisplayNames.DisplayName(move.Command, localization.GetString));
            var dwell = TimeSpan.FromSeconds(10);
            _migrationNoticeShowing = true;
            status.SetTemporaryMessage(message, dwell);
            DispatcherTimer.RunOnce(() =>
            {
                _migrationNoticeShowing = false;
                _reportNextMove?.Invoke();
            }, dwell);
            Log.Information("KeymapService: Moved shortcut {Gesture} from {Retired} to {Command}",
                move.Gesture.ToString(), move.Retired, move.Command);
            settings.RecordKeymapMigrationNotices([move.Id]);
        };
        _reportNextMove();
    }

    private static bool WinsShellGesture(InputElement shell, BindingMove move)
    {
        var winner = CommandManager.FindGestureCommand(shell, new KeyEventArgs
        {
            Key = move.Gesture.Key,
            KeyModifiers = move.Gesture.KeyModifiers
        });
        if (winner == CommandKeyMapping.Table[move.Command])
            return true;

        // Earlier shell bindings can still own the shortcut. Leave the move pending so a later
        // keymap change that clears the conflict can announce it.
        Log.Information("KeymapService: Moved shortcut {Gesture} from {Retired} to {Command} loses shell key routing to {Winner}",
            move.Gesture.ToString(), move.Retired, move.Command, winner?.Name);
        return false;
    }
}
