using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.Dialogs;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Utils;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>One drag receiver for a running form's client, including a client inside an MDI child frame (#9385).</summary>
internal sealed class ExternalOleDrop
{
    private readonly VBWindowContext context;
    private readonly Control host;
    private Control? hovered;
    private bool accepted;
    private int dragVersion;

    internal ExternalOleDrop(Control host, VBWindowContext context)
    {
        this.host = host;
        this.context = context;
        DragDrop.SetAllowDrop(host, true);
        host.AddHandler(DragDrop.DragEnterEvent, Over, handledEventsToo: true);
        host.AddHandler(DragDrop.DragOverEvent, Over, handledEventsToo: true);
        host.AddHandler(DragDrop.DragLeaveEvent, Leave, handledEventsToo: true);
        host.AddHandler(DragDrop.DropEvent, Drop, handledEventsToo: true);
    }

    internal Canvas? Client { get; set; }

    private bool CanReceive => Client is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true }
        && !MessageBoxFormHold.IsInputHeld(host) && context.CanReceiveExternalDrop;

    // Cocoa selects one operation during DragOver; its Drop callback returns only success. Wayland posts Finish
    // and also ignores the Drop effect. Keep Move out of their feedback before any VB handler has finished.
    private string? Backend => TopLevel.GetTopLevel(host)?.PlatformImpl?.GetType().Assembly.GetName().Name;
    private bool CanReturnDropEffect => Backend is not ("Avalonia.Native" or "Avalonia.Wayland");

    private DragDropEffects Feedback(DragDropEffects effect, DragDropEffects offer) =>
        CanReturnDropEffect ? effect : effect == DragDropEffects.None ? effect : offer & DragDropEffects.Copy;

    private void Over(object? sender, DragEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        dragVersion++;
        var offer = e.DragEffects;
        e.DragEffects = DragDropEffects.None;
        if (!CanReceive)
        {
            hovered = null;
            return;
        }

        var target = TargetAt(e);
        var state = hovered == target ? 2 : 0;
        if (state == 0) SendLeave(e);
        if (target is null || !CanReceive) return;

        hovered = target;
        var mode = Mode(target);
        if (mode == 1)
            e.DragEffects = SendManual(e, target, offer, state);
        else if (mode == 2 && OffersAutomaticText(target, e.DataTransfer))
            e.DragEffects = AutomaticEffect(offer);
        e.DragEffects = Feedback(e.DragEffects, offer);
        accepted = e.DragEffects != DragDropEffects.None;
    }

    private void Leave(object? sender, DragEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        // Avalonia generates a leave/enter pair across its visual elements. The second callback handles movement
        // within this VB form. A native cancellation or a move out of the client ends our hover here.
        if (!CanReceive)
            hovered = null;
        else if (e.DragEffects == DragDropEffects.None || TargetAt(e) != hovered)
            SendLeave(e);
        else if (hovered is { } previous && Mode(previous) == 1 && Backend == "Avalonia.Native")
        {
            // Cocoa also supplies a source mask when the drag ends. A visual-to-visual transition has its
            // matching enter before this post runs, while an actual cancellation can leave the pointer here.
            var version = ++dragVersion;
            var shift = AttachedEvents.MouseShift(e.KeyModifiers);
            var data = new OleDragData(e.DataTransfer);
            data.ReadAll();
            Dispatcher.UIThread.Post(() =>
            {
                if (dragVersion == version && hovered == previous && CanReceive)
                {
                    hovered = null;
                    SendManual(previous, DragDropEffects.None, 1, shift, 0, 0, () => data);
                }
                else
                    data.Expire();
            }, DispatcherPriority.Input);
        }
    }

    private void SendLeave(DragEventArgs e)
    {
        var previous = hovered;
        hovered = null;
        if (previous is not null && Mode(previous) == 1)
            SendManual(e, previous, DragDropEffects.None, state: 1);
    }

    private void Drop(object? sender, DragEventArgs e)
    {
        if (e.Handled) return;
        e.Handled = true;
        dragVersion++;
        var offer = e.DragEffects;
        e.DragEffects = DragDropEffects.None;
        if (!CanReceive)
        {
            hovered = null;
            return;
        }
        if (!accepted || hovered is null || hovered != TargetAt(e))
        {
            SendLeave(e);
            return;
        }

        var target = hovered;
        hovered = null;
        var mode = Mode(target);
        if (mode == 1)
            e.DragEffects = SendManual(e, target, offer, state: null);
        else if (mode == 2 && OffersAutomaticText(target, e.DataTransfer))
            e.DragEffects = SendAutomatic(e, target, offer);
        e.DragEffects = Feedback(e.DragEffects, offer);
    }

    private Control? TargetAt(DragEventArgs e)
    {
        if (TopLevel.GetTopLevel(host) is not { } window) return null;
        Control? target = null;
        for (var visual = AttachedEvents.UnderNow(window, e.GetPosition(window)); visual is not null; visual = visual.GetVisualParent())
        {
            if (visual == Client) return target ?? Client;
            if (visual is VBUserControl userControl) target = userControl;
            else if (target is null && visual is Control control and not VBShape && VBProps.GetName(control) is not null)
                target = control;
        }
        return null;
    }

    private int Mode(Control target) => target == Client
        ? context.ExternalDropMode
        : target is VBUserControl ? 0 : ExternalDropMode.Get(target);

    private DragDropEffects SendManual(DragEventArgs e, Control target, DragDropEffects offer, int? state)
    {
        var (x, y) = (0f, 0f);
        if (state != 1)
        {
            var (origin, mode, inset) = target == Client
                ? (target, VBProps.GetScaleMode(target), 0d) : AttachedEvents.MouseOrigin(target);
            (x, y) = AttachedEvents.MouseCoordinates(e.GetPosition(origin), origin, mode, inset);
        }
        return SendManual(target, offer, state, AttachedEvents.MouseShift(e.KeyModifiers), x, y,
            () => new OleDragData(e.DataTransfer));
    }

    private DragDropEffects SendManual(Control target, DragDropEffects offer, int? state, int shift, float x, float y,
        Func<OleDragData> capture)
    {
        var eventName = state is null ? "OLEDragDrop" : "OLEDragOver";
        var form = target == Client;
        var name = form ? context.FormEventName(eventName) : ControlEvents.NameOf(target, eventName) ?? eventName;
        IReadOnlyList<ControlEvents.Handler> handlers = form
            ? [new(context, name, true)] : ControlEvents.Handlers(target, context, eventName);
        if (!handlers.Any(handler => handler.Root.Handles(handler.Name)))
            return state.HasValue ? offer : DragDropEffects.None;

        var index = form ? null : VBProps.GetIndex(target);
        List<Vb6Value> values =
        [
            default, new((long)offer), new(state is null ? 0 : 1),
            new(shift), new(x), new(y)
        ];
        if (state.HasValue) values.Add(new Vb6Value(state.Value));

        var effect = state is null ? new ControlEvents.EventArgument(values, 1) : null;
        var waitForEffect = state is null && CanReturnDropEffect;
        var started = waitForEffect ? Stopwatch.GetTimestamp() : 0;
        var finished = false;
        OleDragData? lent = null;
        var dispatch = context.DispatchExternalDrop(name, async () =>
        {
            var data = lent = capture();
            if (state is null) data.ReadAll();
            try
            {
                values[0] = new Vb6Value(data);
                await ControlEvents.Invoke(handlers, index, values, writableFrom: 1, changed: null, tracked: effect);
                finished = true;
            }
            finally { data.Expire(); }
        });
        dispatch.ListenErrors();
        // The dispatcher may deliver input while this walk is suspended. The program's event pump still owns the walk
        // and keeps other events in order, and CanReceive refuses another native drag while the program is busy (#9435).
        var inTime = !waitForEffect || WaitForDrop(dispatch, started);
        if (!finished && !dispatch.IsCompleted) lent?.ReadAll();

        var requested = (long)values[1].Value!;
        if (requested == 0) return DragDropEffects.None;
        if (!inTime) return DragDropEffects.Copy;
        if (!finished) return dispatch.IsCompleted ? DragDropEffects.None : DragDropEffects.Copy;
        var allowed = (DragDropEffects)requested & offer;
        // Effect comes in as everything the source offers, and most programs leave it so. A source that takes that for a move deletes the files. So that is
        // answered only where the program asks for a move and nothing else. VB6 hands on what it's left with.
        // The same applies to text. A move-only offer starts at 2, so require an actual write to Effect (#9435).
        if (effect is not null && (requested != (long)DragDropEffects.Move || !effect.WasWritten))
            allowed &= ~DragDropEffects.Move;
        return allowed == DragDropEffects.None ? DragDropEffects.Copy : allowed;
    }

    private static bool WaitForDrop(Task dispatch, long started)
    {
        var remaining = TimeSpan.FromSeconds(2) - Stopwatch.GetElapsedTime(started);
        if (remaining <= TimeSpan.Zero) return false;
        if (dispatch.IsCompleted) return true;

        var dispatcher = Dispatcher.UIThread;
        var frame = new DispatcherFrame();
        using var stopDelay = new CancellationTokenSource();
        var ended = Task.WhenAny(dispatch, Task.Delay(remaining, stopDelay.Token));
        _ = ended.ContinueWith(_ => dispatcher.Post(() => frame.Continue = false, DispatcherPriority.Send),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        try { dispatcher.PushFrame(frame); }
        finally { stopDelay.Cancel(); }
        return ended.IsCompletedSuccessfully && ended.Result == dispatch;
    }

    private DragDropEffects SendAutomatic(DragEventArgs e, Control target, DragDropEffects offer)
    {
        var point = e.GetPosition(target);
        var inserted = DragDropEffects.None;
        var finished = false;
        context.DispatchExternalDrop("OLEDrop", async () =>
        {
            if (e.DataTransfer.TryGetText() is not { Length: > 0 } original) return;
            var text = VbClipboard.AnsiText(original);
            if (text.Length == 0) return;
            inserted = target switch
            {
                VBTextBox box => box.InsertExternalDrop(point, text),
                VBRichTextBox box => box.InsertExternalDrop(point, text),
                _ => DragDropEffects.None,
            };
            if (inserted == DragDropEffects.Move && text != original)
                inserted = DragDropEffects.Copy;
            await context.Events.WaitForRaised();
            finished = true;
        }).ListenErrors();
        if (inserted == DragDropEffects.None) return inserted;
        return finished && inserted == DragDropEffects.Move ? AutomaticEffect(offer) : offer & DragDropEffects.Copy;
    }

    // A file source can also advertise text. Automatic insertion must not accept a move of the file.
    private static bool OffersAutomaticText(Control control, IDataTransfer data) =>
        control is (VBTextBox { IsReadOnly: false } or VBRichTextBox { InputLocked: false })
        && data.Formats.Contains(DataFormat.Text) && !data.Formats.Contains(DataFormat.File);

    private static DragDropEffects AutomaticEffect(DragDropEffects offer) =>
        (offer & DragDropEffects.Move) != 0 ? DragDropEffects.Move : offer & DragDropEffects.Copy;
}
