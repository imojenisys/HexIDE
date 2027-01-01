using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class TimerEventOrderTests
{
    // VB6 SP6, native and p-code, #8269: 90 ms started first and 30 ms second, both due during the click.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Waiting_ticks_run_in_due_order_at_the_end_of_a_click_or_at_DoEvents(bool doEvents)
    {
        using var run = new Run($"""
            Private Sub Command1_Click()
                Timer1.Interval = 90: Timer1.Enabled = True
                Timer2.Interval = 30: Timer2.Enabled = True
                Debug.Print "release"
                {(doEvents ? "DoEvents" : "")}
                Debug.Print "end"
            End Sub
            Private Sub Timer1_Timer()
                Debug.Print "one"
            End Sub
            Private Sub Timer2_Timer()
                Debug.Print "two"
            End Sub
            """);
        var one = run.Timer("Form1", "Timer1");
        var two = run.Timer("Form1", "Timer2");
        run.PauseAtRelease("Form1");
        run.Click("Form1");
        run.Clock = 400;
        MakeDue(one, two);
        Dispatcher.UIThread.RunJobs();
        run.CheckWaiting("Form1", 2);

        run.Continue();
        run.Printed.Should().Equal(doEvents ? ["release", "two", "one", "end"] : ["release", "end", "two", "one"]);
    }

    // #8269's queue rule applied to three controls. #4785 measures independent identities across forms and array indices.
    [AvaloniaFact]
    public void A_modal_wait_orders_ticks_from_two_array_elements_and_another_forms_Timer()
    {
        using var run = new Run("""
            Private Sub Command1_Click()
                Timer1(0).Interval = 90: Timer1(0).Enabled = True
                Timer1(1).Interval = 60: Timer1(1).Enabled = True
                Form2.Show vbModal
                Debug.Print "returned"
            End Sub
            Private Sub Timer1_Timer(Index As Integer)
                Debug.Print "array " & Index
            End Sub
            """, array: true, modalCode: """
            Private Sub Command1_Click()
                Timer1.Interval = 30: Timer1.Enabled = True
                Debug.Print "release"
            End Sub
            Private Sub Timer1_Timer()
                Debug.Print "modal timer"
            End Sub
            """);
        var first = run.Timer("Form1", "Timer1", 0);
        var second = run.Timer("Form1", "Timer1", 1);
        run.Click("Form1");
        var modal = run.Timer("Form2", "Timer1");
        run.PauseAtRelease("Form2");
        run.Click("Form2");
        run.Clock = 400;
        MakeDue(first, second, modal);
        Dispatcher.UIThread.RunJobs();
        run.CheckWaiting("Form2", 3);

        run.Continue();
        run.Printed.Should().Equal("release", "modal timer", "array 1", "array 0");
    }

    // Scheduled deadlines follow the last tick or an Interval assignment inside it (#8269).
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_next_tick_uses_its_new_deadline_after_a_callback(bool changesInterval)
    {
        using var run = new Run($"""
            Private begun As Boolean
            Private Sub Command1_Click()
                If Not begun Then
                    Timer1.Interval = 90: Timer1.Enabled = True
                    Timer2.Interval = 150: Timer2.Enabled = True
                    begun = True
                End If
                Debug.Print "release"
            End Sub
            Private Sub Timer1_Timer()
                {(changesInterval ? "Timer1.Interval = 20" : "")}
                Debug.Print "one"
            End Sub
            Private Sub Timer2_Timer()
                Debug.Print "two"
            End Sub
            """);
        var one = run.Timer("Form1", "Timer1");
        var two = run.Timer("Form1", "Timer2");
        run.Click("Form1");
        run.Clock = 100;
        MakeDue(one);
        Dispatcher.UIThread.RunJobs();
        run.Printed.Should().Equal("release", "one");
        run.Printed.Clear();

        run.PauseAtRelease("Form1");
        run.Click("Form1");
        run.Clock = 400;
        // The second Timer1 deadline is 120 with the assignment and 190 without it. Timer2's first is still 150.
        MakeDue(changesInterval ? two : one);
        Dispatcher.UIThread.RunJobs();
        MakeDue(changesInterval ? one : two);
        Dispatcher.UIThread.RunJobs();
        run.CheckWaiting("Form1", 2);

        run.Continue();
        run.Printed.Should().Equal(changesInterval ? ["release", "one", "two"] : ["release", "two", "one"]);
    }

    private const BindingFlags NonPublicInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static DispatcherTimer DispatcherTimerOf(VBTimer timer) =>
        typeof(VBTimer).GetField("timer", NonPublicInstance)!.GetValue(timer).Should().BeOfType<DispatcherTimer>().Which;

    private static void MakeDue(params VBTimer[] timers)
    {
        // As in the status-bar expiry test: promote Avalonia's timer jobs without sleeping or calling the Tick delegate.
        var due = typeof(DispatcherTimer).GetProperty("DueTimeInMs", NonPublicInstance)!;
        foreach (var timer in timers)
            due.SetValue(DispatcherTimerOf(timer), 0L);
        typeof(Dispatcher).GetMethod("RescheduleTimers", NonPublicInstance)!.Invoke(Dispatcher.UIThread, null);
        typeof(Dispatcher).GetMethod("PromoteTimers", NonPublicInstance)!.Invoke(Dispatcher.UIThread, null);
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private sealed class Run : IDisposable
    {
        private readonly ProjectDefinition project = new(VBProjectType.EXE, "P");
        private readonly CancellationTokenSource cancel = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        private readonly Dictionary<string, VBFormRuntime> opened = new();
        private readonly HashSet<VBTimer> controlled = [];
        private readonly DebugController debug = new() { TimeSliceMs = null };
        private readonly IDisposable watch;

        public long Clock { get; set; }
        public List<string> Printed { get; } = [];

        public Run(string code, bool array = false, string? modalCode = null)
        {
            var form = AddForm("Form1", code, array ? TimerBlock("Timer1", "Index = 0") + TimerBlock("Timer1", "Index = 1")
                : TimerBlock("Timer1") + TimerBlock("Timer2"));
            if (modalCode is not null)
                AddForm("Form2", modalCode, TimerBlock("Timer1"));
            watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((w, _) => opened[w.Title!] = w);
            VBDebugConsole.Output += Printed.Add;
            VBTimer.Armed += HoldDispatcherTimer;
            debug.Reset();
            VBLoader.RunForm(form, cancel.Token, out _, debug);
            Dispatcher.UIThread.RunJobs();
        }

        private static string TimerBlock(string name, string index = "") => $"""

               Begin VB.Timer {name}
                  Enabled = 0
                  {index}
               End
            """;

        private FormDefinition AddForm(string name, string code, string timers)
        {
            var source = $"""
                VERSION 5.00
                Begin VB.Form {name}
                   Caption = "{name}"
                   ClientHeight = 3000
                   ClientWidth = 4000
                   Begin VB.CommandButton Command1
                      Height = 400
                      Width = 1200
                      Left = 120
                      Top = 120
                   End{timers}
                End
                Attribute VB_Name = "{name}"
                {code}
                """;
            var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new Sink())!;
            project.AddForm(form);
            return form;
        }

        public VBTimer Timer(string form, string name, int? index = null)
        {
            var timer = opened[form].GetLogicalDescendants().OfType<VBTimer>()
                .Single(t => VBProps.GetName(t) == name && VBProps.GetIndex(t) == index);
            controlled.Add(timer);
            timer.Clock = () => Clock;
            return timer;
        }

        private void HoldDispatcherTimer(VBTimer timer)
        {
            if (controlled.Contains(timer))
                DispatcherTimerOf(timer).Interval = TimeSpan.FromDays(1);
        }

        public void PauseAtRelease(string form)
        {
            var source = FormCodeText.WholeFile(project.Forms.Single(f => f.Name == form)).ReplaceLineEndings("\n").Split('\n');
            debug.SetBreakpoints(form, [Array.FindIndex(source, line => line.Contains("Debug.Print \"release\"")) + 1]);
        }

        public void Click(string form)
        {
            var window = opened[form];
            var button = window.GetLogicalDescendants().OfType<VBCommandButton>().Single();
            var centre = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
            window.MouseDown(centre, MouseButton.Left);
            window.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
        }

        public void CheckWaiting(string form, int ticks)
        {
            debug.State.Should().Be(DebugState.Paused);
            opened[form].Context.Events.WaitingCount.Should().Be(ticks);
            Printed.Should().BeEmpty();
        }

        public void Continue()
        {
            debug.Continue();
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose()
        {
            debug.Stop();
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
            watch.Dispose();
            VBTimer.Armed -= HoldDispatcherTimer;
            VBDebugConsole.Output -= Printed.Add;
            cancel.Dispose();
        }
    }
}
