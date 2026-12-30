using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Keeps a key back until the program's KeyDown has answered it (#9058). In VB6 a control does its own work on a key after KeyDown: with
/// <c>KeyCode = 0</c> it does nothing, and with another code it does what that key does (measured,
/// docs/vb6-fidelity-oracle/key-events-keydown-keypress-and-keyup.md). It goes for the keys that arrive as keys. A letter, Backspace, Enter, Esc and
/// Ctrl with a letter arrive as a character too, and KeyDown has no say in that.
/// </summary>
/// <remarks>
/// A held key goes through the window twice: once for its KeyDown, and then as <see cref="IsGoing"/> to the control. <b>Whatever listens for KeyDown above a control
/// asks for that, or it takes the key for a new one.</b> These do, or needn't:
/// <list type="bullet">
/// <item>KeyDown of the control, of <c>WithEvents</c> and of a form with KeyPreview (<see cref="ControlKeyEvents"/>, <see cref="TextBoxKeyEvents"/>): ask.</item>
/// <item>The form's own KeyDown, where no control has the focus (<see cref="ControlKeyEvents.AttachFormKeys"/>): asks. The control's KeyDown may have disabled it.</item>
/// <item>Menu shortcuts (<c>VBLoader</c>), <see cref="VBSSTab"/>, a StatusBar's key panels and <see cref="LetterOfKey"/>: ask.</item>
/// <item>A menu's or a tab's underlined letter, and a UserControl's keys: need Alt with a letter, Tab, Enter or Esc, which are never held.</item>
/// <item>Arrows among buttons, and Shift+Tab: go by the event's source, a button or the control itself.</item>
/// <item>What stops input to a form behind a modal one: stops a held key as any other.</item>
/// </list>
/// </remarks>
internal static class HeldKey
{
    // The key going through after its KeyDown. Its handlers run inside one another, so one is enough.
    private static KeyEventArgs? going;

    /// <summary>Whether <paramref name="e"/> is a key whose KeyDown has run, on its way to the control.</summary>
    internal static bool IsGoing(KeyEventArgs e) => ReferenceEquals(going, e);

    /// <summary>The key with <paramref name="code"/>, where <paramref name="control"/> does its own work on it as a key.</summary>
    internal static Key? KeyOf(Control control, int code) => code switch
    {
        33 => Key.PageUp,
        34 => Key.PageDown,
        35 => Key.End,
        36 => Key.Home,
        37 => Key.Left,
        38 => Key.Up,
        39 => Key.Right,
        40 => Key.Down,
        45 => Key.Insert,
        46 => Key.Delete,
        115 when control is VBComboBox => Key.F4,
        32 when control is VBListBox or VBComboBox { IsDropdownList: true } => Key.Space,
        _ => null,
    };

    /// <summary>Lets the key go on to its control, as the one with <paramref name="code"/>.</summary>
    internal static void Go(Control control, KeyEventArgs e, int code)
    {
        if (KeyOf(control, code) is { } key)
            Go(control, e, key);
    }

    /// <summary>Lets the key go on to its control, as <paramref name="key"/>.</summary>
    internal static void Go(Control control, KeyEventArgs e, Key key) => Go(control, e, key, InputElement.KeyDownEvent);

    /// <summary>Lets the key go on to its control, as <paramref name="key"/> with that one's modifiers.</summary>
    internal static void Go(Control control, KeyEventArgs e, KeyGesture key) => Go(control, e, key.Key, InputElement.KeyDownEvent, key.KeyModifiers);

    /// <summary>Lets the release of a key go on to its control.</summary>
    internal static void Release(Control control, KeyEventArgs e) => Go(control, e, e.Key, InputElement.KeyUpEvent);

    /// <summary>Lets the release of a button's Space go on without a Click, so the button doesn't stay drawn pressed.</summary>
    internal static void LetGo(Button button, KeyEventArgs e)
    {
        var mode = button.ClickMode;
        // Its Click would have come at the press.
        button.SetCurrentValue(Button.ClickModeProperty, ClickMode.Press);
        try
        {
            Go(button, e, Key.Space, InputElement.KeyUpEvent);
        }
        finally
        {
            button.SetCurrentValue(Button.ClickModeProperty, mode);
        }
    }

    private static void Go(Control control, KeyEventArgs e, Key key, RoutedEvent<KeyEventArgs> routed, KeyModifiers? modifiers = null)
    {
        // A part the key was pressed in may be gone by now, as an item of a list that the program filled anew.
        var target = e.Source is InputElement source && source.IsAttachedToVisualTree() ? source : control;
        // One that the handler disabled or left still does it, as in VB6 (measured, sw31).
        if (!target.IsAttachedToVisualTree())
            return;
        var outer = going;
        going = new KeyEventArgs
        {
            RoutedEvent = routed,
            Key = key,
            KeyModifiers = modifiers ?? e.KeyModifiers,
            KeyDeviceType = e.KeyDeviceType,
            Source = target,
        };
        try
        {
            target.RaiseEvent(going);
        }
        finally
        {
            going = outer;
        }
    }
}
