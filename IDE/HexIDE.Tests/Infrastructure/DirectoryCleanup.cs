namespace HexIDE.Tests.Infrastructure;

internal static class DirectoryCleanup
{
    /// <summary>Removes a session's folder once the adapter and its program have let go of it.</summary>
    /// <remarks>
    /// They can still hold it when the session ends: every run on Windows on Arm, and now and then on x64 (#3454). The
    /// session has passed or failed by then, and a folder left in temp harms nothing, so giving up is not a failure.
    /// A language server's workspace can also remain in use after its session ends (#7535).
    /// </remarks>
    public static void DeleteWhenReleased(string directory) =>
        DeleteWhenReleased(directory, path => Directory.Delete(path, recursive: true));

    internal static void DeleteWhenReleased(string directory, Action<string> delete)
    {
        for (var attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                delete(directory);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(250);
            }
        }
    }
}
