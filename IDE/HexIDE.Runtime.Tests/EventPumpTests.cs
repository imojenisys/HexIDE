using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// <see cref="EventPump"/>'s queue on its own (#766): what waits behind a running handler, and how it is coalesced. A
/// handler that suspends is one awaiting a gate the test opens, bracketed as the interpreter brackets its own awaits.
/// </summary>
public class EventPumpTests
{
    private static Func<Task> Logs(List<string> ran, string what) => () =>
    {
        ran.Add(what);
        return Task.CompletedTask;
    };

    // A handler that suspends until the gate opens, so everything raised meanwhile has to wait for it.
    private static void RaiseBusy(EventPump pump, List<string> ran, TaskCompletionSource gate) =>
        pump.Raise("Busy_Click", async () =>
        {
            await pump.WhileSuspended(new ValueTask(gate.Task));
            ran.Add("busy");
        });

    // The real pump runs on one UI thread. Keep its continuations serialized here too (#3516).
    private sealed class PumpContext : SynchronizationContext
    {
        private readonly object sync = new();
        private readonly int pumpThread = Environment.CurrentManagedThreadId;
        private bool ended;
        public readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> Pending = new();

        // Posts that came from another thread. Each one waited for a thread-pool thread to make it, and under a loaded
        // full run that wait outlasted OnPump's 10 seconds (#4478).
        public int FromOtherThreads { get; private set; }

        public override void Post(SendOrPostCallback callback, object? state)
        {
            lock (sync)
            {
                if (ended)
                    return;
                if (Environment.CurrentManagedThreadId != pumpThread)
                    FromOtherThreads++;
                Pending.Add((callback, state));
            }
        }

        public void End()
        {
            lock (sync)
            {
                ended = true;
                Pending.Dispose();
            }
        }
    }

    private static void OnPump(Func<Task> test)
    {
        var previous = SynchronizationContext.Current;
        var context = new PumpContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            // The whole test's time limit is kept here, on the pump's own thread. A test that awaited WaitAsync with a
            // timeout instead depended on the thread pool to come back (#4478).
            var clock = Stopwatch.StartNew();
            var finished = test();
            while (!finished.IsCompleted)
            {
                var left = TimeSpan.FromSeconds(10) - clock.Elapsed;
                context.Pending.TryTake(out var work, left > TimeSpan.Zero ? left : TimeSpan.Zero)
                    .Should().BeTrue("the test must finish within 10 seconds");
                work.Callback(work.State);
            }
            finished.GetAwaiter().GetResult();
            context.FromOtherThreads.Should().Be(0, "every continuation must come back on the pump's own thread (#4478)");
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
            context.End();
        }
    }

    private static Task WhenIdle(EventPump pump)
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        pump.WhenIdle(() =>
        {
            finished.SetResult();
            return Task.CompletedTask;
        });
        return finished.Task;
    }

    [Fact]
    public void A_post_after_the_test_pump_ends_is_dropped()
    {
        // A continuation can post after OnPump returns; it must neither kill the host nor run outside the pump (#4638).
        SynchronizationContext? captured = null;
        OnPump(() =>
        {
            captured = SynchronizationContext.Current;
            return Task.CompletedTask;
        });

        var ran = false;
        Action post = () => captured!.Post(_ => ran = true, null);
        post.Should().NotThrow();
        ran.Should().BeFalse();
    }

    [Fact]
    public void Sibling_events_from_one_statement_wait_for_the_first_suspended_handler() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        // Run completes after the outer walk unwinds; opening the gate alone does not (#3516).
        var finished = pump.Run("Click", () =>
        {
            pump.Raise("SelChange", async () =>
            {
                await pump.WhileSuspended(new ValueTask(gate.Task));
                ran.Add("SelChange");
            });
            pump.Raise("Change", Logs(ran, "Change"));
            return Task.FromResult(0);
        });

        ran.Should().BeEmpty();
        gate.SetResult();
        await finished;
        ran.Should().Equal("SelChange", "Change");
        pump.IsIdle.Should().BeTrue();
    });

    [Fact]
    public void Events_that_come_while_a_handler_is_suspended_run_after_it_in_the_order_they_came() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        RaiseBusy(pump, ran, gate);
        pump.Raise("Command1_Click", Logs(ran, "one"));
        pump.Raise("Command2_Click", Logs(ran, "two"));

        ran.Should().BeEmpty("both wait for the suspended handler");
        var finished = WhenIdle(pump);
        gate.SetResult();
        await finished;
        ran.Should().Equal("busy", "one", "two");
    });

    [Fact]
    public void A_move_updates_only_a_move_at_the_back_of_the_queue() => OnPump(async () =>
    {
        // Inferred from how Windows coalesces WM_MOUSEMOVE: a move never reaches past a press, but a move of another
        // control right behind one is folded into it, since the program's input is one queue.
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        RaiseBusy(pump, ran, gate);
        pump.Raise("Command1_MouseMove", Logs(ran, "move 1"), EventCoalescing.Latest);
        pump.Raise("Command1_MouseDown", Logs(ran, "down"));
        pump.Raise("Command1_MouseMove", Logs(ran, "move 2"), EventCoalescing.Latest);
        pump.Raise("Command1_MouseMove", Logs(ran, "move 3"), EventCoalescing.Latest);
        pump.Raise("Label1_MouseMove", Logs(ran, "label move"), EventCoalescing.Latest);
        var finished = WhenIdle(pump);
        gate.SetResult();
        await finished;

        ran.Should().Equal("busy", "move 1", "down", "label move");
    });

    [Fact]
    public void Ticks_of_one_Timer_wait_as_one_and_ticks_of_another_wait_beside_them() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        RaiseBusy(pump, ran, gate);
        pump.Raise("Timer1_Timer", Logs(ran, "timer 1"), EventCoalescing.Timer);
        pump.Raise("Timer2_Timer", Logs(ran, "timer 2"), EventCoalescing.Timer);
        pump.Raise("Timer1_Timer", Logs(ran, "timer 1 again"), EventCoalescing.Timer);
        var finished = WhenIdle(pump);
        gate.SetResult();
        await finished;

        ran.Should().Equal("busy", "timer 1", "timer 2");
    });

    // #8269 measures the due-time order. The issue's review also specifies the tie and queue boundaries.
    [Theory]
    [InlineData(90, 30L, 60, "two", "three", "one")]
    [InlineData(30, 30L, 30, "one", "two", "three")]
    [InlineData(90, null, 30, "one", "two", "three")]
    public void Waiting_Timer_ticks_sort_stably_where_their_due_times_are_known(long first, long? second, long third,
        string a, string b, string c) => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RaiseBusy(pump, ran, gate);
        pump.Raise("Timer1_Timer", Logs(ran, "one"), EventCoalescing.Timer, null, first);
        pump.Raise("Timer2_Timer", Logs(ran, "two"), EventCoalescing.Timer, null, second);
        pump.Raise("Timer3_Timer", Logs(ran, "three"), EventCoalescing.Timer, null, third);
        var finished = WhenIdle(pump);
        gate.SetResult();
        await finished;

        ran.Should().Equal("busy", a, b, c);
    });

    [Fact]
    public void A_click_keeps_earlier_and_later_Timer_ticks_apart() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RaiseBusy(pump, ran, gate);
        pump.Raise("Timer1_Timer", Logs(ran, "one"), EventCoalescing.Timer, null, 90);
        pump.Raise("Command1_Click", Logs(ran, "click"));
        pump.Raise("Timer2_Timer", Logs(ran, "two"), EventCoalescing.Timer, null, 30);
        pump.Raise("Timer1_Timer", Logs(ran, "duplicate"), EventCoalescing.Timer, null, 10);
        var finished = WhenIdle(pump);
        gate.SetResult();
        await finished;

        ran.Should().Equal("busy", "one", "click", "two");
    });

    [Fact]
    public void A_modal_wait_runs_waiting_Timer_ticks_in_due_order() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var shown = true;
        pump.Raise("Command1_Click", async () =>
        {
            await pump.WhileModal(() => shown);
            ran.Add("returned");
        });
        pump.Raise("Timer1_Timer", Logs(ran, "one"), EventCoalescing.Timer, null, 90);
        pump.Raise("Timer2_Timer", Logs(ran, "two"), EventCoalescing.Timer, null, 30);
        pump.Raise("Close_Click", () =>
        {
            shown = false;
            return Task.CompletedTask;
        });
        await WhenIdle(pump);

        ran.Should().Equal("two", "one", "returned");
    });

    [Fact]
    public void Waiting_Timer_ticks_match_a_stable_sort_of_each_run_of_timed_ticks() => OnPump(async () =>
    {
        var random = new Random(8269);
        for (var trial = 0; trial < 500; trial++)
        {
            var pump = new EventPump();
            var ran = new List<string>();
            var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            RaiseBusy(pump, ran, gate);
            var accepted = new HashSet<int>();
            var expected = new List<string> { "busy" };
            var timed = new List<(string Label, long DueAt)>();
            void Flush()
            {
                expected.AddRange(timed.OrderBy(tick => tick.DueAt).Select(tick => tick.Label));
                timed.Clear();
            }

            for (var i = 0; i < 24; i++)
            {
                var id = random.Next(16);
                var time = random.Next(8);
                long? dueAt = time == 0 ? null : time;
                var label = $"{id}:{i}";
                if (id == 0)
                {
                    pump.Raise("Click", Logs(ran, label));
                    Flush();
                    expected.Add(label);
                    continue;
                }
                pump.Raise($"Timer{id}_Timer", Logs(ran, label), EventCoalescing.Timer, null, dueAt);
                if (!accepted.Add(id))
                    continue;
                if (dueAt is { } due)
                    timed.Add((label, due));
                else
                {
                    Flush();
                    expected.Add(label);
                }
            }
            Flush();
            var finished = WhenIdle(pump);
            gate.SetResult();
            await finished;

            ran.Should().Equal(expected, $"the queue should match the model in trial {trial}");
        }
    });

    [Fact]
    public void A_closed_pump_forgets_what_waits_and_takes_nothing_more() => OnPump(async () =>
    {
        // The end of a run: what it left waiting must not run beside the next one.
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var finished = pump.Run("Busy_Click", async () =>
        {
            await pump.WhileSuspended(new ValueTask(gate.Task));
            ran.Add("busy");
            return 0;
        });
        pump.Raise("Command1_Click", Logs(ran, "waited"));
        pump.Close();
        pump.Raise("Command2_Click", Logs(ran, "after the end"));
        gate.SetResult();
        await finished;

        ran.Should().Equal("busy");
    });

    // A reply that named a handler running says when the action let it end; a Timer's walks are left out, since one ticks on
    // its own and would be named on most replies (#2720).
    [Fact]
    public void FinishedSince_names_the_walks_that_ended_and_leaves_out_a_Timer_s() => OnPump(async () =>
    {
        var pump = new EventPump();
        var ran = new List<string>();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timerGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        RaiseBusy(pump, ran, gate);
        pump.Raise("Timer1_Timer", async () => await pump.WhileSuspended(new ValueTask(timerGate.Task)), EventCoalescing.Timer);
        var before = pump.Live.ToList();

        pump.FinishedSince(before).Should().BeEmpty("nothing has ended yet");
        var finished = WhenIdle(pump);
        gate.SetResult();
        timerGate.SetResult();
        await finished;

        pump.FinishedSince(before).Should().Equal("Busy_Click");
    });
}
