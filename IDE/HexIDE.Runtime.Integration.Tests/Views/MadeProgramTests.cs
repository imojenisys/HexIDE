using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.IDE;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Interpreter.ConditionalCompilation;
using HexIDE.Runtime.Making;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A made program, as the Standalone host runs it (#1062): the project read from disk by the loader the IDE's open uses,
/// then started by <see cref="VBLoader.RunMadeProgram"/>. Before, the host read the forms alone into a list the run never
/// saw, so a module's procedure, a second form and Sub Main were all out of reach.
/// </summary>
public sealed class MadeProgramTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "hexide-made-" + Guid.NewGuid().ToString("N"));
    private string dir => Path.Join(root, "sources");

    public MadeProgramTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private void Write(string name, string text) =>
        File.WriteAllText(Path.Combine(dir, name), text.ReplaceLineEndings("\r\n"), Encoding.ASCII);

    private static string Form(string name, string code) => $"""
        VERSION 5.00
        Begin VB.Form {name}
           Caption         =   "{name}"
           ClientHeight    =   3000
           ClientWidth     =   4000
           Begin VB.CommandButton Command1
              Caption         =   "Command1"
              Height          =   495
              Left            =   120
              Top             =   120
              Width           =   1215
           End
        End
        Attribute VB_Name = "{name}"

        """ + code;

    private const string Module1 = """
        Attribute VB_Name = "Module1"
        Public Function Twice(ByVal n As Integer) As Integer
            Twice = n * 2
        End Function

        """;

    private const string Class1 = """
        VERSION 1.0 CLASS
        BEGIN
          MultiUse = -1  'True
        END
        Attribute VB_Name = "Class1"
        Attribute VB_GlobalNameSpace = False
        Attribute VB_Creatable = True
        Attribute VB_PredeclaredId = False
        Attribute VB_Exposed = False
        Public Function Hello() As String
            Hello = "hello"
        End Function

        """;

    private const string Form2Code = """
        Private Sub Form_Load()
            Debug.Print "f2 load"
        End Sub

        """;

    private async Task<ProjectDefinition> Load(string startup, string form1Code, string? module1 = Module1)
    {
        Write("Form1.frm", Form("Form1", form1Code));
        Write("Form2.frm", Form("Form2", Form2Code));
        Write("Class1.cls", Class1);
        if (module1 is not null)
            Write("Module1.bas", module1);
        Write("Made.vbp", $"""
            Type=Exe
            Form=Form1.frm
            Form=Form2.frm
            Module=Module1; Module1.bas
            Class=Class1; Class1.cls
            Startup="{startup}"
            Name="Made"
            Command32="from-vbp"

            """);
        return (await new ProjectLoader().LoadAsync(Path.Combine(dir, "Made.vbp"), new NullSink())).Project;
    }

    private sealed class Run : IDisposable
    {
        public required Task Task { get; init; }
        public required CancellationTokenSource Cancel { get; init; }
        public required List<string> Printed { get; init; }
        public required List<Exception> Errors { get; init; }
        public required Dictionary<string, VBFormRuntime> Opened { get; init; }
        public required Action Detach { get; init; }

        public void Click(string form) => Opened[form].GetLogicalDescendants().OfType<VBCommandButton>().Single()
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        public void Dispose()
        {
            Cancel.Cancel();
            Pump();
            Detach();
        }
    }

    private static Run Start(ProjectDefinition project, string? commandLine = null)
    {
        var printed = new List<string>();
        var errors = new List<Exception>();
        var opened = new Dictionary<string, VBFormRuntime>();
        Action<string> print = printed.Add;
        void OnFaulted(VBWindowContext _, Exception e) => errors.Add(e);
        void OnRunTimeError(VBWindowContext _, VBRunTimeException e) => errors.Add(e);
        void OnCompileError(VBWindowContext _, VBCompileErrorException e) => errors.Add(e);
        VBDebugConsole.Output += print;
        VBWindowContext.CompileError += OnCompileError;
        VBWindowContext.Faulted += OnFaulted;
        VBWindowContext.RunTimeError += OnRunTimeError;
        var watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((w, _) => opened[w.Title ?? ""] = w);
        var cancel = new CancellationTokenSource();
        var task = VBLoader.RunMadeProgram(project, cancel.Token, out _, null, commandLine, waitForForms: true);
        Pump();
        return new Run
        {
            Task = task,
            Cancel = cancel,
            Printed = printed,
            Errors = errors,
            Opened = opened,
            Detach = () =>
            {
                watch.Dispose();
                VBDebugConsole.Output -= print;
                VBWindowContext.Faulted -= OnFaulted;
                VBWindowContext.RunTimeError -= OnRunTimeError;
                VBWindowContext.CompileError -= OnCompileError;
            },
        };
    }

    private static void Pump()
    {
        for (var i = 0; i < 20; i++)
            Dispatcher.UIThread.RunJobs();
    }

    // #7204 keeps the made-program route fail-closed (the /make measurements are in
    // docs/vb6-fidelity-oracle/what-make-says-for-a-syntax-error-or-an-unbalanced-block.md).
    [AvaloniaFact]
    public async Task A_made_form_project_refuses_a_broken_click_handler_before_Load()
    {
        var project = await Load("Form1", """
            Private Sub Form_Load()
                Debug.Print "load"
            End Sub
            Private Sub Command1_Click()
                End If
            End Sub

            """);

        CheckBrokenProcedureRefusesStart(project);
    }

    [AvaloniaFact]
    public async Task A_made_Sub_Main_project_refuses_a_broken_sibling_before_Main()
    {
        var project = await Load("Sub Main", "", """
            Attribute VB_Name = "Module1"
            Public Sub Main()
                Debug.Print "main"
            End Sub
            Private Sub Broken()
                End If
            End Sub

            """);

        CheckBrokenProcedureRefusesStart(project);
    }

    private static void CheckBrokenProcedureRefusesStart(ProjectDefinition project)
    {
        using var cancel = new CancellationTokenSource();
        var printed = new List<string>();
        var opened = new List<VBFormRuntime>();
        using var watching = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((window, _) => opened.Add(window));
        Action<string> print = printed.Add;
        VBDebugConsole.Output += print;
        try
        {
            Action start = () => VBLoader.RunMadeProgram(project, cancel.Token, out _);
            start.Should().Throw<VBCompileErrorException>().Which.Message.ReplaceLineEndings("\n")
                .Should().Be("Compile error:\n\nEnd If without block If");
            Pump();
            printed.Should().BeEmpty();
            opened.Should().BeEmpty();
        }
        finally
        {
            VBDebugConsole.Output -= print;
            cancel.Cancel();
            Pump();
        }
    }

    // #8528 and the /make measurements in what-make-says-for-a-syntax-error-or-an-unbalanced-block.md.
    [AvaloniaFact]
    public async Task Make_refuses_an_unbalanced_click_handler_and_keeps_both_old_outputs()
    {
        var project = await Load("Form1", """
            Private Sub Command1_Click()
                If True Then
                    Debug.Print "inside"
            End Sub

            """);
        var program = Path.Join(root, "Program.exe");
        var archive = Path.ChangeExtension(program, ".dll");
        File.WriteAllBytes(program, [1, 128, 255]);
        File.WriteAllBytes(archive, [2, 129, 254]);
        var before = Directory.GetFiles(dir).ToDictionary(path => path, File.ReadAllBytes);

        var result = await Make(project, program);

        result.Succeeded.Should().BeFalse();
        result.FilesWritten.Should().BeEmpty();
        result.Diagnostics.Should().ContainSingle().Which.Diagnostic.Message.Should().Contain("Block If without End If");
        File.ReadAllBytes(program).Should().Equal(1, 128, 255);
        File.ReadAllBytes(archive).Should().Equal(2, 129, 254);
        Directory.GetFiles(dir).Should().BeEquivalentTo(before.Keys);
        foreach (var (path, bytes) in before)
            File.ReadAllBytes(path).Should().Equal(bytes);
    }

    [AvaloniaTheory]
    [InlineData("", "Call MissingProcedure()")]
    [InlineData("Option Explicit", "misspelled = 1")]
    public async Task Make_accepts_the_two_errors_in_8528_that_require_executing_the_line(string options, string statement)
    {
        var project = await Load("Form1", $"{options}\r\nPrivate Sub Command1_Click()\r\n    {statement}\r\nEnd Sub\r\n");

        var result = await Make(project, Path.Join(root, "Program.exe"));

        result.Succeeded.Should().BeTrue();
        result.Diagnostics.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Make_uses_the_projects_Const_and_reports_the_code_window_line(int enabled)
    {
        var controls = string.Concat(Enumerable.Range(1, 50).Select(i => $"""
               Begin VB.CommandButton Button{i}
                  Caption = "Button{i}"
                  Height = 300
                  Width = 1000
                  TabIndex = {i - 1}
               End

            """));
        var form = "VERSION 5.00\r\n\r\nBegin VB.Form Form1\r\n" + controls + "End\r\n"
            + "Attribute VB_Name = \"Form1\"\r\n"
            + "Private Sub NeverCalled()\r\n#If Broken Then\r\n    Dim y As\r\n#End If\r\nEnd Sub\r\n";
        Write("Form1.frm", form);
        var project = await LoadProject($"Type=Exe\r\nForm=Form1.frm\r\nStartup=\"Form1\"\r\nCondComp=\"Broken = {enabled}\"\r\n");

        var program = Path.Join(root, "Program.exe");
        var result = await Make(project, program);

        result.Succeeded.Should().Be(enabled == 0);
        if (enabled != 0)
        {
            var location = result.Diagnostics.Should().ContainSingle().Which;
            location.UnmappedPath.Should().Be("Form1");
            var editor = FormCodeText.WholeFile(project.Forms.Single());
            var line = Array.IndexOf(editor.ReplaceLineEndings("\n").Split('\n'), "    Dim y As");
            line.Should().BeGreaterThan(300);
            FormCodeText.LineBreaks(PackagedProjectFile.WithLibrariesAlone(editor)).Should().BeLessThan(FormCodeText.LineBreaks(editor));
            location.Diagnostic.Range.Start.Line.Should().Be(line);
            File.Exists(program).Should().BeFalse();
            File.Exists(Path.ChangeExtension(program, ".dll")).Should().BeFalse();
        }
    }

    public static TheoryData<string, bool, string> StartupSources()
    {
        string[] good = ["Debug.Print 1", "Dim y As Long", "If True Then Debug.Print 1", "Do: Exit Do: Loop",
            "Dim y As String: y = \"text\"", "Dim i As Long: For i = 1 To 3: Next i",
            "On Error Resume Next", "Debug.Print (1 + 2)", "Debug.Print Left$(\"abc\", 1)", "Exit Sub"];
        string[] bad = ["If True Then\n        Debug.Print 1", "Dim y As", "If Then", "End If", "Next", "Loop",
            "GoTo", "Debug.Print (1 + 2", "Dim", "Text \"no matching procedure\""];
        var rows = new TheoryData<string, bool, string>();
        foreach (var extension in new[] { "frm", "bas", "cls", "ctl" })
        {
            foreach (var code in good)
                rows.Add(extension, true, code);
            foreach (var code in bad)
                rows.Add(extension, false, code);
        }
        return rows;
    }

    // The malformed statements and block pairs were measured for #4415. The undeclared keyword call is from #6602.
    [AvaloniaTheory]
    [MemberData(nameof(StartupSources))]
    public async Task Make_and_the_archived_program_agree_on_startup_syntax(string member, bool starts, string statement)
    {
        var code = $"Private Sub NeverCalled()\r\n    {statement}\r\nEnd Sub\r\n";
        Write("Form1.frm", Form("Form1", member == "frm" ? code : ""));
        Write("Module1.bas", member == "bas" ? "Attribute VB_Name = \"Module1\"\r\n" + code : Module1);
        Write("Class1.cls", member == "cls" ? Class1 + code : Class1);
        Write("Gauge.ctl", "VERSION 5.00\r\nBegin VB.UserControl Gauge\r\nEnd\r\nAttribute VB_Name = \"Gauge\"\r\n" + (member == "ctl" ? code : ""));
        var project = await LoadProject("""
            Type=Exe
            Form=Form1.frm
            Module=Module1; Module1.bas
            Class=Class1; Class1.cls
            UserControl=Gauge.ctl
            Startup="Form1"
            Name="Made"

            """);
        var program = Path.Join(root, "Program.exe");
        var result = await Make(project, program);

        // Force an archive only when Make did not produce one, to exercise the actual startup path on rejected bytes.
        if (!result.Succeeded)
            Maker().Make(project, dir, project.AbsolutePath!, program);
        var loaded = await ReadArchive(program);
        if (statement == "Text \"no matching procedure\"")
        {
            var source = FormCodeText.Sources(loaded).Single(item => item.Extension == "." + member);
            Action checkAlone = () => SyntaxChecker.CheckModule(FormCodeText.WholeFile(source), source.Name,
                CompilationConstants.ForProject(loaded), member != "bas", member == "ctl");
            checkAlone.Should().NotThrow();
        }
        using var cancel = new CancellationTokenSource();
        var error = Record.Exception(() => { _ = VBLoader.RunMadeProgram(loaded, cancel.Token, out _); });
        cancel.Cancel();
        Pump();

        if (starts)
            error.Should().BeNull();
        else
            error.Should().BeOfType<VBCompileErrorException>();
        result.Succeeded.Should().Be(starts);
        if (error is not null)
            result.Diagnostics.Should().ContainSingle().Which.Diagnostic.Message.Should().Be(error.Message);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Make_packages_every_member_kind_and_startup_ignores_property_page_code(bool brokenPage)
    {
        // VB6 saved the MemberAttributes project (#273) and the property page (#485). Join the two corpus fixtures.
        var repo = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Join(repo.FullName, "corpus", "designer")))
            repo = repo.Parent ?? throw new DirectoryNotFoundException("The designer corpus was not found");
        var saved = Path.Join(repo.FullName, "corpus", "member-attributes", "round-trip", "MemberAttributes");
        foreach (var name in new[] { "Main.frm", "Helpers.bas", "Ledger.cls", "Tariff.cls", "Gauge.ctl" })
            File.Copy(Path.Join(saved, name), Path.Join(dir, name));
        var pagePath = Path.Join(dir, "GaugeGeneral.pag");
        File.Copy(Path.Join(repo.FullName, "corpus", "designer", "GaugeGeneral.pag"), pagePath);
        if (brokenPage)
            File.AppendAllText(pagePath, "\r\nPrivate Sub NeverCalled()\r\n    End If\r\nEnd Sub\r\n");
        var project = await LoadProject(File.ReadAllText(Path.Join(saved, "MemberAttributes.vbp")) + "\r\nPropertyPage=GaugeGeneral.pag\r\n");
        var page = project.Modules.Single(module => module.Kind == ModuleKind.PropertyPage);
        Action check = () => SyntaxChecker.CheckModule(FormCodeText.WholeFile(page), page.Name,
            CompilationConstants.ForProject(project), objectModule: true, hostedControl: false);
        if (brokenPage)
            check.Should().Throw<VBCompileErrorException>();
        else
            check.Should().NotThrow();

        var program = Path.Join(root, "Program.exe");
        (await Make(project, program)).Succeeded.Should().BeTrue();
        var loaded = await ReadArchive(program);
        loaded.Forms.Should().ContainSingle();
        loaded.Modules.Select(module => module.Kind).Should().BeEquivalentTo(
            [ModuleKind.StandardModule, ModuleKind.ClassModule, ModuleKind.ClassModule, ModuleKind.UserControl, ModuleKind.PropertyPage]);
        using var run = Start(loaded);
        run.Errors.Should().BeEmpty();
        run.Opened.Should().ContainKey("Main");
    }

    [AvaloniaFact]
    public async Task Make_of_200_modules_gives_the_dispatcher_time_to_run()
    {
        var members = new StringBuilder("Type=Exe\r\nStartup=\"Sub Main\"\r\n");
        for (var i = 0; i < 200; i++)
        {
            var name = $"Library{i}";
            members.Append($"Module={name}; {name}.bas\r\n");
            Write(name + ".bas", $"Attribute VB_Name = \"{name}\"\r\n" + (i == 0 ? "Public Sub Main()\r\nEnd Sub\r\n" : "")
                + string.Concat(Enumerable.Range(0, 20).Select(n => $"Private Sub Example{n}()\r\n    Debug.Print \"Library {i}\"\r\nEnd Sub\r\n")));
        }
        var project = await LoadProject(members.ToString());
        var clock = Stopwatch.StartNew();

        var build = Make(project, Path.Join(root, "Program.exe"));
        build.IsCompleted.Should().BeFalse();
        var returned = clock.Elapsed;
        var dispatched = await Dispatcher.UIThread.InvokeAsync(() => clock.Elapsed, DispatcherPriority.Background);
        (await build).Succeeded.Should().BeTrue();
        TestContext.Current.TestOutputHelper!.WriteLine($"200 modules: returned in {returned.TotalMilliseconds:F1} ms, "
            + $"dispatcher ran at {dispatched.TotalMilliseconds:F1} ms, build finished in {clock.Elapsed.TotalMilliseconds:F1} ms.");
    }

    private async Task<ProjectDefinition> ReadArchive(string program)
    {
        var extracted = Directory.CreateDirectory(Path.Join(root, "extracted")).FullName;
        ZipFile.ExtractToDirectory(Path.ChangeExtension(program, ".dll"), extracted);
        return (await new ProjectLoader { IsForRun = true }.LoadAsync(Path.Join(extracted, "Made.vbp"), new NullSink())).Project;
    }

    private async Task<ProjectDefinition> LoadProject(string text)
    {
        Write("Made.vbp", text);
        return (await new ProjectLoader().LoadAsync(Path.Join(dir, "Made.vbp"), new NullSink())).Project;
    }

    private Vb6ProjectMaker Maker()
    {
        var runtime = Path.Join(root, "runner");
        var standalone = Directory.CreateDirectory(Path.Join(runtime, "standalone")).FullName;
        File.WriteAllText(Path.Join(standalone, Vb6ProjectMaker.StandaloneRunnerName()!), "runner");
        return new Vb6ProjectMaker { RuntimeDirectory = runtime };
    }

    private async Task<ToolchainResult> Make(ProjectDefinition project, string program) =>
        (await new RunnerToolchain(Maker()).BuildAsync(new ToolchainBuildRequest(project, project.AbsolutePath!, program, dir, _ => { })))!;

    [AvaloniaFact]
    public async Task The_startup_form_reaches_a_modules_procedure_a_class_and_another_form()
    {
        var project = await Load("Form1", """
            Private Sub Form_Load()
                Dim c As Class1
                Set c = New Class1
                Debug.Print "twice " & Twice(21) & ", " & c.Hello()
            End Sub
            Private Sub Command1_Click()
                Form2.Show
            End Sub

            """);
        using var run = Start(project);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("twice 42, hello");
        run.Click("Form1");
        Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("twice 42, hello", "f2 load");
        run.Opened.Should().ContainKey("Form2");
    }

    [AvaloniaFact]
    public async Task A_program_that_starts_at_Sub_Main_runs_it_and_lasts_until_its_form_unloads()
    {
        var project = await Load("Sub Main", """
            Private Sub Command1_Click()
                Unload Me
            End Sub

            """, Module1 + """
            Sub Main()
                Debug.Print "main " & Twice(4)
                Form1.Show
                Debug.Print "main end"
            End Sub

            """);
        using var run = Start(project);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("main 8", "main end");
        run.Opened.Should().ContainKey("Form1");
        run.Task.IsCompleted.Should().BeFalse("Form1 is loaded, though Main has returned (measured)");

        run.Click("Form1");
        Pump();

        run.Task.IsCompleted.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task A_project_with_neither_a_startup_form_nor_Sub_Main_is_refused_before_anything_runs()
    {
        var project = await Load("Sub Main", "", module1: """
            Attribute VB_Name = "Module1"
            Public Sub NotMain()
            End Sub

            """);

        Action start = () => VBLoader.RunMadeProgram(project, CancellationToken.None, out _);

        start.Should().Throw<VBCompileErrorException>().Which.Message.Should().Contain(BasicInterpreter.NoStartupObject);
    }

    // A made program's own command line is its Command$, in place of the project's Command32, from a startup form's
    // Initialize on and in Sub Main alike (#6391). With none, Command32 stands, as the IDE's run gives it (#6446).
    [AvaloniaTheory]
    [InlineData("Form1", "abc  ", "abc  ")]
    [InlineData("Form1", "", "")]
    [InlineData("Form1", null, "from-vbp")]
    [InlineData("Sub Main", "\"a b\"", "\"a b\"")]
    [InlineData("Sub Main", null, "from-vbp")]
    public async Task A_made_program_reads_its_own_command_line(string startup, string? commandLine, string command)
    {
        var project = await Load(startup, """
            Private Sub Form_Initialize()
                Debug.Print "initialize [" & Command$ & "]"
            End Sub
            Private Sub Form_Load()
                Debug.Print "load [" & Command$ & "]"
            End Sub

            """, module1: """
            Attribute VB_Name = "Module1"
            Public Sub Main()
                Debug.Print "main [" & Command$ & "]"
            End Sub

            """);
        using var run = Start(project, commandLine);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(startup == "Form1"
            ? [$"initialize [{command}]", $"load [{command}]"]
            : [$"main [{command}]"]);
    }
}
