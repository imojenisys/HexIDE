using System.Runtime.CompilerServices;
using HexIDE.IDE;
using HexIDE.Tests.Infrastructure;

namespace HexIDE.Integration.Tests;

internal static class TemporaryProfile
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // A random-steps run whose process is killed on purpose keeps its profile, so a second one can restore from it.
        var directory = Environment.GetEnvironmentVariable("STEPS_KEEP") is { Length: > 0 } keep
            ? Path.Combine(keep, "profile") : Path.Combine(TestRunDirectory.Root, "HexIDE");
        UserDataPath.RedirectTo(directory);
        Directory.CreateDirectory(directory);
    }
}
