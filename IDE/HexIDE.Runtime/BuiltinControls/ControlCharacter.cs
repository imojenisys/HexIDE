using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Ctrl with a letter, which is a character from 1 to 26, and what a text box does with one. It goes by the character that <c>KeyPress</c> leaves, whichever key
/// it came from (measured, #9155): 3 copies, 22 pastes, 24 cuts, 26 takes back and 8 deletes, and every other one does nothing. So a program that sets
/// <c>KeyAscii</c> to 0 at 22 keeps its box from being pasted into.
/// </summary>
internal static class ControlCharacter
{
    /// <summary>The character of a letter with Ctrl, or with Ctrl and Shift.</summary>
    internal static int? OfLetter(KeyEventArgs e) =>
        e.Key is >= Key.A and <= Key.Z && e.KeyModifiers is KeyModifiers.Control or (KeyModifiers.Control | KeyModifiers.Shift) ? 1 + e.Key - Key.A : null;

    /// <summary>
    /// The character of a Mac's Cmd with A, C, V, X or Z, for a text box. VB6 hasn't heard of Cmd, so no KeyDown is raised for it. But a program that keeps
    /// its box from being pasted into does so in KeyPress, and there people paste with Cmd+V.
    /// </summary>
    internal static int? OfCommand(KeyEventArgs e, KeyModifiers? command = null) =>
        (command ?? Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers) == KeyModifiers.Meta && e.KeyModifiers == KeyModifiers.Meta
        && e.Key is Key.A or Key.C or Key.V or Key.X or Key.Z ? 1 + e.Key - Key.A : null;

    /// <summary>The key by which Avalonia's text box does what VB6's does with <paramref name="character"/>, or null where that's nothing.</summary>
    internal static KeyGesture? KeyFor(int character)
    {
        var keys = Application.Current?.PlatformSettings?.HotkeyConfiguration;
        return character switch
        {
            // VB6 selects nothing. Everybody expects it, and it costs nothing.
            1 => Of(keys?.SelectAll, Key.A),
            3 => Of(keys?.Copy, Key.C),
            8 => new KeyGesture(Key.Back),
            22 => Of(keys?.Paste, Key.V),
            24 => Of(keys?.Cut, Key.X),
            26 => Of(keys?.Undo, Key.Z),
            _ => null,
        };

        static KeyGesture Of(System.Collections.Generic.List<KeyGesture>? gestures, Key key) =>
            gestures?.FirstOrDefault(gesture => gesture.Key == key) ?? gestures?.FirstOrDefault() ?? new KeyGesture(key, KeyModifiers.Control);
    }

    /// <summary>The same as the event of that key, for <paramref name="box"/>.</summary>
    internal static KeyEventArgs? EventFor(TextBox box, int character) => KeyFor(character) is { } key
        ? new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key.Key, KeyModifiers = key.KeyModifiers, Source = box }
        : null;
}
