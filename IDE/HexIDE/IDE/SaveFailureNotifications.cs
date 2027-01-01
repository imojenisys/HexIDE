using Avalonia.Threading;
using HexIDE.Events;
using HexIDE.IO;
using HexIDE.Localization;
using Serilog;

namespace HexIDE.IDE;

internal sealed class SaveFailureNotifications
{
    private readonly Dictionary<string, string> _reported = new(HostFilePath.Comparer);

    internal bool IsClosing { get; set; }

    internal SaveFailureNotifications(IEventBus events, IWindowManager windows, ILocalizationService localization,
        IStatusBarService status)
    {
        // Saves can finish on a worker or under a store's lock.
        events.Subscribe<PersonalSaveEvent>(saved => Dispatcher.UIThread.Post(() =>
        {
            var scope = saved.ProjectPath ?? saved.Path;
            if (saved.Reason is null)
            {
                if (_reported.TryGetValue(scope, out var path) && HostFilePath.Comparer.Equals(path, saved.Path))
                    _reported.Remove(scope);
                return;
            }
            if (IsClosing || !_reported.TryAdd(scope, saved.Path))
                return;

            if (saved.ProjectPath is null)
                _ = ShowAsync(windows, localization, "Str.SaveFailure.Changes", saved.Path, saved.Reason);
            else
                status.SetTemporaryMessage(string.Format(localization.GetString("Str.SaveFailure.Changes"), saved.Path,
                    saved.Reason), TimeSpan.FromSeconds(10));
        }));
    }

    internal static async Task ShowAsync(IWindowManager? windows, ILocalizationService localization, string key,
        string path, string reason)
    {
        if (windows is null)
            return;
        try
        {
            await windows.MessageBox(string.Format(localization.GetString(key), path, reason),
                icon: MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not show the save failure for {Path}", path);
        }
    }
}
