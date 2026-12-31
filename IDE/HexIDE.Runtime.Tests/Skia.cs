namespace HexIDE.Runtime.Tests;

/// <summary>
/// Avalonia's drawing library, for tests that decode a picture without a window. Started once for all of them: two classes that start it at the
/// same time corrupt Avalonia's own table, and every test of the class that loses fails.
/// </summary>
internal static class Skia
{
    private static readonly Lazy<bool> Started = new(() =>
    {
        Avalonia.Skia.SkiaPlatform.Initialize();
        return true;
    });

    internal static void Start() => _ = Started.Value;
}
