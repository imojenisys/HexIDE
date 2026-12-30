using System;
using Avalonia.Controls;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>Which item a letter, a digit, a sign or a space finds in a list, as VB6's ListBox, FileListBox, DirListBox and Dropdown List look for it (measured, #8139, #9060 and #9155).</summary>
internal sealed class LetterSearch(ItemsControl list)
{
    // A sorted list finds the first item that starts with everything typed, where each letter follows the last within two
    // seconds: v found avocado after a at 2.0 s, and nothing at 2.5 s (measured, #8139). One that finds nothing is forgotten, and leaves the selection,
    // unless it's the only letter so far once more: then it goes on to the next item. Backspace looks for what's typed once more, and takes the last
    // letter back (measured, #9060).
    private string typedSoFar = "";
    private long lastTyped;
    internal Func<long> Clock { get; set; } = () => Environment.TickCount64;

    internal static bool Takes(char typed) => typed is >= ' ' and < (char)127 or '\b';

    /// <summary>
    /// The next letter starts afresh: after Esc, after a key that has moved the item of a list without MultiSelect, and once the focus has left. Code and the
    /// mouse may change the item in between (measured, #9060).
    /// </summary>
    internal void Forget() => typedSoFar = "";

    /// <summary>The item <paramref name="letter"/> finds from the one at <paramref name="from"/> on, or null.</summary>
    internal int? Find(char letter, int from, bool sorted) => sorted ? NextInASortedList(letter, from) : NextStartingWith(letter, from);

    private int? NextInASortedList(char letter, int from)
    {
        if (Clock() - lastTyped > 2000)
            typedSoFar = "";
        lastTyped = Clock();
        if (letter == '\b')
        {
            var again = typedSoFar.Length > 0 ? FirstStartingWith(typedSoFar) : null;
            typedSoFar = typedSoFar[..Math.Max(0, typedSoFar.Length - 1)];
            return again;
        }
        if (FirstStartingWith(typedSoFar + letter) is { } found)
        {
            typedSoFar += letter;
            return found;
        }
        return typedSoFar.Length == 1 && char.ToUpperInvariant(typedSoFar[0]) == char.ToUpperInvariant(letter) ? NextStartingWith(letter, from) : null;
    }

    private int? FirstStartingWith(string typed)
    {
        for (var index = 0; index < list.ItemCount; index++)
            if (list.Items[index]?.ToString() is { } text && text.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
                return index;
        return null;
    }

    // Each letter or digit is a search of its own in a list that isn't sorted, so one pressed again goes on to the next item.
    private int? NextStartingWith(char letter, int from)
    {
        var prefix = letter.ToString();
        for (var step = 1; step <= list.ItemCount; step++)
        {
            var index = (Math.Max(-1, from) + step) % list.ItemCount;
            if (list.Items[index]?.ToString() is { } text && text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return index;
        }
        return null;
    }
}
