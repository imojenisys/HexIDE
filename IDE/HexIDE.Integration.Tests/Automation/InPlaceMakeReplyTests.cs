using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using HexIDE.Addins;
using HexIDE.Desktop;
using HexIDE.Desktop.Server;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Making;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Integration.Tests.Views;
using HexIDE.Utils;

namespace HexIDE.Integration.Tests.Automation;

public class InPlaceMakeReplyTests
{
    [AvaloniaFact]
    public async Task File_Make_reports_the_program_built_by_the_kept_in_place_toolchain()
    {
        await using var owned = new RealComposition();
        var setup = owned.Composition;
        var root = setup.Root;
        var directory = Directory.CreateTempSubdirectory("hexide-in-place-make-");
        var window = ToolbarAutomationNameTests.ShowMainView();
        var app = Application.Current!;
        var lifetime = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        lifetime.MainWindow.Returns(window);
        lifetime.Windows.Returns(new[] { window });
        var field = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(IApplicationLifetime));
        var previous = field.GetValue(app);
        field.SetValue(app, lifetime);
        try
        {
            await setup.ProjectService.CreateNewProject(Vb6ProjectType.StandardExe);
            var project = setup.ProjectManager.LoadedProjects.Single();
            await setup.ProjectService.SaveProjectToDirectory(project, directory.FullName);
            var projectFile = project.AbsolutePath!;
            var program = Path.Join(directory.FullName, "Made.exe");
            var maker = Substitute.For<IProjectMaker>();
            maker.ProgramPath(project).Returns(program);
            var origin = BasicProviderComposition.Origin;
            var type = project.ContributedBy!;
            using var making = setup.ContributedProjects.Makers.Register(maker, type, origin);
            var packaged = Toolchain("package", "Str.MakeProject.RunnerToolchainCaption", ToolchainBuildInput.PackagedCopy);
            var inPlace = Toolchain("in-place", "Str.Vb6Toolchain.ToolchainCaption", ToolchainBuildInput.ProjectInPlace);
            MakeOutcomes.Stage? building = null;
            var before = MakeOutcomes.Started;
            inPlace.BuildAsync(Arg.Any<ToolchainBuildRequest>()).Returns(call =>
            {
                var request = call.Arg<ToolchainBuildRequest>();
                building = MakeOutcomes.Latest is { } make && make.Number > before ? make.Current : null;
                File.WriteAllText(request.Program, "made in place");
                return Task.FromResult<ToolchainResult?>(new ToolchainResult(true, "", [], [request.Program]));
            });
            using var first = setup.ContributedProjects.Toolchains.Register(packaged, type, origin, origin.Id);
            using var second = setup.ContributedProjects.Toolchains.Register(inPlace, type, origin, origin.Id);
            var main = (MainView)window.Content!;
            main.DataContext = root;
            main.Focusable = true;
            Dispatcher.UIThread.RunJobs();
            main.Focus().Should().BeTrue();
            Dispatcher.UIThread.RunJobs();

            var tools = new HexIdeTools(null!);
            var ct = TestContext.Current.CancellationToken;
            var choice = setup.LocalizationService.GetString(inPlace.CaptionKey);
            var kept = await tools.InvokeMenuItemAsync("File/Make Uses/" + choice, ct);
            kept.Success.Should().BeTrue(kept.Error);
            var reply = await tools.InvokeMenuItemAsync("File/Make " + project.Name, ct);
            if (root.MakeProjectCommand.ExecutionTask is { } execution)
                await execution.WaitAsync(TimeSpan.FromSeconds(10), ct);

            reply.Success.Should().BeTrue(reply.Error);
            var projectSize = new FileInfo(projectFile).Length.ToString("N0", CultureInfo.InvariantCulture);
            reply.Note.Should().Contain($"Made {program} (13 bytes). The toolchain built in place from {projectFile} ({projectSize} bytes).");
            building.Should().Be(MakeOutcomes.Stage.Writing);
            File.ReadAllText(program).Should().Be("made in place");
            await inPlace.Received(1).BuildAsync(Arg.Is<ToolchainBuildRequest>(request =>
                request.ProjectFile == projectFile && request.Sources == null));
            await packaged.DidNotReceive().BuildAsync(Arg.Any<ToolchainBuildRequest>());
        }
        finally
        {
            setup.ProjectManager.UnloadAllProjects();
            window.Close();
            field.SetValue(app, previous);
            directory.Delete(recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task Make_With_opens_the_first_errors_form_code_after_OK_and_shows_all_three_errors()
    {
        await using var owned = new RealComposition();
        var setup = owned.Composition;
        var root = setup.Root;
        var directory = Directory.CreateTempSubdirectory("hexide-in-place-errors-");
        var window = ToolbarAutomationNameTests.ShowMainView();
        var app = Application.Current!;
        var lifetime = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        lifetime.MainWindow.Returns(window);
        lifetime.Windows.Returns(_ => new[] { window }.Concat(window.OwnedWindows).ToArray());
        var field = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(IApplicationLifetime));
        var previous = field.GetValue(app);
        field.SetValue(app, lifetime);
        var origin = BasicProviderComposition.Origin;
        using var packs = ((HexIdeHost)setup.HexIdeHost).RegisterLanguagePacks(
            new Uri("avares://HexIDE.Runtime/Localization/Packs/"), origin, typeof(Vb6Toolchain).Assembly);
        var ct = TestContext.Current.CancellationToken;
        Task? making = null;
        try
        {
            setup.LocalizationService.Apply("en");
            await setup.ProjectService.CreateNewProject(Vb6ProjectType.StandardExe);
            var project = setup.ProjectManager.LoadedProjects.Single();
            var first = project.Forms.Single();
            var other = new FormDefinition(project, FormComponentClass.Instance, "Other");
            project.AddForm(other);
            await setup.ProjectService.SaveProjectToDirectory(project, directory.FullName);
            // #8463's undeclared name, in the unsaved buffer. The oracle's c1 row counts code from zero, past the header.
            first.UpdateCode("Option Explicit\r\nPrivate Sub Form_Load()\r\n    Captoin = 1\r\nEnd Sub\r\n");
            var statusWhileBuilding = "";
            var compiler = InstalledCompiler(projectFile =>
            {
                statusWhileBuilding = root.StatusBar.Message;
                var copy = Path.Join(directory.FullName, Path.GetFileNameWithoutExtension(projectFile), "Form1.frm");
                File.ReadAllText(copy).Should().Contain("Captoin = 1");
                return $"\r\nCompile Error in File '{copy}', Line 2 : Variable not defined\r\n"
                    + $"Compile Error in File '{other.AbsolutePath}', Line 0 : Expected: expression\r\n"
                    + $"Compile Error in File '{copy}', Line 3 : Syntax error\r\nBuild of 'Test.exe' failed.\r\n";
            });
            var type = project.ContributedBy!;
            using var maker = setup.ContributedProjects.Makers.Register(new Vb6ProjectMaker(), type, origin);
            using var toolchain = setup.ContributedProjects.Toolchains.Register(compiler, type, origin, origin.Id);
            var main = (MainView)window.Content!;
            main.DataContext = root;
            Dispatcher.UIThread.RunJobs();
            root.Diagnostics.Errors = false;
            root.Diagnostics.CurrentDocumentOnly = true;

            root.MakeWith!.Refresh();
            var command = (DelegateCommand)root.MakeWith.Makes.Single().Command;
            command.Execute(null);
            making = command.ExecutionTask!;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            while (window.OwnedWindows.Count == 0 && !making.IsCompleted)
                await Task.Delay(10, timeout.Token);

            var box = window.OwnedWindows.Should().ContainSingle().Which;
            var text = ((HexIDE.Dialogs.MessageBox)box.Content!).Text;
            text.Should().Contain("Form1.frm").And.Contain("Variable not defined")
                .And.Contain("Additional errors: 2").And.NotContain(".hexide-vb6build-");
            statusWhileBuilding.Should().Contain("VB6 compiler");
            setup.DocumentDockService.OpenDocuments.OfType<CodeEditorViewModel>().Should().BeEmpty();
            IdeDialogOwnershipTests.Activate(box);
            Dispatcher.UIThread.RunJobs();
            box.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            box.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await making.WaitAsync(timeout.Token);
            Dispatcher.UIThread.RunJobs();

            var editor = setup.DocumentDockService.ActiveTab.Should().BeOfType<CodeEditorViewModel>().Subject;
            editor.FormDefinition.Should().BeSameAs(first);
            var line = editor.Document.GetLineByOffset(editor.CaretOffset);
            editor.Document.GetText(line.Offset, line.Length).Should().Be("    Captoin = 1");
            text.Should().Contain($"Form1.frm, line {line.LineNumber}");
            root.Diagnostics.Owner.Should().NotBeNull();
            root.Diagnostics.Rows.Select(row => row.Message).Should().BeEquivalentTo(
                "Variable not defined", "Expected: expression", "Syntax error");
            File.ReadAllText(first.AbsolutePath!).Should().NotContain("Captoin = 1");
        }
        finally
        {
            try
            {
                foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
                if (making is not null) await making.WaitAsync(TimeSpan.FromSeconds(10), ct);
            }
            finally
            {
                setup.ProjectManager.UnloadAllProjects();
                window.Close();
                field.SetValue(app, previous);
                DeleteFolder(directory);
            }
        }
    }

    // #8528's unbalanced If, measured in what-make-says-for-a-syntax-error-or-an-unbalanced-block.md.
    [AvaloniaFact]
    public async Task File_Make_with_the_runner_shows_the_compile_error_and_reports_no_program()
    {
        await using var owned = new RealComposition();
        var setup = owned.Composition;
        var directory = Directory.CreateTempSubdirectory("hexide-runner-make-errors-");
        var window = ToolbarAutomationNameTests.ShowMainView();
        var app = Application.Current!;
        var lifetime = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        lifetime.MainWindow.Returns(window);
        lifetime.Windows.Returns(_ => new[] { window }.Concat(window.OwnedWindows).ToArray());
        var field = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(f => f.FieldType == typeof(IApplicationLifetime));
        var previous = field.GetValue(app);
        field.SetValue(app, lifetime);
        var origin = BasicProviderComposition.Origin;
        using var packs = ((HexIdeHost)setup.HexIdeHost).RegisterLanguagePacks(
            new Uri("avares://HexIDE.Runtime/Localization/Packs/"), origin, typeof(RunnerToolchain).Assembly);
        var ct = TestContext.Current.CancellationToken;
        try
        {
            setup.LocalizationService.Apply("en");
            await setup.ProjectService.CreateNewProject(Vb6ProjectType.StandardExe);
            var project = setup.ProjectManager.LoadedProjects.Single();
            await setup.ProjectService.SaveProjectToDirectory(project, directory.FullName);
            var form = project.Forms.Single();
            form.UpdateCode(form.Code + "\r\nPrivate Sub Command1_Click()\r\n    If True Then\r\nEnd Sub\r\n");
            var line = Array.LastIndexOf(FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n'), "End Sub") + 1;
            var standalone = directory.CreateSubdirectory("standalone");
            File.WriteAllText(Path.Join(standalone.FullName, Vb6ProjectMaker.StandaloneRunnerName()!), "runner");
            var runner = new Vb6ProjectMaker { RuntimeDirectory = directory.FullName };
            var type = project.ContributedBy!;
            using var maker = setup.ContributedProjects.Makers.Register(runner, type, origin);
            using var toolchain = setup.ContributedProjects.Toolchains.Register(new RunnerToolchain(runner), type, origin, origin.Id);
            var main = (MainView)window.Content!;
            main.DataContext = setup.Root;
            main.Focusable = true;
            Dispatcher.UIThread.RunJobs();
            main.Focus().Should().BeTrue();
            Dispatcher.UIThread.RunJobs();
            var program = Path.Join(directory.FullName, "Made.exe");
            var tools = new HexIdeTools(null!);
            await tools.AnswerNextFileDialogAsync(program);
            // Make points the members at copies that it deletes again. What's saved in that time would go with them.
            var own = form.AbsolutePath;
            var away = 0;
            using var look = DispatcherTimer.Run(() => { away += form.AbsolutePath == own ? 0 : 1; return true; }, TimeSpan.FromMilliseconds(1), DispatcherPriority.Background);

            var reply = await tools.InvokeMenuItemAsync("File/Make " + project.Name, ct);

            look.Dispose();
            away.Should().Be(0, "nothing else may run while the form points at a copy");
            reply.Success.Should().BeTrue(reply.Error);
            var problem = $"Block If without End If\nin {form.Name}, line {line}";
            reply.Note.Should().Contain("No program was made").And.Contain(problem);
            var box = window.OwnedWindows.Should().ContainSingle().Which;
            ((HexIDE.Dialogs.MessageBox)box.Content!).Text.Should().Contain("The program was not made").And.Contain(problem);
            File.Exists(program).Should().BeFalse();
            File.Exists(Path.ChangeExtension(program, ".dll")).Should().BeFalse();
            File.ReadAllText(form.AbsolutePath!).Should().NotContain("Command1_Click");
            IdeDialogOwnershipTests.Activate(box);
            Dispatcher.UIThread.RunJobs();
            box.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            box.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await FluentActions.Awaiting(() => setup.Root.MakeProjectCommand.ExecutionTask!.WaitAsync(TimeSpan.FromSeconds(10), ct))
                .Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("*" + problem);
        }
        finally
        {
            try
            {
                foreach (var dialog in window.OwnedWindows.ToArray()) dialog.Close();
                if (setup.Root.MakeProjectCommand.ExecutionTask is { } execution)
                    await execution.WaitAsync(TimeSpan.FromSeconds(10), ct)
                        .ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
            }
            finally
            {
                setup.ProjectManager.UnloadAllProjects();
                window.Close();
                field.SetValue(app, previous);
                DeleteFolder(directory);
            }
        }
    }

    // Windows can hold a watched folder a moment longer than its watcher, and the test is over by then: 3 of 8 runs were red here.
    private static void DeleteFolder(DirectoryInfo folder)
    {
        try { folder.Delete(recursive: true); } catch (IOException) { }
    }

    private static Vb6Toolchain InstalledCompiler(Func<string, string> read)
    {
        var previous = Environment.GetEnvironmentVariable("VB6_EXE");
        Environment.SetEnvironmentVariable("VB6_EXE", Environment.ProcessPath);
        try { return new LogCompiler(read); }
        finally { Environment.SetEnvironmentVariable("VB6_EXE", previous); }
    }

    private sealed class LogCompiler(Func<string, string> read) : Vb6Toolchain
    {
        internal override Task<Vb6CompilerRun?> RunVb6Async(string projectPath, string? outputDirectory) =>
            Task.FromResult<Vb6CompilerRun?>(new Vb6CompilerRun(1, read(projectPath)));
    }

    private static IProjectToolchain Toolchain(string id, string caption, ToolchainBuildInput input)
    {
        var toolchain = Substitute.For<IProjectToolchain>();
        toolchain.Id.Returns(id);
        toolchain.CaptionKey.Returns(caption);
        toolchain.Availability.Returns(ToolchainAvailability.Installed);
        toolchain.BuildInput.Returns(input);
        toolchain.RunsProjectCode.Returns(BuildRunsProjectCode.RunsNone);
        toolchain.TargetArchitecture(Arg.Any<ProjectDefinition>()).Returns(Architecture.X64);
        return toolchain;
    }
}
