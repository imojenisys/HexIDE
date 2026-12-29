using System.IO;

namespace HexIDE.Runtime.Interpreter;

internal sealed partial class VbFiles
{
    internal enum FileUse { Input, Write, CopyFrom, CopyTo, RenameFrom, RenameTo, MkDir, Folder, Kill, SetAttr, GetAttr, LengthOrDate, Dir }
    internal enum NameKind { Ordinary, Bad, NoFolder, InFile, FileSlash, MissingSlash, Stream, TooLong, Blanks }

    // Tests can run the same statement with and without the name check on the same file system.
    internal bool UseWindowsNameRules { get; set; } = OperatingSystem.IsWindows();

    private NameKind CheckName(string path, FileUse use)
    {
        if (UseWindowsNameRules) return CheckWindowsName(path, use);
        if (RefusesWildcards(use)) NoWildcards(path);
        return NameKind.Ordinary;
    }

    private static bool RefusesWildcards(FileUse use) => use is FileUse.CopyFrom or FileUse.CopyTo or FileUse.RenameFrom or FileUse.RenameTo
        or FileUse.SetAttr or FileUse.GetAttr or FileUse.LengthOrDate;

    // VB6 SP6 on NTFS, native and p-code (#9194). The same name can be 5, 52, 53 or 76, depending on who asks.
    // Dir and Name also need to know when to do nothing.
    internal NameKind CheckWindowsName(string path, FileUse use)
    {
        var kind = WindowsName(path, use);
        if (kind == NameKind.Ordinary) return kind;
        VBStandardError? error = (use, kind) switch
        {
            (FileUse.MkDir, NameKind.MissingSlash) => null,
            (FileUse.MkDir, NameKind.FileSlash) => VBStandardError.PathFileAccessError,
            (FileUse.MkDir or FileUse.Folder, _) => VBStandardError.PathNotFound,
            (_, NameKind.TooLong or NameKind.Blanks) => VBStandardError.FileNotFound,
            (FileUse.Input or FileUse.Write or FileUse.CopyFrom or FileUse.CopyTo, NameKind.Stream) => null,
            (FileUse.GetAttr or FileUse.SetAttr, NameKind.Stream) => null,   // Existing checks the stream itself.
            (FileUse.Input or FileUse.CopyFrom, NameKind.MissingSlash) => VBStandardError.FileNotFound,
            (FileUse.Input or FileUse.Write or FileUse.CopyFrom or FileUse.CopyTo, NameKind.NoFolder or NameKind.InFile) => VBStandardError.PathNotFound,
            (FileUse.Input or FileUse.Write or FileUse.CopyFrom or FileUse.CopyTo, _) => VBStandardError.BadFileNameOrNumber,
            (FileUse.RenameTo, NameKind.FileSlash or NameKind.MissingSlash) => null,
            (FileUse.RenameTo, NameKind.InFile) => VBStandardError.PathFileAccessError,
            (FileUse.RenameTo, NameKind.Bad or NameKind.Stream) => VBStandardError.InvalidProcedureCall,
            (FileUse.RenameFrom, NameKind.Stream) when File.Exists(FullPath(path)) => VBStandardError.InvalidProcedureCall,
            (FileUse.RenameFrom or FileUse.GetAttr, NameKind.Bad or NameKind.FileSlash) => VBStandardError.InvalidProcedureCall,
            (FileUse.GetAttr, NameKind.NoFolder or NameKind.InFile) => VBStandardError.PathNotFound,
            (FileUse.LengthOrDate, NameKind.NoFolder or NameKind.MissingSlash) => VBStandardError.PathNotFound,
            (FileUse.LengthOrDate, _) => VBStandardError.InvalidProcedureCall,
            (FileUse.Dir, NameKind.NoFolder or NameKind.MissingSlash) => null,
            (FileUse.Dir, _) => VBStandardError.BadFileNameOrNumber,
            _ => VBStandardError.FileNotFound,
        };
        if (error is { } refused) Fail(refused);
        return kind;
    }

    private NameKind WindowsName(string path, FileUse use)
    {
        var root = Path.GetPathRoot(path.AsSpan());
        var parts = path.AsSpan(root.Length);
        if (IsDevice(parts)) return NameKind.Ordinary;
        // "new\ " is "new\", but the space in "sub \x" belongs to the folder (#9194).
        var trimmed = path.AsSpan().TrimEnd(' ');
        if (trimmed.Length >= root.Length && trimmed is [.., '\\' or '/']) parts = trimmed[root.Length..];
        // A long part wins even over a wildcard or an absent drive. The length of the whole path doesn't count.
        foreach (var range in parts.SplitAny("\\/"))
            if (parts[range].Length >= 256) return NameKind.TooLong;
        if (RefusesWildcards(use)) NoWildcards(path);
        if (root.Length >= 2 && root[1] == ':' && AvailableDrive(char.ToUpperInvariant(root[0])) is null)
            return NameKind.NoFolder;

        var names = parts.TrimEnd("\\/");
        foreach (var range in names.SplitAny("\\/"))
        {
            var name = names[range];
            if (name.IsEmpty) continue;
            var end = range.End.Value;
            var last = end == names.Length;
            var leaf = last && names.Length == parts.Length;
            if (name.Length == path.Length && name.Trim(' ').IsEmpty) return NameKind.Blanks;
            if (name[0] == ':' || name[^1] == ':' || name.Contains('|') || name.ContainsAnyInRange('\0', '\u001f'))
                return NameKind.Bad;
            if (name.ContainsAny('<', '>', '"') && !(leaf && use is FileUse.LengthOrDate or FileUse.Dir))
                return NameKind.Bad;
            if (name.ContainsAny('*', '?') && !(leaf && use is FileUse.Dir or FileUse.Kill))
                return NameKind.Bad;
            if (name.Contains(':'))
            {
                if (!leaf) return NameKind.NoFolder;
                return name.EndsWith("::$DATA", StringComparison.OrdinalIgnoreCase) ? NameKind.Ordinary : NameKind.Stream;
            }
            if (leaf) break;
            if (name[^1] == ' ') return NameKind.NoFolder;

            var folder = FullPath(path[..(root.Length + end)]);
            if (DirectoryExists(folder)) continue;
            // Exists also says false when access is denied. Leave that to the operation itself.
            try
            {
                if ((File.GetAttributes(folder) & FileAttributes.Directory) != 0) continue;
                if (last) return NameKind.FileSlash;
                if (!names[end..].TrimStart("\\/").ContainsAny('\\', '/')) return NameKind.InFile;
                return NameKind.NoFolder;
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return last ? NameKind.MissingSlash : NameKind.NoFolder;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return NameKind.Ordinary; }
        }
        return NameKind.Ordinary;
    }

    // Even no\NUL goes to Windows, and LPT3: can be a printer (#9194). Only the last part matters.
    private static bool IsDevice(ReadOnlySpan<char> parts)
    {
        var name = parts[(parts.LastIndexOfAny('\\', '/') + 1)..];
        var end = name.IndexOfAny('.', ':');
        var stem = (end < 0 ? name : name[..end]).TrimEnd(' ');
        return stem.Equals("CON", StringComparison.OrdinalIgnoreCase) || stem.Equals("PRN", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("AUX", StringComparison.OrdinalIgnoreCase) || stem.Equals("NUL", StringComparison.OrdinalIgnoreCase)
            || stem.Equals("CONIN$", StringComparison.OrdinalIgnoreCase) || stem.Equals("CONOUT$", StringComparison.OrdinalIgnoreCase)
            || (stem.Length == 4 && stem[3] is >= '1' and <= '9'
                && (stem.StartsWith("COM", StringComparison.OrdinalIgnoreCase) || stem.StartsWith("LPT", StringComparison.OrdinalIgnoreCase)));
    }
}
