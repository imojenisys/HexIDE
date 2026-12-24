using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

internal static class TextBoxKeyEvents
{
    internal static void Attach()
    {
        InputElement.KeyDownEvent.AddClassHandler<VBTextBox>(
            (box, e) => Raise(box, e, ComponentBaseClass.KeyDownEvent), RoutingStrategies.Tunnel);
        InputElement.KeyUpEvent.AddClassHandler<VBTextBox>(
            (box, e) => Raise(box, e, ComponentBaseClass.KeyUpEvent), RoutingStrategies.Tunnel);
    }

    private static void Raise(VBTextBox box, KeyEventArgs e, EventClass ev)
    {
        if (e.Handled || !AttachedEvents.OwnsThePointerEvent(box, e.Source))
            return;
        var nested = InUserControl(box);
        var code = nested ? UserControlKeyCode(e) : KeyCode(e);
        if (code == 0)
            return;
        var shift = (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0)
                    | (e.KeyModifiers.HasFlag(KeyModifiers.Control) ? 2 : 0)
                    | (e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? 4 : 0);
        if (!nested)
            Deliver(box, ev, code, shift, _ => { });
        else if (ev == ComponentBaseClass.KeyUpEvent)
            UserControlKeyUp(box, e.Key, code, shift, _ => { });
        else
        {
            var routing = true;
            e.Handled = true;
            UserControlKeyDown(box, e, code, shift,
                (outer, nearest, _) => box.ApplyUserControlKeyDown(e, code, outer, nearest, routing));
            routing = false;
        }
    }

    internal static bool InUserControl(Control control) =>
        control is VBUserControl uc ? uc.Context is not null : UserControlFocus.Path(control) is [VBUserControl, _, ..];

    internal static bool IsArrow(int code) => code is >= 37 and <= 40;

    internal static int UserControlKeyCode(KeyEventArgs e)
    {
        if (e.Key == Key.Tab && e.KeyModifiers == KeyModifiers.Control)
            return 9;
        if ((e.KeyModifiers & ~(KeyModifiers.Shift | KeyModifiers.Control)) != 0)
            return KeyCode(e);
        return e.Key switch
        {
            Key.Left => 37, Key.Up => 38, Key.Right => 39, Key.Down => 40,
            Key.Home => 36, Key.End => 35,
            _ => KeyCode(e)
        };
    }

    internal static bool TextBoxKeepsKey(int code, int shift) =>
        ((shift & ~3) == 0 && (IsArrow(code) || code is 35 or 36)) || code == 46 && shift == 0;

    internal static int KeyCode(KeyEventArgs e)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift or KeyModifiers.Control or KeyModifiers.Alt)
            && e.Key is not (Key.K or Key.A or Key.X or Key.Back or Key.Delete or Key.Left or Key.F2
                or Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt))
            return 0;
        // #2325's console keyboard sweep (issuecomment-6454480155), native and p-code alike.
        // The form arbitrates Enter/Esc first (#4371); Tab still needs navigation arbitration.
        return e.Key switch
        {
            >= Key.A and <= Key.Z => 65 + e.Key - Key.A,
            >= Key.D0 and <= Key.D9 => 48 + e.Key - Key.D0,
            >= Key.NumPad0 and <= Key.NumPad9 when e.KeyModifiers == KeyModifiers.None => 96 + e.Key - Key.NumPad0,
            >= Key.F1 and <= Key.F12 when e.Key != Key.F10
                && !(e.Key == Key.F4 && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) => 112 + e.Key - Key.F1,
            Key.Space when !e.KeyModifiers.HasFlag(KeyModifiers.Alt) => 32,
            Key.Enter when e.KeyModifiers == KeyModifiers.None => 13,
            Key.Escape when e.KeyModifiers == KeyModifiers.None => 27,
            Key.Back => 8, Key.Insert => 45, Key.Delete => 46,
            Key.Home => 36, Key.End => 35, Key.PageUp => 33, Key.PageDown => 34,
            Key.Left => 37, Key.Up => 38, Key.Right => 39, Key.Down => 40, Key.Clear => 12,
            Key.Decimal when e.KeyModifiers == KeyModifiers.None => 110,
            Key.Add when (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None => 107,
            Key.Subtract when (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None => 109,
            Key.Multiply when (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None => 106,
            Key.Divide when (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None => 111,
            Key.NumLock when e.KeyModifiers == KeyModifiers.None => 144,
            Key.LeftShift or Key.RightShift => 16,
            Key.LeftCtrl or Key.RightCtrl => 17,
            Key.LeftAlt or Key.RightAlt => 18,
            _ => 0,
        };
    }

    // The module that declares the control, whose handlers and KeyPreview hear its keys. One placed in a UserControl belongs to the
    // form, or the UserControl, that UserControl is on (#7939). Where none declares it, the nearest.
    private static (IModuleExecutionRoot? Root, bool Declares) ModuleOf(Control box)
    {
        var name = VBProps.GetName(box) ?? "";
        IModuleExecutionRoot? nearest = null;
        foreach (var root in box.GetLogicalAncestors().OfType<IModuleExecutionRoot>())
        {
            nearest ??= root;
            var context = root is VBUserControl control ? control.Context : (root as IFormView)?.Context;
            if (context is not null && context.ExecutionContext.TryInspectVariable(context.InstanceEnv, name, out var declared)
                && (ReferenceEquals(declared.Value, box) || declared.Value is ControlArrayGroup group && group.Elements.Values.Contains(box)))
                return (root, true);
        }
        return (nearest, false);
    }

    /// <param name="changed">Called when a handler gives the code back as another, even if a later one changes it back.</param>
    internal static void Deliver(Control box, EventClass ev, int code, int? shift, Action<int> completed, Action? changed = null,
        Action<int, int>? previewed = null)
    {
        var (root, declares) = ModuleOf(box);
        void Control(int value)
        {
            if (value == 0)
            {
                completed(0);
                return;
            }
            if (box is VBUserControl focused)
            {
                RaisePreview(focused, value, _ => completed(value));
                return;
            }
            var handlers = ControlEvents.Handlers(box, root, ev.Name);
            void Next(int i, int current)
            {
                if (i == handlers.Count)
                {
                    completed(current);
                    return;
                }
                var handler = handlers[i];
                if (!handler.Root.Handles(handler.Name))
                {
                    Next(i + 1, current);
                    return;
                }
                var args = new List<Vb6Value>();
                if (handler.Own && VBProps.GetIndex(box) is { } index)
                    args.Add(new Vb6Value(index));
                var writable = args.Count;
                args.Add(new Vb6Value(current));
                if (shift is { } mask)
                    args.Add(new Vb6Value(mask));
                // Which module a control made at run time belongs to isn't certain in a UserControl: its handler runs, unheeded.
                if (!declares && handler.Root is VBUserControl)
                {
                    handler.Root.ExecuteSub(handler.Name, args);
                    Next(i + 1, current);
                    return;
                }
                handler.Root.ExecuteKeyboardEvent(handler.Name, args, writable, result =>
                {
                    if (result != current)
                        changed?.Invoke();
                    Next(i + 1, result);
                });
            }
            Next(0, value);
        }
        var path = UserControlFocus.Path(box);
        if (box is VBUserControl || path is [VBUserControl, _, ..])
        {
            // #8195: the declaring UserControl previews last. Outer previews see the original key unless another
            // outer handler rewrote it. The focused UserControl itself is the target, so its result is unheeded.
            var nearest = box is VBUserControl ? null : root as VBUserControl;
            var outer = new List<IModuleExecutionRoot>();
            if (shift is null || !(box is VBTextBox ? TextBoxKeepsKey(code, shift.Value) : IsArrow(code) && (shift.Value & ~3) == 0))
            {
                for (var i = path.Count - 2; i >= 0; i--)
                    if (path[i] is VBUserControl uc && uc != nearest && AttachedProperties.GetKeyPreview(uc))
                        outer.Add(uc);
                if (box.GetLogicalAncestors().OfType<IFormView>().FirstOrDefault() is IModuleExecutionRoot form
                    && form is AvaloniaObject view && AttachedProperties.GetKeyPreview(view))
                    outer.Add(form);
            }
            void Next(int index, int current)
            {
                if (current == 0)
                    ToControl(0, 0);
                else if (index < outer.Count)
                    RaisePreview(outer[index], current, result => Next(index + 1, result));
                else if (nearest is not null && AttachedProperties.GetKeyPreview(nearest))
                    RaisePreview(nearest, current, result => ToControl(current, result));
                else
                    ToControl(current, current);
            }
            void ToControl(int outerCode, int controlCode)
            {
                previewed?.Invoke(outerCode, controlCode);
                Control(controlCode);
            }
            Next(0, code);
        }
        else if (root is AvaloniaObject previewing && AttachedProperties.GetKeyPreview(previewing))
        {
            IReadOnlyList<Vb6Value> args = shift is { } mask
                ? [new Vb6Value(code), new Vb6Value(mask)] : [new Vb6Value(code)];
            root.ExecuteKeyboardEvent($"Form_{ev.Name}", args, 0,
                result =>
                {
                    var next = ev == ComponentBaseClass.KeyPressEvent || ev == ComponentBaseClass.KeyDownEvent && result == 0 ? result : code;
                    if (next != code)
                        changed?.Invoke();
                    Control(next);
                });
        }
        else
            Control(code);

        void RaisePreview(IModuleExecutionRoot listener, int value, Action<int> next)
        {
            var name = listener is VBUserControl ? $"UserControl_{ev.Name}" : $"Form_{ev.Name}";
            if (!listener.Handles(name))
            {
                next(value);
                return;
            }
            IReadOnlyList<Vb6Value> args = shift is { } mask
                ? [new Vb6Value(value), new Vb6Value(mask)] : [new Vb6Value(value)];
            listener.ExecuteKeyboardEvent(name, args, 0, result =>
            {
                if (result != value)
                    changed?.Invoke();
                next(result);
            });
        }
    }

    // KeyDown and TextInput are separate routed events. Carry only the outer preview's change into the next character.
    private sealed class KeyStroke(KeyEventArgs e, int original, int shift)
    {
        internal readonly Key Key = e.Key;
        internal readonly string? Symbol = e.KeySymbol;
        internal readonly int Original = original;
        internal readonly int Shift = shift;
        internal int Outer = original;
        internal bool Delivered;
    }

    private static readonly ConditionalWeakTable<Control, KeyStroke> KeyStrokes = new();

    internal static void UserControlKeyDown(Control control, KeyEventArgs e, int code, int shift, Action<int, int, int> completed)
    {
        var stroke = new KeyStroke(e, code, shift);
        KeyStrokes.AddOrUpdate(control, stroke);
        var nearest = code;
        Deliver(control, ComponentBaseClass.KeyDownEvent, code, shift, result =>
        {
            stroke.Delivered = true;
            completed(stroke.Outer, nearest, result);
        }, previewed: (outer, target) => (stroke.Outer, nearest) = (outer, target));
    }

    internal static void UserControlKeyUp(Control control, Key key, int code, int shift, Action<int> completed)
    {
        if (KeyStrokes.TryGetValue(control, out var stroke) && stroke.Key == key)
            KeyStrokes.Remove(control);
        Deliver(control, ComponentBaseClass.KeyUpEvent, code, shift, completed);
    }

    internal static void UserControlText(Control control, TextInputEventArgs e, Action<string>? type)
    {
        KeyStrokes.TryGetValue(control, out var stroke);
        KeyStrokes.Remove(control);
        if (stroke?.Original == 9 && e.Text == "\t")
        {
            e.Handled = true;
            return;
        }
        if (e.Text is not [var character] || char.IsSurrogate(character)
            || stroke?.Symbol is { Length: > 0 } symbol && symbol != e.Text)
            stroke = null;
        DeliverText(control, e, (code, changed, completed) =>
        {
            void Press()
            {
                if (stroke?.Outer == 0)
                {
                    changed();
                    completed(0);
                    return;
                }
                if (stroke is { } key && key.Outer != key.Original)
                {
                    var replacement = RemappedAscii(key.Outer, key.Shift, code);
                    if (replacement != code)
                        changed();
                    code = replacement;
                }
                Deliver(control, ComponentBaseClass.KeyPressEvent, code, null, completed, changed);
            }
            if (stroke is { Delivered: false } && (control as VBUserControl ?? ModuleOf(control).Root as VBUserControl)?.Events is { } events)
                events.Raise("KeyPress", () =>
                {
                    Press();
                    return Task.CompletedTask;
                });
            else
                Press();
        }, type);
    }

    // Letter and control-character mappings from the key-event oracle, used for a replacement virtual key (#8195).
    internal static int RemappedAscii(int code, int shift, int original) => code switch
    {
        >= 65 and <= 90 when shift == 2 => code - 64,
        >= 65 and <= 90 when shift is 0 or 1 => code + (shift == 0 ? 32 : 0),
        >= 48 and <= 57 when shift == 0 => code,
        8 or 13 or 27 or 32 => code,
        _ => original,
    };

    internal static bool HasNonAscii(string text) => text.Any(character => character > 127);

    // The first half of an emoji, until the second arrives: Windows sends each as input of its own. No handler runs between them.
    private static (Control Target, char High)? firstHalf;

    /// <summary>
    /// Raises KeyPress for each character of the input, with its code in the program's ANSI code page, and types what comes of it
    /// (#7939): nothing for 0, the character of a code a handler chose, and otherwise what was typed, whatever its code reads as.
    /// Each half of an emoji raises a KeyPress, as in VB6. The emoji, which VB6 can't type, goes in whole unless either is set to 0.
    /// </summary>
    /// <param name="deliver">Raises one KeyPress: the code, what to call when a handler changes it, and what to call with the result.</param>
    /// <param name="type">Types text into the control, or null for a form with no control to type into.</param>
    internal static void DeliverText(Control target, TextInputEventArgs e, Action<int, Action, Action<int>> deliver, Action<string>? type)
    {
        if (e.Text is not { Length: > 0 } text)
            return;
        var ansi = VB6BuiltIns.AnsiText();
        var held = firstHalf;
        firstHalf = null;
        if (type is not null)
        {
            // #1509: multibyte KeyAscii is unmeasured. Leave the entire input to the host as before.
            if (!ansi.IsSingleByte && HasNonAscii(text))
                return;
            e.Handled = true;
        }
        if (text is [var half] && char.IsSurrogate(half))
        {
            if (char.IsHighSurrogate(half))
            {
                firstHalf = (target, half);
                return;
            }
            if (held is not { } first || !ReferenceEquals(first.Target, target))
                return;
            text = new string([first.High, half]);
        }
        for (var i = 0; i < text.Length; i++)
        {
            var unit = text[i];
            if (type is null)
            {
                // A form with no focused control has no text effect and still leaves control characters to its key route.
                if (unit >= ' ' && (ansi.IsSingleByte || unit <= 127))
                    deliver(VB6BuiltIns.AscInCodePage(unit, ansi), () => { }, _ => { });
            }
            else if (char.IsSurrogatePair(text, i))
            {
                var pair = text.Substring(i++, 2);
                var (left, refused) = (2, false);
                foreach (var one in pair)
                    deliver(VB6BuiltIns.AscInCodePage(one, ansi), () => { }, result =>
                    {
                        refused |= result == 0;
                        if (--left == 0 && !refused)
                            type(pair);
                    });
            }
            else
            {
                var changed = false;
                deliver(VB6BuiltIns.AscInCodePage(unit, ansi), () => changed = true, result =>
                {
                    if ((changed ? ReplacementText(result, ansi) : unit.ToString()) is { } typed)
                        type(typed);
                });
            }
        }
    }

    internal static string? ReplacementText(int ascii, Encoding? ansi = null)
    {
        if (ascii == 0)
            return null;
        ansi ??= VB6BuiltIns.AnsiText();
        if (ascii is < 0 or > 127)
        {
            // #1509: multibyte KeyAscii replacements keep their existing refusal.
            if (!ansi.IsSingleByte)
                throw new NotImplementedException("Non-ASCII KeyAscii conversion is not implemented (#2325)");
            ascii &= 0xff;
            if (ascii < 32)
                return null;
        }
        return VB6BuiltIns.ChrInCodePage(ascii, ansi);
    }
}
