using System.Diagnostics;
using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

// #9298: the in-box library controls share the keyboard, with their own rules for which keys the form previews.
internal sealed class LibraryControlKeyEvents
{
    private sealed class KeyStroke(bool receivesText)
    {
        public bool ReceivesText { get; set; } = receivesText;
    }

    private sealed class InputQueue
    {
        public readonly Queue<Func<Task>> Pending = new();
        public bool Running;
    }

    private static readonly ConditionalWeakTable<IModuleExecutionRoot, InputQueue> Queues = new();

    private readonly Control control;
    private readonly Func<Key, KeyModifiers, ValueTask> move;
    private readonly Action<Key>? beforeDown;
    private readonly Action<Key>? afterUp;
    private readonly Action<int, KeyModifiers, long>? typed;
    private readonly Func<bool>? editing;
    private VBDTPicker? Picker => control as VBDTPicker;
    private KeyStroke? stroke;
    private Key? mnemonic;

    internal LibraryControlKeyEvents(Control control, Action<Key, KeyModifiers> move, Action<Key>? beforeDown = null,
        Action<Key>? afterUp = null, Action<int, KeyModifiers, long>? typed = null, Func<bool>? editing = null)
        : this(control, (key, modifiers) =>
        {
            move(key, modifiers);
            return ValueTask.CompletedTask;
        }, beforeDown, afterUp, typed, editing) { }

    internal LibraryControlKeyEvents(Control control, Func<Key, KeyModifiers, ValueTask> move, Action<Key>? beforeDown = null,
        Action<Key>? afterUp = null, Action<int, KeyModifiers, long>? typed = null, Func<bool>? editing = null)
    {
        this.control = control;
        this.move = move;
        this.beforeDown = beforeDown;
        this.afterUp = afterUp;
        this.typed = typed;
        this.editing = editing;
        control.AddHandler(InputElement.KeyDownEvent, Down, RoutingStrategies.Tunnel);
        control.AddHandler(InputElement.KeyUpEvent, Up, RoutingStrategies.Tunnel);
        control.AddHandler(InputElement.TextInputEvent, Text, RoutingStrategies.Tunnel);
    }

    internal void Mnemonic(Key key) => mnemonic = key;

    private bool Owns(RoutedEventArgs e) => !e.Handled && ReferenceEquals(control, e.Source) && editing?.Invoke() != true;

    internal static bool Navigation(Key key) =>
        key is Key.Left or Key.Up or Key.Right or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown;

    private bool Preview(Key key) => control switch
    {
        VBSSTab => key is not (Key.Left or Key.Right),
        VBTreeView when key is Key.Add or Key.Subtract => false,
        _ => !Navigation(key),
    };

    // Key codes are the measured VBRUN KeyCodeConstants, not Avalonia's enum ordinals.
    // docs/vb6-fidelity-oracle/key-events-keydown-keypress-and-keyup.md, the navigation key table.
    private int KeyCode(KeyEventArgs e)
    {
        if (e.Key == Key.Tab)
            return control is VBSSTab && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift ? 9 : 0;
        return TextBoxKeyEvents.TextBoxKeyCode(e.Key, CodeModifiers(e.KeyModifiers));
    }

    // ListView already accepts the host command modifier for its Ctrl+arrow gesture.
    private KeyModifiers CodeModifiers(KeyModifiers modifiers) =>
        control is VBListView && modifiers.HasFlag(KeyModifiers.Meta)
            ? (modifiers & ~KeyModifiers.Meta) | KeyModifiers.Control : modifiers;

    private static int Shift(KeyModifiers modifiers) =>
        (modifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0)
        | (modifiers.HasFlag(KeyModifiers.Control) ? 2 : 0)
        | (modifiers.HasFlag(KeyModifiers.Alt) ? 4 : 0);

    private static int? SynthesizedAscii(Key key, KeyModifiers modifiers) => (key, modifiers) switch
    {
        (Key.Back, KeyModifiers.None or KeyModifiers.Shift) => 8,
        (Key.Enter, KeyModifiers.None or KeyModifiers.Shift) => 13,
        (Key.Enter, KeyModifiers.Control) => 10,
        (Key.Escape, KeyModifiers.None or KeyModifiers.Shift) => 27,
        (Key.Space, KeyModifiers.None or KeyModifiers.Shift or KeyModifiers.Control) => 32,
        (Key.Add, KeyModifiers.None or KeyModifiers.Shift) => 43,
        (Key.Subtract, KeyModifiers.None or KeyModifiers.Shift) => 45,
        (Key.Multiply, KeyModifiers.None or KeyModifiers.Shift) => 42,
        (>= Key.A and <= Key.Z, KeyModifiers.Control) => 1 + key - Key.A,
        _ => null,
    };

    private static Key ReplacementKey(int code) => code switch
    {
        9 => Key.Tab, 32 => Key.Space,
        33 => Key.PageUp, 34 => Key.PageDown, 35 => Key.End, 36 => Key.Home,
        37 => Key.Left, 38 => Key.Up, 39 => Key.Right, 40 => Key.Down,
        106 => Key.Multiply, 107 => Key.Add, 109 => Key.Subtract,
        _ => Key.None,
    };

    private void Down(object? sender, KeyEventArgs e)
    {
        if (!Owns(e))
            return;
        var (key, modifiers) = (e.Key, e.KeyModifiers);
        if (Picker is { CalendarOpen: true } calendar)
        {
            e.Handled = true;
            stroke = new KeyStroke(false);
            Dispatch(_ => calendar.CalendarKey(key, modifiers).AsTask());
            return;
        }
        if (mnemonic == key)
            mnemonic = null;
        var code = KeyCode(e);
        var ascii = Picker is not null && modifiers == KeyModifiers.None ? key switch
        {
            Key.Divide => '/',
            Key.Decimal => '.',
            _ => SynthesizedAscii(key, modifiers),
        } : SynthesizedAscii(key, modifiers);
        var one = stroke = new KeyStroke(!modifiers.HasFlag(KeyModifiers.Alt) && ascii is null && key != Key.Tab);
        if (code == 0)
        {
            if (Navigation(key))
                Dispatch(pump => Move(key, modifiers, pump));
            return;
        }
        if (Navigation(key) || ascii is not null || key == Key.Tab)
            e.Handled = true;

        var timestamp = Stopwatch.GetTimestamp();
        var generation = Picker?.InputGeneration;
        Dispatch(async pump =>
        {
            beforeDown?.Invoke(key);
            await WaitForRaised(pump);

            var mask = Shift(CodeModifiers(modifiers));
            int? previewed = code;
            if (Preview(key))
            {
                previewed = null;
                TextBoxKeyEvents.DeliverToForm(control, ComponentBaseClass.KeyDownEvent, code, mask, result => previewed = result);
                await WaitForRaised(pump);
            }
            if (previewed != code)
                one.ReceivesText = false;
            if (previewed is null or 0)
                return;

            int? result = null;
            TextBoxKeyEvents.DeliverToControl(control, ComponentBaseClass.KeyDownEvent, previewed.Value, mask, value => result = value);
            await WaitForRaised(pump);
            if (result is null || Picker is { } picker
                && (result == 0 || !picker.AcceptsPickerInput || picker.InputGeneration != generation))
            {
                one.ReceivesText = false;
                return;
            }

            // SSTab's own KeyDown edits do not change its navigation. For the other controls, the
            // physical key still provides KeyPress unless the form swallowed or replaced KeyDown.
            var effectiveCode = control is VBSSTab ? previewed.Value : result.Value;
            var effective = effectiveCode == code ? key : ReplacementKey(effectiveCode);
            await Move(effective, modifiers, pump);
            if (previewed == code && ascii is { } character)
                await Press(character, modifiers, timestamp, pump, key);
        });
    }

    private async Task Move(Key key, KeyModifiers modifiers, EventPump? pump)
    {
        if (key == Key.None)
            return;
        await move(key, modifiers);
        await WaitForRaised(pump);
    }

    private void Up(object? sender, KeyEventArgs e)
    {
        if (!Owns(e))
            return;
        stroke = null;
        var key = e.Key;
        if (Picker is { CalendarOpen: true } && key is not (Key.Enter or Key.Escape))
        {
            e.Handled = true;
            return;
        }
        if (mnemonic == key)
        {
            mnemonic = null;
            return;
        }
        var code = KeyCode(e);
        // The label-editing probe logged only KeyDown for TreeView F2 (#2360).
        if (code == 0 || key == Key.Tab || control is VBTreeView && key == Key.F2)
            return;
        var mask = Shift(CodeModifiers(e.KeyModifiers));
        var generation = Picker?.InputGeneration;
        Dispatch(async pump =>
        {
            if (Picker is { } picker && (!picker.AcceptsPickerInput || picker.CalendarOpen || picker.InputGeneration != generation))
                return;
            var finished = false;
            if (Preview(key))
                TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyUpEvent, code, mask, _ => finished = true);
            else
                TextBoxKeyEvents.DeliverToControl(control, ComponentBaseClass.KeyUpEvent, code, mask, _ => finished = true);
            await WaitForRaised(pump);
            if (finished)
            {
                afterUp?.Invoke(key);
                await WaitForRaised(pump);
            }
        });
    }

    private void Text(object? sender, TextInputEventArgs e)
    {
        if (!Owns(e) || string.IsNullOrEmpty(e.Text))
            return;
        e.Handled = true;
        var one = stroke;
        var text = e.Text;
        var timestamp = Stopwatch.GetTimestamp();
        Dispatch(async pump =>
        {
            if (one?.ReceivesText == false)
                return;
            var ansi = VB6BuiltIns.AnsiText();
            foreach (var character in text)
                if (!char.IsControl(character) && (character <= 127 || ansi.IsSingleByte))
                    await Press(VB6BuiltIns.AscInCodePage(character, ansi), KeyModifiers.None, timestamp, pump);
        });
    }

    private async Task Press(int ascii, KeyModifiers modifiers, long timestamp, EventPump? pump, Key key = Key.None)
    {
        if (Picker is { } picker && (!picker.AcceptsPickerInput || picker.CalendarOpen))
            return;
        var generation = Picker?.InputGeneration;
        var result = 0;
        TextBoxKeyEvents.Deliver(control, ComponentBaseClass.KeyPressEvent, ascii, null, value => result = value);
        await WaitForRaised(pump);
        if (result != 0)
        {
            if (Picker is { } date)
            {
                if (date.InputGeneration == generation)
                    await date.TypeFromKey(result, timestamp, key);
            }
            else
                typed?.Invoke(result, modifiers, timestamp);
        }
        await WaitForRaised(pump);
    }

    private static ValueTask WaitForRaised(EventPump? pump) => pump?.WaitForRaised() ?? ValueTask.CompletedTask;

    internal void Dispatch(Func<EventPump?, Task> work)
    {
        var root = control.FindLogicalAncestorOfType<IModuleExecutionRoot>();
        if (root?.Events is not { } pump)
        {
            work(null).GetAwaiter().GetResult();
            return;
        }

        if (pump.IsClosed)
            return;
        var form = control.FindLogicalAncestorOfType<IFormView>();
        var queue = Queues.GetOrCreateValue(form as IModuleExecutionRoot ?? root);
        var instance = form?.Context.FormInstance;
        var unloads = instance?.FormUnloads;
        queue.Pending.Enqueue(() => form is null ? work(pump) : form.Context.DispatchInput(() =>
            instance is { FormUnloaded: false } && instance.FormUnloads == unloads ? work(pump) : Task.CompletedTask));
        if (queue.Running)
            return;

        // DoEvents may admit more routed input during KeyDown. Its work stays behind this key's effects.
        queue.Running = true;
        using var posting = pump.Posting();
        pump.Raise("Library control input", async () =>
        {
            posting.Dispose();
            try
            {
                while (!pump.IsClosed && queue.Pending.TryDequeue(out var next))
                    await next();
            }
            finally
            {
                queue.Running = false;
                queue.Pending.Clear();
            }
        });
    }
}
