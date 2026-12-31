using System;
using System.Collections.Generic;
using System.Linq;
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
        LetterOfKey.Attach();
        InputElement.KeyDownEvent.AddClassHandler<VBTextBox>(
            (box, e) => Raise(box, e, ComponentBaseClass.KeyDownEvent), RoutingStrategies.Tunnel);
        InputElement.KeyUpEvent.AddClassHandler<VBTextBox>(
            (box, e) => Raise(box, e, ComponentBaseClass.KeyUpEvent), RoutingStrategies.Tunnel);
    }

    private static void Raise(VBTextBox box, KeyEventArgs e, EventClass ev)
    {
        if (e.Handled || HeldKey.IsGoing(e) || !AttachedEvents.OwnsThePointerEvent(box, e.Source))
            return;
        var code = TextBoxKeyCode(e);
        if (e.Key == Key.Tab)
        {
            // A Tab whose KeyDown was sent sends its KeyUp too, though Ctrl went up first.
            if (box.TabIsDown && ev == ComponentBaseClass.KeyUpEvent)
                code = 9;
            box.TabIsDown = code == 9 && ev == ComponentBaseClass.KeyDownEvent;
        }
        if (code == 0)
            return;
        var shift = (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? 1 : 0)
                    | (e.KeyModifiers.HasFlag(KeyModifiers.Control) ? 2 : 0)
                    | (e.KeyModifiers.HasFlag(KeyModifiers.Alt) ? 4 : 0);
        if (ev == ComponentBaseClass.KeyDownEvent)
        {
            LetterOfKey.IsPressed(box, e);
            DeliverKeyDown(box, e, code, shift);
        }
        else
            Deliver(box, ev, code, shift, _ => { });
    }

    /// <summary>Raises KeyDown, and has the control do its own work on the key after it, as the code the handler leaves says (#9058).</summary>
    internal static void DeliverKeyDown(Control box, KeyEventArgs e, int code, int shift, Action<int>? answered = null)
    {
        // Copy, cut, paste and undo come after what was typed before them, and KeyDown has no say in them.
        var clipboard = box is VBTextBox && e.Key is Key.C or Key.V or Key.X or Key.Y or Key.Z
            && e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        var holds = (clipboard || HeldKey.KeyOf(box, code) is not null) && IsHeardOrWaits(box, ComponentBaseClass.KeyDownEvent);
        if (holds)
            e.Handled = true;
        Deliver(box, ComponentBaseClass.KeyDownEvent, code, shift, result =>
        {
            answered?.Invoke(result);
            if (clipboard)
            {
                if (holds)
                    HeldKey.Go(box, e, e.Key);
            }
            else if (holds || result != code)
                HeldKey.Go(box, e, result);
        });
    }

    // Whether a handler runs for it, the control's own, a WithEvents variable's, or the form's with KeyPreview, or another one is running still.
    private static bool IsHeardOrWaits(Control box, EventClass ev)
    {
        var (root, _) = ModuleOf(box);
        return root?.Events is { MakesInputWait: true }
            || PreviewHandler(box, root, ev) is { } handler && root!.Handles(handler)
            || HasHandler(box, ev);
    }

    /// <summary>Whether a handler of the program's is running and has given the thread back in the middle.</summary>
    internal static bool IsWaiting(Control box) => ModuleOf(box).Root?.Events is { MakesInputWait: true };

    /// <summary>Whether a handler of the control's own runs for it, or a WithEvents variable's.</summary>
    internal static bool HasHandler(Control box, EventClass ev) =>
        ControlEvents.Handlers(box, ModuleOf(box).Root, ev.Name).Any(handler => handler.Root.Handles(handler.Name));

    internal static int TextBoxKeyCode(KeyEventArgs e) => TextBoxKeyCode(e.Key, e.KeyModifiers);

    internal static int TextBoxKeyCode(Key key, KeyModifiers modifiers) => (modifiers, key) switch
    {
        (not KeyModifiers.None, Key.Enter) when !modifiers.HasFlag(KeyModifiers.Meta) => 13,
        (KeyModifiers.Shift, Key.Escape) => 27,
        (KeyModifiers.Control, Key.Tab) => 9,
        _ => KeyCode(key, modifiers),
    };

    internal static int KeyCode(KeyEventArgs e) => KeyCode(e.Key, e.KeyModifiers);

    private static int KeyCode(Key key, KeyModifiers modifiers)
    {
        // VB6 hasn't heard of a Mac's Cmd, and in Windows the key belongs to the system.
        if (modifiers.HasFlag(KeyModifiers.Meta)
            && key is not (Key.LeftShift or Key.RightShift or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt))
            return 0;
        // #2325's console keyboard sweep (issuecomment-6454480155), native and p-code alike, and #9082's with two and three of Shift, Ctrl and Alt.
        // The form arbitrates Enter/Esc first (#4371); Tab still needs navigation arbitration.
        return key switch
        {
            >= Key.A and <= Key.Z => 65 + key - Key.A,
            >= Key.D0 and <= Key.D9 => 48 + key - Key.D0,
            >= Key.NumPad0 and <= Key.NumPad9 => 96 + key - Key.NumPad0,
            >= Key.F1 and <= Key.F12 when key != Key.F10
                && !(key == Key.F4 && modifiers.HasFlag(KeyModifiers.Alt)) => 112 + key - Key.F1,
            Key.Space when !modifiers.HasFlag(KeyModifiers.Alt) => 32,
            Key.Enter when modifiers == KeyModifiers.None => 13,
            Key.Escape when modifiers == KeyModifiers.None => 27,
            Key.Back => 8, Key.Insert => 45, Key.Delete => 46,
            Key.Home => 36, Key.End => 35, Key.PageUp => 33, Key.PageDown => 34,
            Key.Left => 37, Key.Up => 38, Key.Right => 39, Key.Down => 40, Key.Clear => 12,
            Key.Decimal => 110, Key.Add => 107, Key.Subtract => 109, Key.Multiply => 106, Key.Divide => 111,
            Key.NumLock when modifiers == KeyModifiers.None => 144,
            // Measured on a TextBox, a ListBox, a button and a form (#9080). Windows sends only the release of Print Screen.
            Key.F10 when modifiers == KeyModifiers.None => 121,
            >= Key.F13 and <= Key.F24 => 124 + key - Key.F13,
            Key.CapsLock => 20, Key.Scroll => 145, Key.Pause => 19, Key.Help => 47, Key.PrintScreen => 44,
            // Windows' codes for these keys, whatever they type (#2325 for a TextBox, #9060 for every other control and a form).
            Key.OemSemicolon => 186, Key.OemPlus => 187, Key.OemComma => 188, Key.OemMinus => 189,
            Key.OemPeriod => 190, Key.OemQuestion => 191, Key.OemTilde => 192,
            Key.OemOpenBrackets => 219, Key.OemPipe => 220, Key.OemCloseBrackets => 221,
            Key.OemQuotes => 222, Key.Oem8 => 223,
            Key.LeftShift or Key.RightShift => 16,
            Key.LeftCtrl or Key.RightCtrl => 17,
            Key.LeftAlt or Key.RightAlt => 18,
            _ => 0,
        };
    }

    /// <summary>Does <paramref name="work"/> once the handlers <paramref name="box"/> has raised are through.</summary>
    internal static void AfterItsEvents(Control box, Action work) => ControlTurns.Raise(box, () =>
    {
        work();
        return ValueTask.CompletedTask;
    });

    // The module that declares the control, whose handlers and KeyPreview hear its keys. One placed in a UserControl belongs to the
    // form, or the UserControl, that UserControl is on (#7939). Where none declares it, the nearest.
    private static (IModuleExecutionRoot? Root, bool Declares) ModuleOf(Control box)
    {
        if (FormControls.TryOf(box, out var controls) && controls.DeclaringRoot is { } declaring)
            return (declaring, !VBProps.GetAddedAtRunTime(box));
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

    /// <summary>The form's handler first, where it has KeyPreview, and then the control's.</summary>
    /// <param name="changed">Called when a handler gives the code back as another, even if a later one changes it back.</param>
    internal static void Deliver(Control box, EventClass ev, int code, int? shift, Action<int> completed, Action? changed = null)
    {
        var module = ModuleOf(box);
        DeliverToForm(box, module.Root, ev, code, shift, (result, formHeard) =>
        {
            // The control hears the code the form's handler leaves (measured, #9058). A KeyUp keeps its own.
            var next = ev == ComponentBaseClass.KeyUpEvent && module.Root is not VBUserControl ? code : result;
            if (next != code)
                changed?.Invoke();
            DeliverToControl(box, module, ev, next, shift, (last, heard) => Answered(module.Root, ev, last, formHeard || heard, completed), changed);
        });
    }

    /// <summary>The control's own handlers alone, and those of a WithEvents variable.</summary>
    internal static void DeliverToControl(Control box, EventClass ev, int code, int? shift, Action<int> completed)
    {
        var module = ModuleOf(box);
        DeliverToControl(box, module, ev, code, shift, (result, heard) => Answered(module.Root, ev, result, heard, completed), null);
    }

    /// <summary>The form's handler alone, and nobody where it hasn't got KeyPreview.</summary>
    internal static void DeliverToForm(Control box, EventClass ev, int code, int? shift, Action<int> completed)
    {
        var root = ModuleOf(box).Root;
        DeliverToForm(box, root, ev, code, shift, (result, heard) => Answered(root, ev, result, heard, completed));
    }

    // Where nothing heard it, the control still does its work after a handler that's running, its own KeyDown above all, which gives the thread back now and
    // then. In VB6 the input waits for it (#9058).
    private static void Answered(IModuleExecutionRoot? root, EventClass ev, int result, bool heard, Action<int> completed)
    {
        if (heard || ev == ComponentBaseClass.KeyUpEvent || root?.Events is not { MakesInputWait: true } events)
            completed(result);
        else
            events.Raise(ev.Name, () =>
            {
                completed(result);
                return Task.CompletedTask;
            });
    }

    // #7857 measures preview for a UserControl's own TextBox. A TextBox the form placed into it still has the form's preview.
    private static string? PreviewHandler(Control box, IModuleExecutionRoot? root, EventClass ev)
    {
        if (root is not AvaloniaObject previewing || !AttachedProperties.GetKeyPreview(previewing))
            return null;
        if (root is not VBUserControl)
            return $"Form_{ev.Name}";
        return box is VBTextBox ? $"UserControl_{ev.Name}" : null;
    }

    // Both say with the code whether a handler has run for it.
    private static void DeliverToForm(Control box, IModuleExecutionRoot? root, EventClass ev, int code, int? shift, Action<int, bool> completed)
    {
        if (PreviewHandler(box, root, ev) is { } handler)
        {
            IReadOnlyList<Vb6Value> args = shift is { } mask
                ? [new Vb6Value(code), new Vb6Value(mask)] : [new Vb6Value(code)];
            root!.ExecuteKeyboardEvent(handler, args, 0, result => completed(result, true));
        }
        else
            completed(code, false);
    }

    private static void DeliverToControl(Control box, (IModuleExecutionRoot? Root, bool Declares) module, EventClass ev, int code, int? shift, Action<int, bool> completed, Action? changed)
    {
        if (code == 0)
        {
            completed(0, false);
            return;
        }
        var handlers = ControlEvents.Handlers(box, module.Root, ev.Name);
        // Which module a control made at run time belongs to isn't certain in a UserControl: its handler runs, unheeded.
        if (module.Declares || handlers.All(handler => handler.Root is not VBUserControl))
        {
            var hears = handlers.Exists(handler => handler.Root.Handles(handler.Name));
            ControlEvents.Raise(ControlEvents.DeclaringRoot(box) ?? module.Root, handlers, VBProps.GetIndex(box),
                () => shift is { } mask ? [new Vb6Value(code), new Vb6Value(mask)] : [new Vb6Value(code)],
                writableFrom: 0, completed: args => completed(Convert.ToInt32(args[0].Value), hears), scope: box, keyboard: true, itsName: ControlEvents.NameOf(box, ev.Name),
                changed: changed is null ? null : (before, after) =>
                {
                    if (Convert.ToInt32(before.Value) != Convert.ToInt32(after.Value))
                        changed();
                });
            return;
        }
        var heard = false;
        Next(0, code);

        void Next(int i, int current)
        {
            if (i == handlers.Count)
            {
                completed(current, heard);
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
            if (!module.Declares && handler.Root is VBUserControl)
            {
                handler.Root.ExecuteSub(handler.Name, args);
                Next(i + 1, current);
                return;
            }
            heard = true;
            handler.Root.ExecuteKeyboardEvent(handler.Name, args, writable, result =>
            {
                if (result != current)
                    changed?.Invoke();
                Next(i + 1, result);
            });
        }
    }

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
            // #1509: multibyte KeyAscii is unmeasured. Leave the entire input to the host as before, behind the letters that wait for a handler.
            if (!ansi.IsSingleByte && HasNonAscii(text))
            {
                if (IsWaiting(target))
                {
                    e.Handled = true;
                    Answered(ModuleOf(target).Root, ComponentBaseClass.KeyPressEvent, 0, false, _ => type(text));
                }
                return;
            }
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
                throw new NotImplementedException("Non-ASCII KeyAscii conversion is not implemented (#8372)");
            ascii &= 0xff;
            if (ascii < 32)
                return null;
        }
        return VB6BuiltIns.ChrInCodePage(ascii, ansi);
    }
}
