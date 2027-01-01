using System.Text;
using System.Text.RegularExpressions;
using HexIDE.IDE;
using HexIDE.IO;
using HexIDE.Language;
using HexIDE.Projects;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Making;

/// <summary>The line endings that VB6 SP6's /make cannot reliably read, measured in #8518 and #8485.</summary>
internal static partial class Vb6BuildLineEndings
{
    [GeneratedRegex(@"^'(?<path>[^\r\n]+)' could not be loaded\.?[\t ]*\r?$",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LoadError();

    internal static IReadOnlyList<string> Suspects(string projectFile, byte[] projectBytes, string output)
    {
        var files = new List<string>();
        // VB6 can skip an item line in a project with these endings without reporting any file it couldn't load.
        // One in UTF-16 has other troubles, and its line ends aren't single bytes.
        var projectText = Encoding.Latin1.GetString(projectBytes);
        if (!projectText.Contains('\0') && HasNonWindowsEndings(projectText))
            files.Add(projectFile);

        var folder = Path.GetDirectoryName(projectFile)!;
        foreach (Match error in LoadError().Matches(output))
            Add(error.Groups["path"].Value);

        // Only a measured load failure or a project file that can lose lines warrants looking at other members.
        if (files.Count == 0)
            return files;
        foreach (var line in SourceLines.Split(Vb6TextFile.ReadDocument(projectBytes).Text))
        {
            if (line.TrimStart().StartsWith('['))
                break;
            var pair = line.Split('=', 2);
            if (pair.Length == 2 && Vb6BuildReads.IsHeaderMember(pair[0].Trim()))
                foreach (var path in Vb6BuildReads.PathsIn(pair[0].Trim(), pair[1].Trim().Trim('"')))
                    Add(path);
        }
        return files;

        void Add(string written)
        {
            try
            {
                var host = Vb6ProjectPaths.ToHostPath(written);
                var path = Path.IsPathFullyQualified(host) ? host : Vb6ProjectPaths.ResolveMemberPath(folder, written);
                if (path is null || Path.GetExtension(path).ToLowerInvariant() is not (".frm" or ".cls" or ".ctl"))
                    return;
                path = LocalPath.FullPath(path);
                if (files.Contains(path, HostFilePath.Comparer) || !ProjectPathReach.MayOpen(written, path, folder)
                    || RegularFileCheck.IsKnownIrregular(path))
                    return;
                var (text, _, _) = Vb6TextFile.ReadDocument(File.ReadAllBytes(path));
                if (HeaderHasNonWindowsEndings(text))
                    files.Add(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // The compiler's original failure is still available when a member can't be checked.
            }
        }
    }

    // A form, class or UserControl can have either ending in its code. Only its header through the initial Attribute run counts.
    private static bool HeaderHasNonWindowsEndings(string text)
    {
        for (var pos = 0; pos < text.Length;)
        {
            var (end, next) = SourceLines.LineAt(text, pos);
            if (text.AsSpan(pos, end - pos).TrimStart().StartsWith("Attribute ", StringComparison.OrdinalIgnoreCase))
            {
                var code = text[pos..];
                return FormCodeText.VbNameLine(code) is not null
                    && HasNonWindowsEndings(text.AsSpan(0, pos + FormCodeText.AttributeBlock(code).Length));
            }
            pos = next;
        }
        return false;
    }

    private static bool HasNonWindowsEndings(ReadOnlySpan<char> text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                i++;
            else if (SourceLines.IsLineEnd(text[i]))
                return true;
        }
        return false;
    }
}
