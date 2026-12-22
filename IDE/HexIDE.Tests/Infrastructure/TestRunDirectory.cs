namespace HexIDE.Tests.Infrastructure;

internal static class TestRunDirectory
{
    internal static string Root { get; } = CreateRunRoot();

    private static string CreateRunRoot()
    {
        var sharedRoot = CreateRoot(Path.Combine(Path.GetTempPath(), "hexide-test-runs"));
        var project = typeof(TestRunDirectory).Assembly.GetName().Name!;
        var projectRoot = CreateRoot(Path.Combine(sharedRoot, project));
        Sweep(projectRoot);

        var root = Directory.CreateDirectory(Path.Combine(projectRoot, $"{Environment.ProcessId}-{Guid.NewGuid():N}")).FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try { Directory.Delete(root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        };
        return root;
    }

    private static string CreateRoot(string path)
    {
        var directory = Directory.CreateDirectory(path);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException($"The test run root is a symbolic link: {path}");
        return directory.FullName;
    }

    internal static void Sweep(string projectRoot)
    {
        var cutoff = DateTime.UtcNow.AddDays(-1);
        foreach (var directory in new DirectoryInfo(projectRoot).EnumerateDirectories())
        {
            try
            {
                if ((directory.Attributes & FileAttributes.ReparsePoint) == 0 && directory.LastWriteTimeUtc < cutoff)
                    directory.Delete(recursive: true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
