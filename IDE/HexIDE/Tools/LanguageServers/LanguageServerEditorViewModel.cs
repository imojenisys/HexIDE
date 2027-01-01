using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HexIDE.Localization;
using HexIDE.Lsp;

namespace HexIDE.Tools.LanguageServers;

public sealed class LanguageServerFieldViewModel : ObservableObject
{
    private string _text;
    public string Name { get; }
    public bool IsJson { get; }
    public bool IsReadOnly { get; }
    public string Original { get; private set; }
    private readonly string[] _allowed;
    private IReadOnlyList<string> _choices = [];
    public IReadOnlyList<string> Choices { get => _choices; private set => SetProperty(ref _choices, value); }
    public bool IsKnownChoice => _allowed.Length == 0 || _allowed.Contains(Text.Trim(), StringComparer.OrdinalIgnoreCase);
    public IEnumerable<string> AllowedChoices => _allowed.Skip(1);
    public bool HasChoices => Choices.Count > 0;
    private bool _isVisible = true;
    public bool IsVisible { get => _isVisible; internal set => SetProperty(ref _isVisible, value); }
    public string Text { get => _text; set => SetProperty(ref _text, value ?? ""); }

    public LanguageServerFieldViewModel(string name, string text, bool json, bool readOnly)
    {
        Name = name;
        Original = _text = text;
        IsJson = json;
        IsReadOnly = readOnly;
        string[] choices = name switch
        {
            "transport" => ["", "stdio", "pipe", "websocket", "tcp"],
            "pipeRole" or "websocketRole" or "tcpRole" => ["", "connect", "listen"],
            "trace" => ["", "off", "messages", "verbose"],
            _ => [],
        };
        _allowed = choices;
        Choices = ChoicesWith(text);
    }

    private IReadOnlyList<string> ChoicesWith(string text) =>
        _allowed.Length > 0 && !_allowed.Contains(text, StringComparer.Ordinal) ? [.. _allowed, text] : _allowed;

    /// <summary>Whether the person has changed it here.</summary>
    internal bool IsEdited => Text != Original;

    /// <summary>The file has it no longer, so saving writes it whatever it is.</summary>
    internal void PutBack() => Original = "";

    /// <summary>The file has <paramref name="text"/> now. What the person changed here stays.</summary>
    internal void TakeFromFile(string text)
    {
        var shown = IsEdited ? Text : text;
        Original = text;
        if (shown == Text) return;
        Choices = ChoicesWith(shown);
        Text = shown;
    }
}

/// <summary>A field form over a snapshot of the file. Only changed values are written back. Where the file has changed when they are, the form takes its new
/// values over and asks to save again (#8844).</summary>
public sealed partial class LanguageServerEditorViewModel : ObservableObject
{
    private readonly LanguageServerEditorStore _store;
    private readonly ILocalizationService _localization;
    private readonly ILspWorkspace? _workspace;
    private string _original;
    private readonly string? _id;
    private bool _customise;
    private string? _inheritedTransport;
    private readonly Action _close;
    private string? _updated;
    private LanguageServerEntry? _entry;
    private string _problems = "";
    private string _fileNotice = "";
    private string _preview = "";
    private readonly Dictionary<string, string> _takenFromFile = new(StringComparer.Ordinal);
    private bool _canSave;

    public ObservableCollection<LanguageServerFieldViewModel> Fields { get; } = [];
    public string Problems
    {
        get => _problems;
        private set => SetProperty(ref _problems, string.Join(Environment.NewLine, new[] { _fileNotice, value }.Where(part => part.Length > 0)));
    }

    /// <summary>The place for <see cref="Problems"/> and <see cref="Preview"/>, with room for both while it's said that the file has changed.</summary>
    public double SummaryHeight => _fileNotice.Length > 0 ? 200 : 72;
    public string Preview { get => _preview; private set => SetProperty(ref _preview, value); }
    public bool CanSave { get => _canSave; private set { SetProperty(ref _canSave, value); SaveCommand.NotifyCanExecuteChanged(); } }

    private static readonly HashSet<string> JsonFields = new(StringComparer.Ordinal)
    {
        "extensions", "arguments", "environment", "initializationOptions", "settings", "priority", "enabled",
        "capture.envelopeEntries", "capture.prologueEntries", "capture.payloadBytesPerConnection", "capture.frameBytes",
        "workspaceArtifact.settings", "workspaceArtifact.restartOnChange", "projectImport.arguments",
    };

    public LanguageServerEditorViewModel(LanguageServerEditorStore store, ILocalizationService localization,
        ILspWorkspace? workspace, string? id, bool customise, Action close)
    {
        _store = store;
        _localization = localization;
        _workspace = workspace;
        _original = store.Read();
        _id = id;
        _customise = customise;
        _close = close;
        var source = id is null ? "{}" : customise
            ? JsonSerializer.Serialize(store.Defaults.Single(e => e.Id == id), LanguageServerConfigJsonContext.Default.LanguageServerEntry)
            : store.UserEntry(_original, id) ?? "{}";
        _inheritedTransport = InheritedTransport(source);
        foreach (var (name, text) in ValuesOf(source))
        {
            var field = new LanguageServerFieldViewModel(name, text, JsonFields.Contains(name), name == "id" && id is not null);
            field.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(LanguageServerFieldViewModel.Text) && !_taking) Validate(); };
            Fields.Add(field);
        }
        Validate();
    }

    private string? InheritedTransport(string source)
    {
        using var document = LanguageServerEditorStore.Parse(source);
        return document.RootElement.TryGetProperty("transport", out _) ? null : _store.Defaults.FirstOrDefault(e => e.Id == _id)?.Transport;
    }

    private static List<(string Name, string Text)> ValuesOf(string source)
    {
        using var document = LanguageServerEditorStore.Parse(source);
        var values = new List<(string, string)>();
        foreach (var name in new[]
        {
            "id", "extensions", "languageId", "transport", "command", "arguments", "environment",
            "workingDirectory", "pipeName", "pipeRole", "endpoint", "tcpRole", "websocketRole", "displayName", "initializationOptions", "settings", "trace",
            "priority", "enabled", "capture.envelopeEntries", "capture.prologueEntries", "capture.payloadBytesPerConnection",
            "capture.frameBytes", "workspaceArtifact.path", "workspaceArtifact.provider", "workspaceArtifact.settings",
            "workspaceArtifact.restartOnChange", "projectImport.command", "projectImport.arguments",
        })
        {
            var value = document.RootElement;
            foreach (var part in name.Split('.'))
                value = value.ValueKind == JsonValueKind.Object && value.TryGetProperty(part, out var nested) ? nested : default;
            values.Add((name, value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? ""
                : JsonFields.Contains(name) || value.ValueKind != JsonValueKind.String ? value.GetRawText() : value.GetString() ?? ""));
        }
        return values;
    }

    private bool _taking;

    /// <summary>
    /// Another program has changed the file. What it did to this entry comes into the form, but for the fields the person has changed here, and the notice names those that
    /// are different in both. Nothing is written until they save again, and see the command as it is now.
    /// </summary>
    private void TakeOver(string text)
    {
        if (RejectionOf(text) is { } problem)
        {
            // Not a file to put anything in. Once it's mended, the same Save goes on.
            Problems = problem;
            return;
        }
        var entry = _id is null ? null : _store.UserEntry(text, _id);
        var notice = _localization.GetString("Str.Tool.LanguageServers.Editor.FileChanged");
        _taking = true;
        try
        {
            _original = text;
            if (entry is not null)
            {
                _customise = false;
                _inheritedTransport = InheritedTransport(entry);
                var different = new List<string>();
                foreach (var (field, now) in Fields.Zip(ValuesOf(entry).Select(value => value.Text)))
                {
                    if (now == field.Original) continue;
                    if (field.IsEdited && field.Text != now) different.Add($"{field.Name}: {now}");
                    else if (!field.IsEdited) _takenFromFile[field.Name] = now;
                    field.TakeFromFile(now);
                }
                if (different.Count > 0)
                    notice += Environment.NewLine + string.Format(_localization.GetString("Str.Tool.LanguageServers.Editor.FileChangedFields"),
                        string.Join(Environment.NewLine, different));
            }
            else if (_id is not null && !_customise)
            {
                // Saving puts it back, whole.
                foreach (var field in Fields) field.PutBack();
                notice = _localization.GetString("Str.Tool.LanguageServers.Editor.FileLostEntry");
            }
        }
        finally { _taking = false; }
        _fileNotice = notice;
        OnPropertyChanged(nameof(SummaryHeight));
        Validate();
    }

    /// <summary>
    /// Whether the command that's about to be saved may count as one the person has seen. One that came in with the change from outside doesn't: it's told of at the next start,
    /// as it would have been without this form.
    /// </summary>
    private bool IsOwnCommand => !Fields.Any(shown => _takenFromFile.TryGetValue(shown.Name, out var taken) && taken == shown.Text
        && shown.Name is "transport" or "command" or "arguments" or "pipeName" or "pipeRole" or "endpoint" or "tcpRole" or "websocketRole");

    internal void LanguageChanged() => Validate();

    private void Validate()
    {
        var transportField = Fields.Single(f => f.Name == "transport");
        var transport = (string.IsNullOrWhiteSpace(transportField.Text)
            ? _inheritedTransport : transportField.Text)?.Trim().ToLowerInvariant();
        foreach (var field in Fields)
            field.IsVisible = field.Name switch
            {
                "command" or "arguments" or "environment" or "workingDirectory" => transport is "stdio" or "pipe" or "tcp",
                "pipeName" or "pipeRole" => transport == "pipe",
                "endpoint" => transport is "websocket" or "tcp",
                "websocketRole" => transport == "websocket",
                "tcpRole" => transport == "tcp",
                _ => true,
            };
        CanSave = false;
        _updated = null;
        _entry = null;
        Preview = "";
        try
        {
            var changes = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var field in Fields)
            {
                if (field.Text == field.Original) continue;
                var literal = string.IsNullOrWhiteSpace(field.Text) ? "null"
                    : field.IsJson ? field.Text : JsonSerializer.Serialize(field.Text, LanguageServerEditorStore.AsTyped);
                try
                {
                    using var parsed = LanguageServerEditorStore.Parse(literal);
                }
                catch (JsonException ex)
                {
                    Problems = OriginalFileProblem() ?? string.Format(
                        _localization.GetString("Str.Tool.LanguageServers.Editor.InvalidJson"), $"{field.Name}:{ex.LineNumber.GetValueOrDefault() + 1}:{JsonColumn(literal, ex)}",
                        ex.Message.Split(" LineNumber:", StringSplitOptions.None)[0]);
                    return;
                }
                changes[field.Name] = literal;
            }
            var id = Fields.Single(f => f.Name == "id").Text;
            if (_id is null && (_store.UserIds(_original).Contains(id) || _store.Defaults.Any(e => e.Id == id)))
            {
                Problems = _localization.GetString("Str.Tool.LanguageServers.Editor.DuplicateId");
                return;
            }
            if (_customise) changes["id"] = JsonSerializer.Serialize(_id, LanguageServerEditorStore.AsTyped);
            _updated = _store.Change(_original, _customise ? null : _id, changes);
            var result = _store.Preview(_updated);
            var choiceProblems = Fields.Where(f => !f.IsKnownChoice).Select(f => string.Format(
                _localization.GetString("Str.Tool.LanguageServers.Editor.InvalidChoice"), f.Name, f.Text,
                string.Join(", ", f.AllowedChoices.Select(c => "'" + c + "'"))));
            Problems = string.Join(Environment.NewLine, choiceProblems.Append(
                FormatProblems(result.Problems.Where(p => p.EntryId is null || p.EntryId == id))).Where(p => p.Length > 0));
            _entry = result.Entries.LastOrDefault(e => e.Id == id);
            if (_entry is null || result.Problems.Any(p => p.EntryRejected && (p.EntryId is null || p.EntryId == id))) return;
            Preview = CommandPreview(_entry);
            CanSave = changes.Count > (_customise ? 1 : 0);
        }
        catch (JsonException ex)
        {
            Problems = OriginalFileProblem() ?? ex.Message;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            Problems = OriginalFileProblem() ?? ex.Message;
        }
    }

    private static int JsonColumn(string text, JsonException exception)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var start = 0;
        for (long line = 0; line < exception.LineNumber.GetValueOrDefault() && start < bytes.Length; line++)
        {
            var next = Array.IndexOf(bytes, (byte)'\n', start);
            if (next < 0) break;
            start = next + 1;
        }
        var length = (int)Math.Clamp(exception.BytePositionInLine.GetValueOrDefault(), 0, bytes.Length - start);
        return Encoding.UTF8.GetCharCount(bytes.AsSpan(start, length)) + 1;
    }

    private string? OriginalFileProblem() => RejectionOf(_original);

    private string? RejectionOf(string text)
    {
        var problems = _store.Preview(text).Problems.Where(p => p.EntryId is null && p.EntryRejected).ToArray();
        return problems.Length == 0 ? null : FormatProblems(problems);
    }

    private string FormatProblems(IEnumerable<LanguageServerConfigProblem> problems) =>
        string.Join(Environment.NewLine, problems.Select(p => p.Code is null ? p.Message : string.Format(
            CultureInfo.InvariantCulture, _localization.GetString($"Str.Tool.LanguageServers.Problem.{p.Code}"), p.Arguments)));

    private string CommandPreview(LanguageServerEntry entry)
    {
        var args = entry.Arguments;
        var unresolved = false;
        string Resolve(string value)
        {
            if (!string.Equals(entry.Transport?.Trim(), "pipe", StringComparison.OrdinalIgnoreCase)) return value;
            value = value.Replace("{pipe}", entry.PipeName, StringComparison.Ordinal)
                .Replace("{pid}", Environment.ProcessId.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
            var directory = _workspace?.Directory;
            if (value.Contains("{workspaceDir}", StringComparison.Ordinal) || value.Contains("{workspaceUri}", StringComparison.Ordinal))
            {
                var uri = LspWorkspaceUri.For(directory);
                if (string.IsNullOrWhiteSpace(directory) || uri is null) unresolved = true;
                else value = value.Replace("{workspaceDir}", directory, StringComparison.Ordinal)
                    .Replace("{workspaceUri}", uri, StringComparison.Ordinal);
            }
            return value;
        }
        var resolved = args?.List is { } list ? new ServerArguments(null, list.Select(Resolve).ToArray())
            : args is null ? null : new ServerArguments(Resolve(args.Text ?? ""), null);
        var copy = JsonSerializer.Deserialize(JsonSerializer.Serialize(entry, LanguageServerConfigJsonContext.Default.LanguageServerEntry),
            LanguageServerConfigJsonContext.Default.LanguageServerEntry)!;
        copy.Arguments = resolved;
        var command = LanguageServerConfigLoader.SeenIdentityOf(copy) ?? entry.Endpoint ?? entry.PipeName ?? "";
        return command + (unresolved ? Environment.NewLine + _localization.GetString("Str.Tool.LanguageServers.Editor.NoWorkspace") : "");
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (!CanSave || _updated is null || _entry is null) return;
        try
        {
            if (!_store.Save(_original, _updated, _entry, IsOwnCommand))
            {
                TakeOver(_store.Read());
                return;
            }
            _close();
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            Problems = _localization.GetString("Str.Tool.LanguageServers.Editor.Save") + ": " + ex.Message;
        }
    }

    [RelayCommand] private void Cancel() => _close();
}
