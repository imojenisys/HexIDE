using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>Names on NTFS, measured in VB6 SP6, native and p-code (#9194). Each statement runs alone under On Error Resume Next.</summary>
public sealed class FileNameErrorTests : BaseVBTestFixture, IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("hexide-names-").FullName;

    public void Dispose() => Directory.Delete(folder, recursive: true);

    // #9194's seven columns, then a wildcard in the name and in a folder, a final <, > or quote, and blanks alone.
    // A zero for Dir means it returned the empty string.
    [WindowsOnlyTheory]
    [InlineData("Open p For Output As #1",  52, 76, 76, 52, 52,  0, 53, 52, 52, 52, 53)]
    [InlineData("Open p For Append As #1",  52, 76, 76, 52, 52,  0, 53, 52, 52, 52, 53)]
    [InlineData("Open p For Binary As #1",  52, 76, 76, 52, 52,  0, 53, 52, 52, 52, 53)]
    [InlineData("Open p For Random As #1",  52, 76, 76, 52, 52,  0, 53, 52, 52, 52, 53)]
    [InlineData("Open p For Input As #1",   52, 76, 76, 52, 53, 53, 53, 52, 52, 52, 53)]
    [InlineData("FileCopy \"f\", p",          52, 76, 76, 52, 52,  0, 53, 52, 52, 52, 53)]
    [InlineData("FileCopy p, \"out\"",        52, 76, 76, 52, 53, 53, 53, 52, 52, 52, 53)]
    [InlineData("Name \"f\" As p",           5, 53, 75,  0,  0,  5, 53, 52, 52,  5, 53)]
    [InlineData("Name p As \"out\"",         5, 53, 53,  5, 53, 53, 53, 52, 52,  5, 53)]
    [InlineData("MkDir p",                 76, 76, 76, 75,  0, 76, 76, 76, 76, 76, 76)]
    [InlineData("RmDir p",                 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76)]
    [InlineData("ChDir p",                 76, 76, 76, 76, 76, 76, 76, 76, 76, 76, 76)]
    [InlineData("Kill p",                  53, 53, 53, 53, 53, 53, 53, 53, 53, 53, 53)]
    [InlineData("SetAttr p, vbNormal",     53, 53, 53, 53, 53, 53, 53, 52, 52, 53, 53)]
    [InlineData("v = GetAttr(p)",           5, 76, 76,  5, 53, 53, 53, 52, 52,  5, 53)]
    [InlineData("v = FileLen(p)",           5, 76,  5,  5, 76,  5, 53, 52, 52, 53, 53)]
    [InlineData("v = FileDateTime(p)",      5, 76,  5,  5, 76,  5, 53, 52, 52, 53, 53)]
    [InlineData("s = Dir(p)",              52,  0, 52, 52,  0, 52, 53,  0, 52,  0, 53)]
    [InlineData("s = Dir(p, vbDirectory)", 52,  0, 52, 52,  0, 52, 53,  0, 52,  0, 53)]
    public async Task Windows_file_statements(string statement, int bad, int noFolder, int inFile, int fileSlash, int missingSlash,
        int stream, int tooLong, int wildcard, int folderWildcard, int finalSign, int blanks)
    {
        var longName = new string('x', 256);
        (string Name, int Error)[] cases =
        [
            ("a|b.txt", bad), ("a\tb.txt", bad), ("a\u0001b.txt", bad), (":s", bad), ("a.txt:", bad),
            (@"a|b\x.txt", bad), (@"a>b.txt\", bad), (@"sub\a>b\x", bad),
            (@"no\x.txt", noFolder), (@"no\a>b.txt", noFolder), (@"sub\a:b\x", noFolder), (@"a.txt\x\y", noFolder),
            (@"a.txt\x", inFile), ("a.txt//a>b.txt", inFile), (@"a.txt\", fileSlash), (@"none.txt\", missingSlash),
            ("a.txt:s", stream), (@"sub\a:b.txt", stream), (longName, tooLong), (@"no\?x\" + longName + @"\y", tooLong),
            ("a?b.txt", wildcard), ("a*b.txt", wildcard), (@"a?b\x", folderWildcard), (@"a*b\x", folderWildcard),
            ("a<b.txt", finalSign), ("a>b.txt", finalSign), ("a\"b.txt", finalSign), (" ", blanks)
        ];
        foreach (var (name, error) in cases)
        {
            await Check(statement, name, error, false);
            await Check(statement, name, error, true);
        }
    }

    private async Task Check(string statement, string name, int error, bool absolute)
    {
        var directory = Directory.CreateDirectory(Path.Join(folder, Guid.NewGuid().ToString("N"))).FullName;
        Directory.CreateDirectory(Path.Join(directory, "sub"));
        File.WriteAllText(Path.Join(directory, "a.txt"), "original");
        File.WriteAllText(Path.Join(directory, "f"), "source");
        var path = absolute ? Path.Join(directory, name) : name;
        // A tab in a source literal expands to spaces. Build the control characters at run time.
        var literal = path.Replace("\"", "\"\"").Replace("\t", "\" & Chr$(9) & \"").Replace("\u0001", "\" & Chr$(1) & \"");
        debug.Clear();
        await Run($"""
            Dim p As String, v As Variant, s As String
            ChDir "{directory}"
            p = "{literal}"
            On Error Resume Next
            {statement}
            Debug.Print "E" & Err.Number & s
            Close
            """);
        debug.Select(value => value.Value).Should().Equal([$"E{error}"], "{0} was given {1}", statement, path);

        var renamed = error == 0 && statement.StartsWith("Name") && name == @"none.txt\";
        var made = error == 0 && statement == "MkDir p";
        var source = renamed ? "none.txt" : "f";
        var entries = Directory.EnumerateFileSystemEntries(directory, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(directory, entry));
        List<string> expected = ["a.txt", "sub", source];
        if (made) expected.Add("none.txt");
        if (error == 0 && name == @"sub\a:b.txt") expected.Add(Path.Join("sub", "a"));
        entries.Should().BeEquivalentTo(expected);
        File.ReadAllText(Path.Join(directory, "a.txt")).Should().Be("original");
        File.ReadAllText(Path.Join(directory, source)).Should().Be("source");
        if (made) Directory.Exists(Path.Join(directory, "none.txt")).Should().BeTrue();
        if (error == 0 && name is "a.txt:s" or @"sub\a:b.txt")
            File.ReadAllText(Path.Join(directory, name)).Should().Be(statement.StartsWith("FileCopy") ? "source" : "");
    }

    [WindowsOnlyTheory]
    [InlineData("v = FileLen(p)", 76)]
    [InlineData("v = FileDateTime(p)", 76)]
    [InlineData("v = GetAttr(p)", 76)]
    [InlineData("Open p For Input As #1", 76)]
    [InlineData("FileCopy p, \"out\"", 76)]
    [InlineData("s = Dir(p)", 0)]
    public async Task Drive_relative_name_on_an_absent_drive(string statement, int error)
    {
        var drives = Directory.GetLogicalDrives();
        var letter = Enumerable.Range('A', 26).Select(n => (char)n).First(c => !drives.Contains($@"{c}:\"));
        await Check(statement, $"{letter}:a.txt", error, false);
    }

    // The order can be checked on any host, before a file is opened. A wildcard wins over the
    // first invalid part for FileLen, but Open and Dir read as far as that part first.
    [Theory]
    [InlineData(@"no\a?b.txt", 76, 52, 0)]
    [InlineData(@"a.txt\a*b.txt", 76, 52, 52)]
    [InlineData(@"a|b\a?b.txt", 52, 52, 52)]
    [InlineData(@"no\a>b.txt", 76, 76, 0)]
    [InlineData(@"a.txt\\a>b.txt", 76, 5, 52)]
    [InlineData(@"a.txt/x/y", 76, 76, 0)]
    [InlineData(@"sub\a>b.txt\", 52, 5, 52)]
    [InlineData(@"sub\a:b\x", 76, 76, 0)]
    [InlineData(@"sub\a|b.txt", 52, 5, 52)]
    [InlineData(@"a.txt\", 52, 5, 52)]
    [InlineData(@"none.txt\", 52, 76, 0)]
    [InlineData(" ", 53, 53, 53)]
    public void The_first_problem_in_a_Windows_name_decides(string name, int open, int length, int dir)
    {
        var files = new VbFiles { ProjectFolder = () => folder };
        Directory.CreateDirectory(Path.Join(folder, "sub"));
        File.WriteAllText(Path.Join(folder, "a.txt"), "x");
        int Error(VbFiles.FileUse use)
        {
            try { files.CheckWindowsName(name, use); return 0; }
            catch (VBRunTimeException e) { return e.Error.ErrNo; }
        }

        Error(VbFiles.FileUse.Write).Should().Be(open);
        Error(VbFiles.FileUse.LengthOrDate).Should().Be(length);
        Error(VbFiles.FileUse.Dir).Should().Be(dir);
    }

    [Fact]
    public async Task A_long_part_wins_even_over_a_wildcard_but_a_long_path_is_allowed()
    {
        var files = new VbFiles { ProjectFolder = () => folder };
        var part = new string('x', 255);
        var path = Path.Join(folder, part);
        files.CheckWindowsName(path, VbFiles.FileUse.Write).Should().Be(VbFiles.NameKind.Ordinary);
        await Run($"""
            Open "{path}" For Output As #1
            Close #1
            """);
        File.Exists(path).Should().BeTrue();
        FluentActions.Invoking(() => files.CheckWindowsName(@"no\?\" + part + "x", VbFiles.FileUse.CopyTo))
            .Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(53);
    }

    [UnixOnlyTheory]
    [InlineData("a?b.txt")]
    [InlineData("a|b.txt")]
    public async Task Unix_keeps_the_name(string name)
    {
        await Run($"""
            ChDir "{folder}"
            Open "{name}" For Output As #1
            Close #1
            """);
        File.Exists(Path.Join(folder, name)).Should().BeTrue();
    }
}
