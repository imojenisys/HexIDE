namespace HexIDE.Tools.Diagnostics;

// A compiler's unmapped path belongs in the diagnostic ledger, but must never resolve to an editor document.
internal static class BuildLogUri
{
    private const string Prefix = "build-log:";

    internal static string ForPath(string path) => Prefix + Uri.EscapeDataString(path);

    internal static bool IsUnmapped(string uri) => uri.StartsWith(Prefix, StringComparison.Ordinal);

    internal static string? PathOf(string uri) =>
        IsUnmapped(uri) ? Uri.UnescapeDataString(uri[Prefix.Length..]) : null;
}
