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
            (@"sub \x.txt", noFolder),
            (@"a.txt\x", inFile), ("a.txt//a>b.txt", inFile), (@"a.txt\", fileSlash), (@"none.txt\", missingSlash),
            ("a.txt:s", stream), (@"sub\a:b.txt", stream), (longName, tooLong), (@"no\?x\" + longName + @"\y", tooLong),
            ("a?b.txt", wildcard), ("a*b.txt", wildcard), (@"a?b\x", folderWildcard), (@"a*b\x", folderWildcard),
            ("a<b.txt", finalSign), ("a>b.txt", finalSign), ("a\"b.txt", finalSign), (" ", blanks), ("   ", blanks)
        ];
        foreach (var (name, error) in cases)
        {
            await Check(statement, name, error, false);
            if (name.Trim(' ').Length != 0) await Check(statement, name, error, true);
        }
    }

    private async Task Check(string statement, string name, int error, bool absolute, bool existingStream = false)
    {
        var directory = Directory.CreateDirectory(Path.Join(folder, Guid.NewGuid().ToString("N"))).FullName;
        Directory.CreateDirectory(Path.Join(directory, "sub"));
        if (name == @"sub \x.txt") File.WriteAllText(Path.Join(directory, "sub", "x.txt"), "keep");
        File.WriteAllText(Path.Join(directory, "a.txt"), "original");
        File.WriteAllText(Path.Join(directory, "f"), "source");
        if (existingStream) File.WriteAllText(Path.Join(directory, name), "stream");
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
        var newFolder = name == @"new\ " ? "new" : "none.txt";
        var source = renamed ? "none.txt" : "f";
        var entries = Directory.EnumerateFileSystemEntries(directory, "*", SearchOption.AllDirectories)
            .Select(entry => Path.GetRelativePath(directory, entry));
        List<string> expected = ["a.txt", "sub", source];
        if (made) expected.Add(newFolder);
        if (name == @"sub \x.txt")
        {
            expected.Add(Path.Join("sub", "x.txt"));
            File.ReadAllText(Path.Join(directory, "sub", "x.txt")).Should().Be("keep");
        }
        if (error == 0 && name == @"sub\a:b.txt") expected.Add(Path.Join("sub", "a"));
        entries.Should().BeEquivalentTo(expected);
        File.ReadAllText(Path.Join(directory, "a.txt")).Should().Be("original");
        File.ReadAllText(Path.Join(directory, source)).Should().Be("source");
        if (made) Directory.Exists(Path.Join(directory, newFolder)).Should().BeTrue();
        if (existingStream)
            File.ReadAllText(Path.Join(directory, name)).Should().Be("stream");
        else if (error == 0 && name is "a.txt:s" or @"sub\a:b.txt")
            File.ReadAllText(Path.Join(directory, name)).Should().Be(statement.StartsWith("FileCopy") ? "source" : "");
    }

    [WindowsOnlyTheory]
    [InlineData("Open p For Output As #1", 76)]
    [InlineData("MkDir p", 75)]
    [InlineData("Name \"f\" As p", 58)]
    [InlineData("ChDir p", 0)]
    [InlineData("v = GetAttr(p)", 0)]
    [InlineData("SetAttr p, vbNormal", 0)]
    [InlineData("s = Dir(p)", 0)]
    public Task Spaces_after_a_folder_are_the_folder(string statement, int error) =>
        Check(statement, @"sub\ ", error, true);

    [WindowsOnlyTheory]
    [InlineData("Open p For Input As #1", 53)]
    [InlineData("FileCopy p, \"out\"", 53)]
    [InlineData("v = GetAttr(p)", 53)]
    [InlineData("MkDir p", 0)]
    public async Task Spaces_after_a_missing_folder_leave_the_backslash(string statement, int error)
    {
        await Check(statement, @"new\ ", error, false);
        await Check(statement, @"new\ ", error, true);
    }

    [WindowsOnlyTheory]
    [InlineData("v = GetAttr(p)", 0)]
    [InlineData("SetAttr p, vbNormal", 0)]
    [InlineData("Name p As \"b.txt\"", 5)]
    public async Task A_stream_that_is_there(string statement, int error)
    {
        await Check(statement, "a.txt:s", error, false, existingStream: true);
        await Check(statement, "a.txt:s", error, true, existingStream: true);
    }

    // Windows versions differ even on nul.txt (see ConfinedPath.IsDeviceName). Compare with the same
    // statement on this host with only the pre-#9194 checks, in a fresh folder each time.
    [WindowsOnlyTheory]
    [InlineData("NUL")]
    [InlineData("NUL:")]
    [InlineData("nul.txt")]
    [InlineData(@"no\NUL")]
    public async Task Devices_are_left_to_Windows(string name)
    {
        string[] statements =
        [
            "Open p For Output As #1", "Open p For Append As #1", "Open p For Binary As #1", "Open p For Random As #1", "Open p For Input As #1",
            "FileCopy \"f\", p", "FileCopy p, \"out\"", "Name \"f\" As p", "Name p As \"out\"", "MkDir p", "RmDir p", "ChDir p", "Kill p",
            "SetAttr p, vbNormal", "v = GetAttr(p)", "v = FileLen(p)", "v = FileDateTime(p)", "s = Dir(p)", "s = Dir(p, vbDirectory)"
        ];
        foreach (var statement in statements)
        {
            var before = await Answer(statement, checkNames: false);
            (await Answer(statement, checkNames: true)).Should().BeEquivalentTo(before, "{0} was given {1}", statement, name);
        }

        async Task<(string Result, string[] Entries)> Answer(string statement, bool checkNames)
        {
            var directory = Directory.CreateDirectory(Path.Join(folder, Guid.NewGuid().ToString("N"))).FullName;
            File.WriteAllText(Path.Join(directory, "f"), "source");
            debug.Clear();
            var program = new BasicInterpreter(new MockStdLib(debug), new(), new(), $"""
                Dim p As String, v As Variant, s As String
                p = "{name}"
                On Error Resume Next
                {statement}
                Debug.Print "E" & Err.Number & "|" & s & "|" & v
                Close
                """);
            program.BuiltIns.Files.ProjectFolder = () => directory;
            program.BuiltIns.Files.UseWindowsNameRules = checkNames;
            string result;
            try
            {
                await program.Execute();
                result = (string)debug.Single().Value!;
            }
            catch (NotSupportedException e)
            {
                // A device needn't support seeking. Compare that outcome too.
                result = e.GetType().Name + " " + e.HResult;
            }
            return (result, Directory.GetFileSystemEntries(directory).Select(entry => Path.GetFileName(entry)).ToArray());
        }
    }

    // Only judge the name: a test must never open a real port (#9194).
    [Theory]
    [InlineData("NUL")]
    [InlineData("NUL:")]
    [InlineData("nul.txt")]
    [InlineData(@"no\NUL")]
    [InlineData("CON:")]
    [InlineData("prn  :")]
    [InlineData("AUX.txt:")]
    [InlineData("ConIn$:")]
    [InlineData("CONOUT$:")]
    [InlineData("LPT3:")]
    [InlineData("COM9")]
    [InlineData(@"no\com1 .txt")]
    [InlineData("bad?/lpt9:")]
    [InlineData(@"Q:\LPT1:")]
    public void A_device_precedes_every_other_name_check(string name)
    {
        var files = new VbFiles { ProjectFolder = () => folder };
        foreach (var use in Enum.GetValues<VbFiles.FileUse>())
            files.CheckWindowsName(name, use).Should().Be(VbFiles.NameKind.Ordinary);
    }

    [Fact]
    public void A_port_name_wins_even_over_a_long_part()
    {
        var files = new VbFiles();
        var prefix = new string('x', 256) + @"\";
        for (var n = 1; n <= 9; n++)
        {
            files.CheckWindowsName($"{prefix}LPT{n}:", VbFiles.FileUse.Write).Should().Be(VbFiles.NameKind.Ordinary);
            files.CheckWindowsName($"{prefix}COM{n}", VbFiles.FileUse.Write).Should().Be(VbFiles.NameKind.Ordinary);
        }
    }

    [Theory]
    [InlineData("LPT0:")]
    [InlineData("LPT10:")]
    [InlineData("XYZ:")]
    public void A_colon_after_a_non_device_is_still_bad(string name)
    {
        var files = new VbFiles();
        FluentActions.Invoking(() => files.CheckWindowsName(name, VbFiles.FileUse.Write))
            .Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(52);
    }

    // Off Windows the colon is part of the file name. The existence check can still be exercised there.
    [UnixOnlyTheory]
    [InlineData("v = GetAttr(p)", 0)]
    [InlineData("SetAttr p, vbNormal", 0)]
    [InlineData("Name p As \"b.txt\"", 5)]
    public async Task The_Windows_check_distinguishes_a_missing_stream_from_an_existing_one(string statement, int error)
    {
        File.WriteAllText(Path.Join(folder, "a.txt"), "original");
        File.WriteAllText(Path.Join(folder, "a.txt:s"), "stream");
        var program = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, $"""
            Dim p As String, v As Variant
            On Error Resume Next
            p = "a.txt:missing"
            {statement}
            Debug.Print "E" & Err.Number
            Err.Clear
            p = "a.txt:s"
            {statement}
            Debug.Print "E" & Err.Number
            """);
        program.BuiltIns.Files.ProjectFolder = () => folder;
        program.BuiltIns.Files.UseWindowsNameRules = true;
        await program.Execute();
        debug.Select(value => value.Value).Should().Equal("E53", $"E{error}");
        File.ReadAllText(Path.Join(folder, "a.txt:s")).Should().Be("stream");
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
    [InlineData("   ", 53, 53, 53)]
    [InlineData(@"sub\ ", 0, 0, 0)]
    [InlineData(@"sub \x.txt", 76, 76, 0)]
    [InlineData("sub /x.txt", 76, 76, 0)]
    public void The_first_problem_in_a_Windows_name_decides(string name, int open, int length, int dir)
    {
        // Model the Windows lookup of "sub " even on a host that keeps the space (#9194).
        var files = new VbFiles { ProjectFolder = () => folder, DirectoryExists = path => Directory.Exists(path.TrimEnd(' ')) };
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

    [Theory]
    [InlineData(@"new\ ")]
    [InlineData("new/   ")]
    public void Spaces_after_the_separator_leave_a_missing_name(string name)
    {
        var files = new VbFiles { ProjectFolder = () => folder };
        foreach (var use in new[] { VbFiles.FileUse.Input, VbFiles.FileUse.CopyFrom, VbFiles.FileUse.GetAttr })
            FluentActions.Invoking(() => files.CheckWindowsName(name, use))
                .Should().Throw<VBRunTimeException>().Which.Error.ErrNo.Should().Be(53);
        files.CheckWindowsName(name, VbFiles.FileUse.MkDir).Should().Be(VbFiles.NameKind.MissingSlash);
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
