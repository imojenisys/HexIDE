using HexIDE.IDE;

namespace HexIDE.Integration.Tests;

public class TemporaryProfileTests
{
    [Fact]
    public void UserDataPath_is_redirected_under_the_temp_directory()
    {
        UserDataPath.IsRedirected.Should().BeTrue();
        var relative = Path.GetRelativePath(Path.GetTempPath(), UserDataPath.Directory);
        Path.IsPathRooted(relative).Should().BeFalse();
        relative.Should().NotBe("..");
        relative.Should().NotStartWith(".." + Path.DirectorySeparatorChar);
        relative.Should().NotBe(".");
    }

    [Fact]
    public void UserDataPath_is_under_this_projects_test_run()
    {
        var parts = Path.GetRelativePath(Path.GetTempPath(), UserDataPath.Directory).Split(Path.DirectorySeparatorChar);
        parts.Should().HaveCount(4);
        parts[0].Should().Be("hexide-test-runs");
        parts[1].Should().Be(typeof(TemporaryProfileTests).Assembly.GetName().Name);
        var prefix = $"{Environment.ProcessId}-";
        parts[2].Should().StartWith(prefix);
        Guid.TryParseExact(parts[2][prefix.Length..], "N", out _).Should().BeTrue();
        parts[3].Should().Be("HexIDE");
    }
}
