using System.Diagnostics;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Which item letters typed one after the other lead to (measured in VB6 SP6 on a ListView and a TreeView, #9298, #9112). What's typed, each
/// within a second of the one before, is one text. One character, or the same one again and again, goes to the next item behind the selected
/// one, and a longer text to the first that begins with it, the selected one before all others. Without one nothing moves, and the text grows on.
/// </summary>
internal sealed class KeyboardPrefixSearch(bool spaceBegins = false)
{
    private string typed = "";
    private long last;

    internal T? Match<T>(string? character, long timestamp, IReadOnlyList<T> items, T? selected, Func<T, string> text) where T : class
    {
        if (string.IsNullOrEmpty(character) || character[0] < ' ')
            return null;
        if (Stopwatch.GetElapsedTime(last, timestamp) > TimeSpan.FromSeconds(1))
            typed = "";
        // A space begins no text in a ListView, but one in a TreeView, where it finds nothing then.
        if (typed.Length == 0 && character == " " && !spaceBegins)
            return null;
        typed += character;
        last = timestamp;

        var again = typed.Length == character.Length || string.Concat(Enumerable.Repeat(character, typed.Length / character.Length)).Equals(typed, StringComparison.OrdinalIgnoreCase);
        var sought = again ? character : typed;
        var start = 0;
        for (var i = 0; i < items.Count; i++)
            if (ReferenceEquals(items[i], selected))
                start = again ? i + 1 : i;
        for (var i = 0; i < items.Count; i++)
            if (items[(start + i) % items.Count] is var item && text(item).StartsWith(sought, StringComparison.OrdinalIgnoreCase))
                return item;
        return null;
    }
}
