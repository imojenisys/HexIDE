namespace HexIDE.Tests.Infrastructure;

public sealed class TestRunDirectoryTests : IDisposable
{
    private readonly string _temp = Directory.CreateTempSubdirectory("hexide-test-run-").FullName;
    private readonly string _projectRoot;

    public TestRunDirectoryTests()
    {
        _projectRoot = Directory.CreateDirectory(Path.Combine(_temp, "TestProject")).FullName;
    }

    public void Dispose() => Directory.Delete(_temp, recursive: true);

    [Fact]
    public void Sweeps_a_run_older_than_a_day()
    {
        var run = CreateRun(_projectRoot, DateTime.UtcNow.AddHours(-25));

        TestRunDirectory.Sweep(_projectRoot);

        Directory.Exists(run).Should().BeFalse();
    }

    [Fact]
    public void Keeps_a_run_younger_than_a_day()
    {
        var run = CreateRun(_projectRoot, DateTime.UtcNow.AddHours(-23));

        TestRunDirectory.Sweep(_projectRoot);

        Directory.Exists(run).Should().BeTrue();
    }

    [Fact]
    public void Keeps_an_old_run_outside_the_project_root()
    {
        var run = CreateRun(_temp, DateTime.UtcNow.AddHours(-25));

        TestRunDirectory.Sweep(_projectRoot);

        Directory.Exists(run).Should().BeTrue();
    }

    private static string CreateRun(string projectRoot, DateTime lastWrite)
    {
        var directory = Directory.CreateDirectory(Path.Combine(projectRoot, $"123-{Guid.NewGuid():N}"));
        File.WriteAllText(Path.Combine(directory.FullName, "leftover.txt"), "from an earlier test run");
        directory.LastWriteTimeUtc = lastWrite;
        return directory.FullName;
    }
}
