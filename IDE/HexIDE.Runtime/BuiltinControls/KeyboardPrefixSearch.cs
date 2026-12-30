using System.Diagnostics;

namespace HexIDE.Runtime.BuiltinControls;

// #9112 and #9298: consecutive letters make one prefix. Repeating a single letter cycles its matches.
internal sealed class KeyboardPrefixSearch
{
    private string prefix = "";
    private long lastLetter;

    internal T? Match<T>(int ascii, long timestamp, IReadOnlyList<T> items, T? selected, Func<T, string> text) where T : class
    {
        if (ascii is not (>= 'A' and <= 'Z' or >= 'a' and <= 'z'))
            return null;
        var letter = char.ToUpperInvariant((char)ascii);
        if (Stopwatch.GetElapsedTime(lastLetter, timestamp) > TimeSpan.FromSeconds(1) || prefix == letter.ToString())
            prefix = letter.ToString();
        else
            prefix += letter;
        lastLetter = timestamp;
        var position = -1;
        for (var i = 0; i < items.Count; i++)
            if (ReferenceEquals(items[i], selected))
            {
                position = i;
                break;
            }
        for (var offset = 1; offset <= items.Count; offset++)
        {
            var item = items[(position + offset) % items.Count];
            if (text(item).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return item;
        }
        return null;
    }
}
