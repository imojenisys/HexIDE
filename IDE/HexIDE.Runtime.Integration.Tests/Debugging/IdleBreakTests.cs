using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Runtime;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Debugging;

// Measured in VB6's IDE: #4261's comments, oracle PR #4270 (also #4269).
// #4449: https://github.com/hexide-io/HexIDE/issues/4449 (SP6, 2026-11-18; oracle PR #4651).
// #4619: docs/vb6-fidelity-oracle/break-on-an-idle-program-and-a-step-off-an-event-handler.md.
public class IdleBreakTests
{
    private sealed class Sink : IDeserializeErrorSink { public void LogError(string message) => throw new Exception(message); }

    private static async Task WaitForStop(DebugController debug)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (debug.State != DebugState.Paused && DateTime.UtcNow < deadline)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }
        debug.State.Should().Be(DebugState.Paused);
    }

    // SP6, docs/vb6-fidelity-oracle/the-immediate-window-at-a-break.md. With several open forms,
    // which one supplies the scope was not measured. #8257 specifies Screen.ActiveForm.
    [AvaloniaTheory]
    [InlineData("?1 + 1", " 2 ", null, null)]
    [InlineData("?Form1.Text1.Text", "hello", null, null)]
    [InlineData("?Form1.p", " 6 ", null, null)]
    [InlineData("?g", " 7 ", null, null)]
    [InlineData("?m", " 5 ", null, null)]
    [InlineData("?h", "\n", null, null)]
    [InlineData("?qq", "\n", null, null)]
    [InlineData("Form1.Command1.Enabled = False", "", "?Form1.Command1.Enabled", "False")]
    [InlineData("Form1.p = 60: g = 70", "", "?Form1.p; g", " 60  70 ")]
    [InlineData("a = 1: b = 2: ?a + b", " 3 ", "?a", " 1 ")]
    public async Task Immediate_evaluates_in_an_idle_break(string input, string answer, string? read, string? printed)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.TextBox Text1
                  Text = "hello"
               End
               Begin VB.CommandButton Command1
               End
            End
            Attribute VB_Name = "Form1"
            Private m As Integer
            Public p As Integer
            Private Sub Form_Load()
                m = 5
                p = 6
                g = 7
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Public g As Integer\r\nPrivate h As Integer\r\n");
        project.AddModule(module);
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            Dispatcher.UIThread.RunJobs();
            (await debug.EvaluateAsync(input)).Should().BeNull();
            await Dispatcher.UIThread.InvokeAsync(debug.Pause);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Pause, "", 0));

            using var assertions = new AwesomeAssertions.Execution.AssertionScope();
            (await debug.EvaluateAsync(input)).Should().Be(answer);
            if (read is not null)
                (await debug.EvaluateAsync(read)).Should().Be(printed);
            debug.GetLocals().Should().BeNull();
            debug.GetCallStack().Should().BeEmpty();
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
            await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>A procedure's undeclared variable is its own, new at each call, and one made in the Immediate window at an idle break is another (measured,
    /// SP6, 2027-01-01, the-immediate-window-at-a-break.md).</summary>
    [AvaloniaFact]
    public async Task A_name_made_at_an_idle_break_is_none_of_the_programs()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
            End
            Attribute VB_Name = "Form1"
            Private m As Integer
            Private Sub Form_Click()
                total = total + 1
                m = m + 1
                Caption = total & " " & m
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            Dispatcher.UIThread.RunJobs();
            await Dispatcher.UIThread.InvokeAsync(debug.Pause);
            (await debug.EvaluateAsync("total = 100: m = 10")).Should().BeEmpty();
            (await debug.EvaluateAsync("?total; m")).Should().Be(" 100  10 ");
            debug.Continue();
            for (var click = 1; click <= 2; click++)
            {
                // Far enough apart to be no double click.
                var at = new Point(20 + 40 * click, 20);
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                window.Title.Should().Be("1 " + (10 + click));
            }

            await Dispatcher.UIThread.InvokeAsync(debug.Pause);
            (await debug.EvaluateAsync("?total; m")).Should().Be(" 100  12 ");

            // Stopped in the procedure, only its own is there. What that's given, the procedure goes on with, and it ends with the call.
            var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
            debug.SetBreakpoints("Form1", [Array.FindIndex(lines, line => line.Trim() == "total = total + 1") + 1]);
            debug.Continue();
            window.MouseDown(new Point(180, 20), MouseButton.Left);
            window.MouseUp(new Point(180, 20), MouseButton.Left);
            await WaitForStop(debug);
            (await debug.EvaluateAsync("?total")).Should().Be("\n");
            (await debug.EvaluateAsync("total = 50")).Should().BeEmpty();
            debug.Continue();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            window.Title.Should().Be("51 13");
            await Dispatcher.UIThread.InvokeAsync(debug.Pause);
            (await debug.EvaluateAsync("?total")).Should().Be(" 100 ");
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
            await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task Immediate_uses_public_scope_at_an_idle_break_without_an_active_form()
    {
        // #8257 specifies the public fallback. Load alone leaves Screen.ActiveForm Nothing
        // (docs/vb6-fidelity-oracle/the-screen-object.md).
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
            End
            Attribute VB_Name = "Form1"
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Public g As Integer\r\nPrivate h As Integer\r\nSub Main()\r\n    Load Form1\r\nEnd Sub\r\n");
        project.AddModule(module);
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunMadeProgram(project, cancellation.Token, out _, debug);
        try
        {
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            run.IsCompleted.Should().BeFalse();
            await Dispatcher.UIThread.InvokeAsync(debug.Pause);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Pause, "", 0));

            using var assertions = new AwesomeAssertions.Execution.AssertionScope();
            (await debug.EvaluateAsync("?Screen.ActiveForm Is Nothing")).Should().Be("True");
            (await debug.EvaluateAsync("g = 7")).Should().BeEmpty();
            (await debug.EvaluateAsync("?g")).Should().Be(" 7 ");
            (await debug.EvaluateAsync("?h")).Should().Contain("Variable not defined");
            (await debug.EvaluateAsync("h = 6")).Should().Contain("Variable not defined");
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
    }

    [AvaloniaFact]
    public async Task Step_Out_from_Stop_carries_to_the_next_Timer_declaration_and_Continue_clears_it()
    {
        // VB6 SP6 measurement in #4449 (2026-11-18): Out carries, including from Stop.
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.Timer Timer1
                  Interval = 100
               End
            End
            Attribute VB_Name = "Form1"
            Private n As Integer
            Private Sub Timer1_Timer()
                n = n + 1
                If n = 1 Then Stop
                Caption = "tick " & n
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
        var declaration = Array.FindIndex(lines, l => l == "Private Sub Timer1_Timer()") + 1;
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            await WaitForStop(debug);
            debug.CurrentStop!.Value.Reason.Should().Be(StopReason.StopStatement);
            debug.StepOut();
            await WaitForStop(debug);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
            window.Title.Should().Be("tick 1");
            debug.StepOut();
            await WaitForStop(debug);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
            window.Title.Should().Be("tick 2");
            debug.Continue();
            await Task.Delay(350, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            debug.State.Should().Be(DebugState.Running);
            window.Title.Should().NotBe("tick 2");
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData("StartInto")]
    [InlineData("StartOver")]
    [InlineData("ShowInto")]
    [InlineData("ShowOver")]
    [InlineData("LastOver")]
    [InlineData("CarryInto")]
    [InlineData("CarryOut")]
    [InlineData("CarryOver")]
    public async Task Sub_Main_uses_the_measured_declarations_ends_and_idle_carry(string action)
    {
        // Each position and the Into/Out versus Over distinction were measured in VB6 SP6 (#4449).
        var project = new ProjectDefinition(VBProjectType.EXE, "P") { StartsAtSubMain = true };
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.Timer Timer1
                  Interval = 100
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
                Caption = "loaded"
            End Sub
            Private Sub Timer1_Timer()
                Debug.Print "tick"
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Sub Main()\r\n    Form1.Show\r\n    Debug.Print \"main\"\r\nEnd Sub\r\n");
        project.AddModule(module);
        var mainLines = FormCodeText.WholeFile(module).ReplaceLineEndings("\n").Split('\n');
        int MainLine(string text) => Array.IndexOf(mainLines, text) + 1;
        var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
        int LineOf(string text) => Array.IndexOf(lines, text) + 1;
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        if (action == "StartInto") debug.StepInto();
        else if (action == "StartOver") debug.StepOver();
        else debug.SetBreakpoints("Module1", [action.StartsWith("Show", StringComparison.Ordinal) ? MainLine("    Form1.Show") :
            action is "CarryInto" or "CarryOver" ? MainLine("End Sub") : MainLine("    Debug.Print \"main\"")]);
        var printed = new List<string>();
        VBDebugConsole.Output += printed.Add;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunMadeProgram(project, cancellation.Token, out _, debug);
        try
        {
            await WaitForStop(debug);
            debug.ClearBreakpoints();
            if (action.StartsWith("Start", StringComparison.Ordinal))
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Module1", MainLine("Sub Main()")));
            else if (action.StartsWith("Show", StringComparison.Ordinal))
            {
                if (action == "ShowInto") debug.StepInto(); else debug.StepOver();
                await WaitForStop(debug);
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step,
                    action == "ShowInto" ? "Form1" : "Module1",
                    action == "ShowInto" ? LineOf("Private Sub Form_Load()") : MainLine("    Debug.Print \"main\"")));
                if (action == "ShowInto")
                    (await debug.EvaluateAsync("Caption")).Should().NotBe("loaded", "Load has not executed its first statement");
                printed.Should().BeEmpty();
            }
            else if (action == "LastOver")
            {
                debug.StepOver();
                await WaitForStop(debug);
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Module1", MainLine("End Sub")));
                printed.Should().Equal("main");
            }
            else
            {
                if (action == "CarryInto") debug.StepInto();
                else if (action == "CarryOut") debug.StepOut();
                else debug.StepOver();
                if (action == "CarryOver")
                {
                    await Task.Delay(350, TestContext.Current.CancellationToken);
                    Dispatcher.UIThread.RunJobs();
                    debug.State.Should().Be(DebugState.Running);
                    printed.Should().Contain("tick");
                }
                else
                {
                    await WaitForStop(debug);
                    debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", LineOf("Private Sub Timer1_Timer()")));
                    printed.Should().Equal(new[] { "main" }, "the next event has not executed a statement");
                }
            }
        }
        finally
        {
            // Finish the synchronous Show before cancelling the host that owns its window.
            debug.Continue();
            Dispatcher.UIThread.RunJobs();
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= printed.Add;
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [AvaloniaFact]
    public async Task Step_over_a_statement_raising_an_event_keeps_the_outer_chains_depth()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project,
            "VERSION 5.00\r\nBegin VB.Form Form1\r\n   ClientHeight = 3000\r\n   ClientWidth = 4000\r\n"
            + "   Begin VB.TextBox Text1\r\n      Height = 300\r\n      Width = 1000\r\n   End\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n"
            + "Private Sub Form_Click()\r\n    Text1.Text = \"changed\"\r\n    Caption = \"after\"\r\nEnd Sub\r\n"
            + "Private Sub Text1_Change()\r\n    Caption = \"nested\"\r\nEnd Sub\r\n", new Sink())!;
        project.AddForm(form);
        var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
        var first = Array.FindIndex(lines, l => l.Contains("Text1.Text =", StringComparison.Ordinal)) + 1;
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        debug.SetBreakpoints("Form1", [first]);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            Dispatcher.UIThread.RunJobs();
            window.MouseDown(new Point(180, 150), MouseButton.Left);
            window.MouseUp(new Point(180, 150), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            debug.CurrentStop!.Value.Line.Should().Be(first);
            debug.StepOver();
            Dispatcher.UIThread.RunJobs();
            debug.CurrentStop!.Value.Line.Should().Be(first + 1, "the nested Change must not clear or steal Step Over (D4)");
            window.Title.Should().Be("nested");
            debug.GetCallStack().Select(f => f.ProcName).Should().Equal("Form_Click");
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [AvaloniaFact]
    public async Task Step_into_stops_on_a_Timer_handlers_end_then_the_next_ticks_declaration()
    {
        // #4619, the oracle page above: six F8s reach the next tick's declaration.
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.Timer Timer1
                  Interval = 500
               End
            End
            Attribute VB_Name = "Form1"
            Private n As Integer
            Private Sub Timer1_Timer()
                n = n + 1
                x = n * 2
                Caption = "Form1 " & n
            End Sub
            """.ReplaceLineEndings("\r\n"), new Sink())!;
        project.AddForm(form);
        var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
        var declaration = Array.FindIndex(lines, l => l == "Private Sub Timer1_Timer()") + 1;
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            Dispatcher.UIThread.RunJobs();
            debug.Pause();
            debug.CurrentStop!.Value.Line.Should().Be(0);
            debug.StepInto();
            await WaitForStop(debug);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
            for (var offset = 1; offset <= 4; offset++)
            {
                debug.StepInto();
                await WaitForStop(debug);
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration + offset));
            }
            window.Title.Should().Be("Form1 1");
            debug.StepInto();
            await WaitForStop(debug);
            debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
            window.Title.Should().Be("Form1 1", "the next tick has not executed its first statement");
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [AvaloniaTheory]
    [InlineData("Continue")]
    [InlineData("Into")]
    [InlineData("Over")]
    [InlineData("Carry")]
    public async Task Idle_pause_and_resume_through_the_next_pointer_event(string resume)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project,
            "VERSION 5.00\r\nBegin VB.Form Form1\r\n   ClientHeight = 3000\r\n   ClientWidth = 4000\r\nEnd\r\nAttribute VB_Name = \"Form1\"\r\n"
            + "Private Sub Form_Click()\r\n    Caption = \"clicked\"\r\n    Caption = \"done\"\r\nEnd Sub\r\n", new Sink())!;
        project.AddForm(form);
        var lines = FormCodeText.WholeFile(form).ReplaceLineEndings("\n").Split('\n');
        var declaration = Array.FindIndex(lines, l => l == "Private Sub Form_Click()") + 1;
        var debug = new DebugController { TimeSliceMs = null };
        debug.Reset();
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var run = VBLoader.RunForm(form, cancellation.Token, out var window, debug);
        try
        {
            Dispatcher.UIThread.RunJobs();
            if (resume != "Carry")
            {
                debug.Pause();
                debug.State.Should().Be(DebugState.Paused);
                debug.CurrentStop!.Value.Reason.Should().Be(StopReason.Pause);
                debug.CurrentStop.Value.Line.Should().Be(0, "idle Break has no current statement");
                debug.GetCallStack().Should().BeEmpty();
                debug.GetLocals().Should().BeNull();
                if (resume == "Continue") debug.Continue();
                else if (resume == "Into") debug.StepInto();
                else debug.StepOver();
                debug.State.Should().Be(DebugState.Running);
                debug.CurrentStop.Should().BeNull();
            }
            else debug.SetBreakpoints("Form1", [declaration + 1]);
            window.MouseDown(new Point(180, 150), MouseButton.Left);
            window.MouseUp(new Point(180, 150), MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            if (resume == "Continue")
            {
                debug.State.Should().Be(DebugState.Running);
                window.Title.Should().Be("done");
            }
            else
            {
                if (resume == "Carry")
                {
                    debug.CurrentStop!.Value.Line.Should().Be(declaration + 1);
                    debug.ClearBreakpoints();
                }
                else
                {
                    debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
                    debug.GetCallStack().Should().ContainSingle().Which.ProcName.Should().Be("Form_Click");
                    window.Title.Should().NotBe("clicked");
                    if (resume == "Into") debug.StepInto();
                    else debug.StepOver();
                    Dispatcher.UIThread.RunJobs();
                    debug.CurrentStop!.Value.Line.Should().Be(declaration + 1);
                }
                debug.StepOver();
                Dispatcher.UIThread.RunJobs();
                debug.CurrentStop!.Value.Line.Should().Be(declaration + 2);
                debug.StepOver();
                Dispatcher.UIThread.RunJobs();
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration + 3));
                debug.StepOver();
                Dispatcher.UIThread.RunJobs();
                debug.State.Should().Be(DebugState.Running);
                debug.CurrentStop.Should().BeNull();
                // The fourth Shift+F8 ran off the handler; its step survives until another click (#4269).
                window.MouseDown(new Point(210, 150), MouseButton.Left);
                window.MouseUp(new Point(210, 150), MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                debug.CurrentStop.Should().Be(new StoppedInfo(StopReason.Step, "Form1", declaration));
            }
        }
        finally
        {
            debug.Stop();
            cancellation.Cancel();
            Dispatcher.UIThread.RunJobs();
            window.Close();
        }
        await run.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }
}
