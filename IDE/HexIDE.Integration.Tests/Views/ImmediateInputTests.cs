using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit;
using HexIDE.Desktop.Server;
using HexIDE.Lsp;
using HexIDE.Localization;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Tools;

namespace HexIDE.Integration.Tests.Views;

public class ImmediateInputTests
{
    [AvaloniaFact]
    public async Task Enter_and_automation_share_the_running_forms_scope_at_an_idle_break()
    {
        // #8257 specifies the active form. SP6 was measured with one form, not several
        // (docs/vb6-fidelity-oracle/the-immediate-window-at-a-break.md, including #8258's joined line).
        await using var owned = new RealComposition();
        var composition = owned.Composition;
        var root = composition.Root;
        var runner = composition.ProjectRunnerService;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDefinition(project, FormComponentClass.Instance, "Form1");
        var label = new ComponentInstance(LabelComponentClass.Instance, "Label1")
            .SetProperty(VBProperties.CaptionProperty, "before")
            .SetProperty(VBProperties.WidthProperty, 120d)
            .SetProperty(VBProperties.HeightProperty, 24d);
        form.UpdateComponents([.. form.Components, label]);
        project.AddForm(form);
        project.StartupForm = form;
        composition.ProjectManager.AddProject(project);
        composition.ProjectManager.StartupProject = project;
        using var context = new IdeContext(composition.ProjectManager, composition.DocumentDockService, Substitute.For<ILspClient>(),
            null!, runner, null!, null!, null!, null!, composition.DebugController, root, null!, null!, null!,
            null!, null!, null!, composition.LocalizationService, null!);
        var automation = new HexIdeTools(context);
        var view = new ImmediateToolView { DataContext = root.Immediate };
        var window = new Window { Content = view, Width = 500, Height = 250 };
        VBFormRuntime? running = null;
        using var opened = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((form, _) => running = form);
        var token = TestContext.Current.CancellationToken;
        try
        {
            runner.StartDefaultProject();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            running.Should().NotBeNull();
            window.Show();
            var editor = view.FindControl<TextEditor>("Editor")!;
            await Enter("?1 + 1");
            root.Immediate.Document.Text.Should().Contain(root.Immediate.BreakModeOnlyNote);
            var whileRunning = await automation.EvaluateAsync("?1 + 1", token);
            whileRunning.Success.Should().BeFalse();
            whileRunning.Error.Should().Contain("running, not paused");

            await Dispatcher.UIThread.InvokeAsync(runner.BreakCurrentProject);
            composition.DebugController.CurrentStop.Should().Be(new StoppedInfo(StopReason.Pause, "", 0));
            await Enter("?qq");
            root.Immediate.Document.Text.ReplaceLineEndings("\n").Should().Be("?qq\n\n");
            await Enter("a = 1: b = 2: ?a + b");
            root.Immediate.Document.Text.ReplaceLineEndings("\n").Should().Be("a = 1: b = 2: ?a + b\n 3 \n");
            var evaluated = await automation.EvaluateAsync("?a", token);
            evaluated.Success.Should().BeTrue(evaluated.Error);
            evaluated.Result.Should().Be(" 1 ");
            await Enter("Form1.Label1.Caption = \"changed\"");
            var caption = running!.GetVisualDescendants().OfType<VBLabel>().Single()
                .GetVisualDescendants().OfType<TextBlock>().Single();
            caption.Text.Should().Be("changed");
            root.Locals.Roots.Should().BeEmpty();
            root.CallStack.Frames.Should().BeEmpty();

            async Task Enter(string line)
            {
                root.Immediate.Document.Text = line;
                editor.CaretOffset = editor.Document.TextLength;
                editor.TextArea.Focus().Should().BeTrue();
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            }
        }
        finally
        {
            if (runner.CanEndProject)
                runner.EndProject();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Enter_prints_the_adapter_failure_if_it_exits_while_evaluating()
    {
        var directory = Directory.CreateTempSubdirectory("hexide-immediate-");
        var token = TestContext.Current.CancellationToken;
        await using var owned = new NoProviderComposition();
        var debugger = owned.Composition.ExternalDebugger;
        var executable = Path.GetFullPath("../../../dotnet" + (OperatingSystem.IsWindows() ? ".exe" : ""),
            System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory());
        var configuration = Path.Combine(directory.FullName, "launch.json");
        await File.WriteAllTextAsync(configuration, System.Text.Json.JsonSerializer.Serialize(new
        {
            executable, arguments = new[] { typeof(Dap.TestAdapter.Program).Assembly.Location, "evaluate" },
            adapterId = "fixture", launch = new { },
        }), token);
        var vm = owned.Composition.Root.Immediate;
        var view = new ImmediateToolView { DataContext = vm };
        var window = new Window { Content = view, Width = 500, Height = 250 };
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        debugger.Changed += () => { if (debugger.CanEvaluate && debugger.Variables.Count > 0) ready.TrySetResult(); };
        string? failure = null;
        Exception? unhandled = null;
        debugger.Failed += message => failure = message;
        void Capture(object sender, DispatcherUnhandledExceptionEventArgs args)
        {
            unhandled = args.Exception;
            args.Handled = true;
        }
        Dispatcher.UIThread.UnhandledException += Capture;
        var run = debugger.StartUnaskedAsync(configuration);
        try
        {
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(20), token);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var editor = view.FindControl<TextEditor>("Editor")!;
            vm.Document.Text = "exit-before-reply";
            editor.CaretOffset = vm.Document.TextLength;
            editor.TextArea.Focus().Should().BeTrue();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            await run.WaitAsync(TimeSpan.FromSeconds(20), token);
            Dispatcher.UIThread.RunJobs();

            unhandled.Should().BeNull();
            failure.Should().NotBeNullOrWhiteSpace();
            vm.Document.Text.ReplaceLineEndings("\n").Should().Be($"exit-before-reply\n{failure}\n");
        }
        finally
        {
            Dispatcher.UIThread.UnhandledException -= Capture;
            await debugger.StopAsync();
            await run.WaitAsync(TimeSpan.FromSeconds(20), token);
            window.Close();
            directory.Delete(recursive: true);
        }
    }

    // The rows VB6 gives: what's typed after a run goes on the empty line below what it printed (#8443).
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(60)]
    public void What_is_typed_lands_after_what_was_printed_before_the_window_was_opened(int lines)
    {
        var vm = new ImmediateToolViewModel(Substitute.For<ILocalizationService>(), Substitute.For<IDebugController>());
        var printed = string.Concat(Enumerable.Range(1, lines).Select(line => $" {line} \n"));
        vm.Document.Text = printed;
        var view = new ImmediateToolView { DataContext = vm };
        var window = new Window { Content = view, Width = 500, Height = 250 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var editor = view.FindControl<TextEditor>("Editor")!;
            editor.TextArea.Focus();
            var text = editor.TextArea.TextView;
            text.EnsureVisualLines();
            text.VisualLines[^1].LastDocumentLine.LineNumber.Should().Be(lines + 1, "the empty line is in view");

            window.KeyTextInput("x");
            vm.Document.Text.Should().Be(printed + "x");

            // As it does once the window is open.
            vm.Document.Insert(vm.Document.TextLength, "\n 7 \n");
            window.KeyTextInput("y");
            vm.Document.Text.Should().Be(printed + "x\n 7 \ny");

            // Scrolled up, left for another tab, and come back to.
            editor.ScrollToHome();
            Dispatcher.UIThread.RunJobs();
            window.Content = null;
            Dispatcher.UIThread.RunJobs();
            window.Content = view;
            Dispatcher.UIThread.RunJobs();
            editor.VerticalOffset.Should().Be(0);
        }
        finally { window.Close(); }
    }

    // For i = 1 To 40: Debug.Print "line"; i: Next (#9266).
    [AvaloniaFact]
    public void What_is_printed_comes_into_view_unless_somebody_has_scrolled_up()
    {
        var vm = new ImmediateToolViewModel(Substitute.For<ILocalizationService>(), Substitute.For<IDebugController>());
        var view = new ImmediateToolView { DataContext = vm };
        var window = new Window { Content = view, Width = 500, Height = 250 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            var editor = view.FindControl<TextEditor>("Editor")!;
            var text = editor.TextArea.TextView;
            Print(1, 5);
            editor.VerticalOffset.Should().Be(0, "all of it is in view");

            Print(6, 40);
            InView().Should().EndWith(41).And.NotContain(1, "the window has far fewer lines than that");
            var last = text.GetVisualTopByDocumentLine(41) + text.DefaultLineHeight;
            (last - editor.VerticalOffset).Should().BeApproximately(text.Bounds.Height, 1, "it's the window's last line");
            Print(41, 60);
            InView().Should().EndWith(61);

            Wheel(2);
            var read = InView();
            read[^1].Should().BeInRange(50, 60, "the wheel goes up from there by a few lines");
            Print(61, 90);
            InView().Should().Equal(read, "somebody is reading there");

            Wheel(-100);
            Print(91, 100);
            InView().Should().EndWith(101);

            // The window is made much higher, and lower again.
            window.Height = 700;
            Dispatcher.UIThread.RunJobs();
            Print(101, 160);
            InView().Should().EndWith(161);
            window.Height = 250;
            Dispatcher.UIThread.RunJobs();
            Print(161, 170);
            InView().Should().EndWith(171);

            // Back to the end while the program goes on printing: what isn't on the screen yet doesn't count.
            Wheel(100);
            Print(171, 180);
            InView().Should().StartWith(1);
            vm.Document.Insert(vm.Document.TextLength, "line 181 \n");
            ((IScrollable)text).Offset = new Vector(0, text.GetVisualTopByDocumentLine(181) + text.DefaultLineHeight - text.Bounds.Height);
            Dispatcher.UIThread.RunJobs();
            InView().Should().EndWith(182);

            // Everything is deleted by somebody who stands at the top.
            Wheel(100);
            vm.Document.Remove(0, vm.Document.TextLength);
            Dispatcher.UIThread.RunJobs();
            Print(1, 40);
            InView().Should().EndWith(41);

            // One long line is followed down and not along.
            vm.Document.Insert(vm.Document.TextLength, new string('x', 5000));
            Dispatcher.UIThread.RunJobs();
            editor.HorizontalOffset.Should().Be(0);

            void Print(int from, int to)
            {
                for (var i = from; i <= to; i++)
                    vm.Document.Insert(vm.Document.TextLength, $"line {i} \n");
                Dispatcher.UIThread.RunJobs();
            }

            void Wheel(int up)
            {
                window.MouseWheel(new Point(100, 100), new Vector(0, up));
                Dispatcher.UIThread.RunJobs();
            }

            int[] InView()
            {
                text.EnsureVisualLines();
                return [.. text.VisualLines.Select(line => line.FirstDocumentLine.LineNumber)];
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Pending_enter_is_not_resubmitted_and_reply_survives_replaced_document_lines()
    {
        var interpreter = Substitute.For<IDebugController>();
        interpreter.State.Returns(DebugState.Paused);
        var reply = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        interpreter.EvaluateAsync("? answer").Returns(reply.Task);
        var vm = new ImmediateToolViewModel(Substitute.For<ILocalizationService>(), interpreter);
        var view = new ImmediateToolView { DataContext = vm };
        var window = new Window { Content = view, Width = 500, Height = 250 };
        window.Show();
        try
        {
            var editor = view.FindControl<TextEditor>("Editor")!;
            vm.Document.Text = "? answer";
            editor.CaretOffset = vm.Document.TextLength;
            void Enter() => editor.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter,
                KeyModifiers = KeyModifiers.None,
            });
            Enter();
            await interpreter.Received(1).EvaluateAsync("? answer");
            // Simulate clearing/editing the console while adapter output arrives. The original
            // DocumentLine no longer exists, so completion must not use its EndOffset.
            vm.Document.Text = "adapter output\nsecond command";
            editor.CaretOffset = vm.Document.TextLength;
            Enter();
            await interpreter.DidNotReceive().EvaluateAsync("second command");
            var printed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            vm.Document.Changed += (_, _) =>
            {
                if (vm.Document.Text.EndsWith("42\n", StringComparison.Ordinal)) printed.TrySetResult();
            };
            reply.SetResult("42");
            await printed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            vm.Document.Text.Should().Be("adapter output\nsecond command\n42\n");
        }
        finally { window.Close(); }
    }
}
