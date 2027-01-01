using System.IO;
using System.Reflection;
using HexIDE.IDE;

namespace HexIDE.Runtime.Integration.Tests;

public sealed class StandaloneCheckTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("hexide-check-").FullName;
    private string ProjectPath => Path.Join(directory, "Test.vbp");

    // #8976 measured the syntax error on line 5 and the ambiguous Main against --headless.
    [Theory]
    [InlineData("Sub Main()\nDim a\n\nIf a = Then (\nDim = 3\nEnd Sub", "Module1.bas(5): Syntax error")]
    [InlineData("Sub Main()\nEnd Sub\nSub Main()\nEnd Sub", "Module1.bas(4): Ambiguous name detected: Main")]
    public void Check_reports_the_same_module_problem_as_a_run(string code, string diagnostic)
    {
        WriteProject("Module=Module1; Module1.bas");
        Write("Module1.bas", "Attribute VB_Name = \"Module1\"\n" + code);

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain(diagnostic).And.NotContain("[OK]");
    }

    [Theory]
    [InlineData("Form", "Form1.frm", "VERSION 5.00\nBegin VB.Form Form1\n   Caption = \"Test\"\nEnd", 7)]
    [InlineData("Class", "Form1.cls", "VERSION 1.0 CLASS\nBEGIN\n  MultiUse = -1  'True\nEND", 7)]
    [InlineData("UserControl", "Form1.ctl", "VERSION 5.00\nBegin VB.UserControl Form1\nEnd", 6)]
    [InlineData("PropertyPage", "Form1.pag", "VERSION 5.00\nBegin VB.PropertyPage Form1\nEnd", 6)]
    public void Check_counts_the_header_in_the_error_line(string kind, string file, string header, int line)
    {
        WriteProject($"{kind}={(kind == "Class" ? "Form1; " : "")}{file}");
        Write(file, header + "\nAttribute VB_Name = \"Form1\"\nPrivate Sub Probe()\nx = = 1\nEnd Sub");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain($"{file}({line}): Syntax error").And.NotContain("[OK]");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Check_selects_the_branch_with_the_projects_conditional_constant(int useBroken)
    {
        WriteProject($"Module=Module1; Module1.bas\nCondComp=\"UseBroken = {useBroken}\"");
        Write("Module1.bas", """
            Attribute VB_Name = "Module1"
            Sub Main()
            #If UseBroken = 1 Then
                x = = 1
            #Else
                Open "ran.txt" For Output As #1
                Close #1
            #End If
            End Sub
            """);

        var (exitCode, output) = Check();
        exitCode.Should().Be(useBroken);
        output.Should().Contain(useBroken == 1 ? "Module1.bas(4): Syntax error" : "[OK]   Module1.bas");
        File.Exists(Path.Join(directory, "ran.txt")).Should().BeFalse();
    }

    [Fact]
    public void Check_uses_a_modules_declared_encoding_before_reporting_its_declaration()
    {
        // The same-module duplicate rule is measured in docs/vb6-fidelity-oracle/a-name-declared-twice.md.
        WriteProject("Module=Module1; Module1.bas");
        File.WriteAllBytes(Path.Join(directory, "Module1.bas"), Vb6TextFile.Encode("Sub Café()\r\nEnd Sub\r\nSub Café()\r\nEnd Sub\r\n", Vb6TextEncoding.Utf8WithBom));

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Module1.bas(3): Ambiguous name detected: Café");
    }

    [Fact]
    public void Check_reports_a_parser_depth_problem_and_continues_to_the_next_file()
    {
        WriteProject("Module=Deep; Deep.bas\nModule=Later; Later.bas");
        Write("Deep.bas", "Sub Probe()\nx = " + new string('(', 10000) + "1" + new string(')', 10000) + "\nEnd Sub");
        Write("Later.bas", "Sub Probe()\nx = = 1\nEnd Sub");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Deep.bas(2): Expression or block nesting too deep")
            .And.Contain("Later.bas(2): Syntax error").And.Contain("Modules: 0 OK, 2 failed, 0 missing, 0 refused");
    }

    [Fact]
    public void Check_reports_an_unexpected_declaration_failure_and_continues()
    {
        WriteProject("Class=Writer; Writer.cls\nModule=Later; Later.bas");
        Write("Writer.cls", "Private Property Let Value()\nEnd Property");
        Write("Later.bas", "Sub Probe()\nx = = 1\nEnd Sub");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Writer.cls(1): Property Let 'Value' has no parameter for the value it's given")
            .And.Contain("Later.bas(2): Syntax error");
    }

    public static bool OnWindows => OperatingSystem.IsWindows();

    [Fact(Skip = "The Mark of the Web is an NTFS stream.", SkipUnless = nameof(OnWindows))]
    public void Check_parses_a_downloaded_module_without_running_it()
    {
        WriteProject("Module=Module1; Module1.bas");
        Write("Module1.bas", "Sub Main()\nOpen \"ran.txt\" For Output As #1\nClose #1\nEnd Sub\nSub Broken()\nx = = 1\nEnd Sub");
        Write("Module1.bas:Zone.Identifier", "[ZoneTransfer]\nZoneId=3");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Module1.bas(6): Syntax error");
        File.Exists(Path.Join(directory, "ran.txt")).Should().BeFalse();
    }

    [Fact]
    public void Check_counts_missing_and_refused_members_and_reads_the_other_files()
    {
        WriteProject("Form=Missing.frm\nModule=Remote; \\\\host\\share\\Remote.bas\nModule=Broken; Broken.bas");
        Write("Broken.bas", "Sub Probe()\nx = = 1\nEnd Sub");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("[MISS] Missing.frm").And.Contain("[REFUSED] Remote.bas")
            .And.Contain("Broken.bas(2): Syntax error")
            .And.Contain("Forms:   0 OK, 0 failed, 1 missing, 0 refused")
            .And.Contain("Modules: 0 OK, 1 failed, 0 missing, 1 refused");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Check_returns_3_when_the_project_cannot_be_loaded(bool exists)
    {
        if (exists)
            Write("Test.vbp", "This file isn't a project.");

        var (exitCode, output) = Check();
        exitCode.Should().Be(3);
        output.Should().Contain("Error:").And.Contain("Test.vbp");
    }

    [Fact]
    public void Check_reports_invalid_project_conditional_arguments()
    {
        // The project-argument refusal comes from the #1112 measurements used by CompilationArguments.
        WriteProject("CondComp=\"UseBroken =\"\nModule=Module1; Module1.bas");
        Write("Module1.bas", "Sub Main()\nEnd Sub");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Test.vbp(3): Invalid syntax for constant declarations").And.NotContain("[OK]");
    }

    [Fact]
    public void Check_counts_lone_carriage_returns_as_line_breaks()
    {
        WriteProject("Form=Form1.frm");
        File.WriteAllText(Path.Join(directory, "Form1.frm"), "VERSION 5.00\rBegin VB.Form Form1\rEnd\rSub Probe()\rx = = 1\rEnd Sub\r");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Form1.frm(5): Syntax error");
    }

    [Fact]
    public void Check_reports_the_on_disk_line_when_the_loader_moves_a_module_header()
    {
        // The loader's relocation of a late VB_Name line is covered by #3777.
        WriteProject("Module=Module1; Module1.bas");
        Write("Module1.bas", "Sub Probe()\nx = = 1\nEnd Sub\nAttribute VB_Name = \"Module1\"");

        var (exitCode, output) = Check();
        exitCode.Should().Be(1);
        output.Should().Contain("Module1.bas(2): Syntax error");
    }

    private void WriteProject(string entries) => Write("Test.vbp", "Type=Exe\nName=\"Test\"\n" + entries);

    private void Write(string file, string source) => File.WriteAllText(Path.Join(directory, file), source.ReplaceLineEndings("\r\n") + "\r\n");

    private (int ExitCode, string Output) Check()
    {
        var run = typeof(HexIDE.Standalone.Program).GetMethod("RunCheck", BindingFlags.NonPublic | BindingFlags.Static)!;
        using var output = new StringWriter();
        var previous = Console.Out;
        try
        {
            Console.SetOut(output);
            return ((int)run.Invoke(null, [ProjectPath])!, output.ToString());
        }
        finally { Console.SetOut(previous); }
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
