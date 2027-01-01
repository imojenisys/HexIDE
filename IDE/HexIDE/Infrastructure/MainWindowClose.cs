using System;
using System.Threading.Tasks;
using HexIDE.IDE;
using HexIDE.Projects;
using Serilog;

namespace HexIDE.Infrastructure;

internal static class MainWindowClose
{
    internal static bool EndProjectIfRunning(IProjectRunnerService runner, bool leaveExternalSessionRunning)
    {
        if (runner.CanEndProject && !leaveExternalSessionRunning)
        {
            runner.EndProject();
            return true;
        }

        return false;
    }

    internal static async Task ConfirmThenCloseAsync(IProjectRunnerService runner, IProjectService projects,
        Func<bool> externalSessionActive, Func<Task> stopExternalDebugger, bool forceCloseWithoutPrompt, Action closeWindow,
        SaveFailureNotifications? saveFailures = null)
    {
        if (saveFailures is { IsClosing: true }) return;
        if (saveFailures is not null) saveFailures.IsClosing = true;
        try
        {
            EndProjectIfRunning(runner, externalSessionActive());
            // Raises the save-changes prompt for anything dirty, saves what the user ticks,
            // and throws OperationCanceledException if they choose Cancel.
            if (!forceCloseWithoutPrompt) await projects.UnloadAllProjects(closingIde: true);
        }
        catch (OperationCanceledException)
        {
            if (saveFailures is not null) saveFailures.IsClosing = false;
            return; // user cancelled — stay open
        }
        catch (Exception ex)
        {
            // A save failed. Staying open keeps the work recoverable; closing would not.
            Log.Error(ex, "Save-on-exit failed — leaving the window open");
            if (saveFailures is not null) saveFailures.IsClosing = false;
            return;
        }

        try { await stopExternalDebugger(); }
        catch (Exception ex) { Log.Warning(ex, "Could not stop the external debugger on exit"); }
        closeWindow();
    }
}
