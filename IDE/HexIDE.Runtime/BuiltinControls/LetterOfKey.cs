using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Has a letter go into the control that heard its KeyDown, though that KeyDown gave the focus to another one, disabled or hid the control, or showed a MsgBox (measured,
/// docs/vb6-fidelity-oracle/setfocus-in-keydown-a-held-key-and-undo-by-the-keyboard.md, #9058). Windows has the letter on its way to the first control before
/// KeyDown runs. Avalonia gives it to whatever has the focus when it comes.
/// </summary>
internal static class LetterOfKey
{
    // The last key that a control heard, until its letters have come, it's released, or another one is pressed.
    private static Press? pressed;
    private static bool attached;
    private sealed record Press(Control Control, InputElement Source, Key Key, EventPump? Program)
    {
        internal bool Stopped { get; set; }
    }

    // The letter going to its control. Its handlers run inside one another, so one is enough.
    private static (TextInputEventArgs Letter, Control To)? going;

    /// <summary>The control, or the form without one, that heard the KeyDown of <paramref name="e"/>'s letter, where that letter is on its way to it. It gets the letter
    /// though another form has come meanwhile, a modal one too, and nothing else hears it.</summary>
    internal static Control? GoingTo(RoutedEventArgs e) => ReferenceEquals(going?.Letter, e) ? going?.To : null;

    internal static void Attach()
    {
        if (attached)
            return;
        attached = true;
        DroppedLetters.Attach();
        InputElement.KeyDownEvent.AddClassHandler<TopLevel>((top, e) =>
        {
            // An open list's popup comes after the control on the key's way.
            if (top is PopupRoot || HeldKey.IsGoing(e))
                return;
            pressed = null;
            // The button that had one pressed may never have heard of its release.
            if (e.Key == Key.Space)
                ControlKeyEvents.ForgetSpaces();
        }, RoutingStrategies.Tunnel);
        InputElement.KeyUpEvent.AddClassHandler<TopLevel>((_, e) =>
        {
            PressOrder.EndKey();
            if (pressed?.Key == e.Key)
                pressed = null;
        }, RoutingStrategies.Tunnel);
        InputElement.TextInputEvent.AddClassHandler<TopLevel>(Redirect, RoutingStrategies.Tunnel);
        InputElement.TextInputEvent.AddClassHandler<TopLevel>((_, _) =>
        {
            if (!DroppedLetters.AnotherFollows)
                PressOrder.EndKey();
        }, RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>A control, or a form without one, is about to raise KeyDown for the key.</summary>
    internal static void IsPressed(Control control, KeyEventArgs e)
    {
        // A RichTextBox has them right behind its KeyDown, and then the letter, which is still its own (measured, #9058).
        if (control is VBRichTextBox)
            PressOrder.EndKey();
        else
            PressOrder.HoldForKey();
        if (e.Source is InputElement source)
            pressed = new Press(control, source, e.Key, ProgramOf(control));
    }

    /// <summary>The control's KeyDown is being raised. Calling what this gives stops the key's letter, whether it's waiting for the handler or has still to come.</summary>
    internal static Action Stopper()
    {
        var press = pressed;
        return () => press?.Stopped = true;
    }

    /// <summary>That was a key without a letter and without a release, as the wheel's over a combo box.</summary>
    internal static void Forget() => pressed = null;

    private static EventPump? ProgramOf(ILogical at) => at.GetSelfAndLogicalAncestors().OfType<IModuleExecutionRoot>().FirstOrDefault()?.Events;

    private static void Redirect(TopLevel top, TextInputEventArgs e)
    {
        if (e.Handled || pressed is not { } from)
            return;
        // Its program has ended, and its release may have come to nobody. This is another one's letter (#9370).
        if (from.Program is { IsClosed: true })
        {
            pressed = null;
            return;
        }
        // A key gives one text, or two where a dead key came before it that it doesn't go with (measured, #9058).
        if (!DroppedLetters.AnotherFollows)
            pressed = null;
        if (from.Stopped)
        {
            e.Handled = true;
            return;
        }
        // Where a handler is still running, as at a MsgBox, the letter waits for it, wherever the focus is by now: the box stops what comes to the form.
        if (from.Program is not { MakesInputWait: true })
        {
            // A form hears a key itself where no control has the focus, so what has it now has got it since.
            if (e.Source is not Visual at || ReferenceEquals(at, from.Source) || ReferenceEquals(at, from.Control) || at is not ILogical part
                || from.Control is not IFormView && (from.Control.IsVisualAncestorOf(at) || from.Control.IsLogicalAncestorOf(part)))
                return;
            // A text without a key, as an input method's, stays where it is when the key was another program's.
            if (from.Program is { } program ? !ReferenceEquals(program, ProgramOf(part)) : !ReferenceEquals(TopLevel.GetTopLevel(from.Control), top))
                return;
        }
        e.Handled = true;
        TextBoxKeyEvents.AfterItsEvents(from.Control, () =>
        {
            var target = from.Source.IsAttachedToVisualTree() ? from.Source : from.Control;
            // It's gone with its form, and the letter with it.
            if (from.Stopped || !target.IsAttachedToVisualTree())
                return;
            var outer = going;
            var letter = new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = e.Text, Source = target };
            going = (letter, from.Control);
            try
            {
                target.RaiseEvent(letter);
            }
            finally
            {
                going = outer;
            }
        });
    }
}
