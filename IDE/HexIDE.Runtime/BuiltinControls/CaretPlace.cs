using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Where a key takes a text box's caret, where VB6 has another place for it than Avalonia (#9061, #9066), measured in
/// docs/vb6-fidelity-oracle/key-events-keydown-keypress-and-keyup.md.
/// </summary>
internal static class CaretPlace
{
    /// <summary>Puts the caret at <paramref name="position"/>, with nothing selected.</summary>
    internal static void Put(TextBox box, int position)
    {
        box.SetCurrentValue(TextBox.CaretIndexProperty, position);
        // After Shift and an arrow CaretIndex is still where the selection began, and only the presenter knows where the caret is.
        PresenterOf(box)?.MoveCaretToTextPosition(position);
        box.SetCurrentValue(TextBox.SelectionStartProperty, position);
        box.SetCurrentValue(TextBox.SelectionEndProperty, position);
    }

    /// <summary>What goes with a key for a whole word: Ctrl, or Option on a Mac.</summary>
    internal static KeyModifiers Words => Application.Current?.PlatformSettings?.HotkeyConfiguration.WholeWordTextActionModifiers ?? KeyModifiers.Control;

    /// <summary>
    /// Moves the caret for a key where VB6 moves it otherwise than Avalonia: Ctrl or Alt with an arrow, and the page keys. The key is handled then. An arrow,
    /// Home and End by themselves only let the selection go, and Avalonia moves on from the caret.
    /// </summary>
    internal static void Take(TextBox box, KeyEventArgs e, bool multiLine)
    {
        if (e.Handled)
            return;
        var selects = e.KeyModifiers.HasFlag(KeyModifiers.Shift);
        var others = e.KeyModifiers & ~KeyModifiers.Shift;
        var side = e.Key is Key.Left or Key.Right;
        var line = side || e.Key is Key.Up or Key.Down or Key.Home or Key.End;
        var words = Words;
        if (side && others == words)
        {
            e.Handled = true;
            // In a password box the words don't show: it goes to the end (measured, #9061).
            Go(box, box.PasswordChar != default ? e.Key == Key.Right ? box.Text?.Length ?? 0 : 0
                : WordStop(box.Text ?? "", box.SelectionEnd, e.Key == Key.Right), selects);
        }
        else if (e.Key is Key.Delete or Key.Back && e.KeyModifiers != words
                 && (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift) || e.KeyModifiers.HasFlag(KeyModifiers.Alt) && !e.KeyModifiers.HasFlag(KeyModifiers.Control))
                 || line && e.KeyModifiers.HasFlag(KeyModifiers.Alt) || multiLine && e.Key is Key.Up or Key.Down && others == KeyModifiers.Control)
            // None of these does anything.
            e.Handled = true;
        else if (line && !selects && box.SelectionStart != box.SelectionEnd)
            // It starts at the caret, wherever in a selection that is. Avalonia would go to the selection's edge.
            Put(box, box.SelectionEnd);
        else if (e.Key is Key.PageUp or Key.PageDown)
        {
            // With one line there's no page to turn, and what's selected stays selected.
            e.Handled = true;
            if (multiLine && others == KeyModifiers.None)
                TurnPage(box, e.Key == Key.PageDown, selects);
        }
    }

    private static void Go(TextBox box, int position, bool selects)
    {
        if (!selects)
        {
            Put(box, position);
            return;
        }
        box.SetCurrentValue(TextBox.SelectionEndProperty, position);
        PresenterOf(box)?.MoveCaretToTextPosition(position);
    }

    /// <summary>
    /// The next place on from <paramref name="from"/>, or back from it, where Ctrl and an arrow stop: the start of a word, the end of a line, and both ends
    /// of the text.
    /// </summary>
    internal static int WordStop(string text, int from, bool on)
    {
        var step = on ? 1 : -1;
        for (var at = from + step; at >= 0 && at <= text.Length; at += step)
            if (Stops(text, at))
                return at;
        return Math.Clamp(from, 0, text.Length);
    }

    // A word goes to the next blank or hyphen. A dot, a comma, a bracket and most other signs are part of it. The few signs named here are the ones that
    // were found to part words (sw28, sw30).
    private static bool Stops(string text, int at)
    {
        if (at == 0 || at == text.Length || text[at] == '\r')
            return true;
        var (before, here) = (text[at - 1], text[at]);
        if (here is ' ' or '\t' or '\n')
            return false;
        return before switch
        {
            ' ' or '\t' or '\n' => true,
            '-' => here is not ('-' or '.' or ',' or ';' or ':' or '!' or '?' or ')' or ']' or '}'),
            '!' or '?' or '|' or '\u2013' or '\u2014' => char.IsLetterOrDigit(here),
            _ => here is '\\' or '+' or '\u2014' || here == '-' && char.IsDigit(before) && at + 1 < text.Length && char.IsDigit(text[at + 1]),
        };
    }

    // The view goes on by the lines it shows less one, as far as there are lines, and the caret goes with it by as many. At the end nothing moves.
    private static void TurnPage(TextBox box, bool down, bool selects)
    {
        if (PresenterOf(box) is not { } presenter || presenter.FindAncestorOfType<ScrollViewer>() is not { } scroll)
            return;
        var lines = presenter.TextLayout.TextLines;
        var height = lines[0].Height;
        if (height <= 0)
            return;
        var shown = Math.Max(1, (int)Math.Floor(scroll.Viewport.Height / height + 0.01));
        // The first line that's whole: at the text's end, and once the caret has scrolled the view, a part of a line stands above it.
        var top = (int)Math.Ceiling(scroll.Offset.Y / height - 0.05);
        var next = Math.Clamp(top + (down ? 1 : -1) * Math.Max(1, shown - 1), 0, Math.Max(0, lines.Count - shown));
        if (next == top)
            return;
        presenter.MoveCaretToTextPosition(box.SelectionEnd);
        for (var line = Math.Abs(next - top); line > 0; line--)
            presenter.MoveCaretVertical(down ? LogicalDirection.Forward : LogicalDirection.Backward);
        var position = presenter.CaretIndex;
        scroll.Offset = scroll.Offset.WithY(next * height);
        Go(box, position, selects);
    }

    private static TextPresenter? PresenterOf(TextBox box) => box.GetVisualDescendants().OfType<TextPresenter>().FirstOrDefault();
}
