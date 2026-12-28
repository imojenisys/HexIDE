using System.Collections.Frozen;

namespace HexIDE.Runtime.Interpreter;

/// <summary>
/// VB6's text compare: what <c>Option Compare Text</c> gives the comparison operators and <c>Select Case</c>, what a
/// Collection's keys use, and what a compare of 1 gives the string functions. Measured on vb6.exe under en-GB, native and
/// p-code alike (docs/vb6-fidelity-oracle/option-compare-text-and-vb6s-text-compare.md, "Option Compare Text", #1567). There are two rules, because vb6.exe has two:
/// <list type="bullet">
/// <item><b>Comparing</b> two strings (<see cref="Compare"/>) goes a level at a time. First the letters' primary weights,
/// case ignored, an expansion such as ß counting as its two letters, and the word-sort and ignorable characters skipped;
/// then their accents, left to right except in French (#9151); then the word-sort characters (the hyphen, the apostrophe,
/// the two dashes and the control characters), where one that comes later in the string sorts first. Chr(0) and the soft hyphen are ignored
/// altogether, and an empty string is below any other, those two included.</item>
/// <item><b>Searching</b> (<see cref="IndexOf"/>, <see cref="LastIndexOf"/>) matches a character at a time, case ignored
/// and the seven expansions read as their letters, and nothing else merges: a hyphen, Chr(0) or ¹ matches only itself,
/// although each compares equal to something else. InStr, InStrRev and Filter take a match that starts or ends inside an
/// expansion, so "s" is in "ß"; Replace and Split take only whole characters.</item>
/// </list>
/// <para>
/// The rows (VbTextCompare.Table.cs) are vb6.exe's, for the characters Chr(0) to Chr(255) give. The order in
/// Data/text-order.txt adds the letters and regional rules measured in #9151. The measured full-width digits and
/// letters, and kana, have their own rules.
/// Comparison folds those widths and hiragana/katakana, with small/plain/voiced/semi-voiced secondary weights;
/// the prolonged and iteration marks sort last (#5253, oracle PR #5252:
/// docs/vb6-fidelity-oracle/text-compare-beyond-latin-1-width-kana-and-the-double-byte-locales.md).
/// Other characters follow the measured rows by invariant lower case (interpreter-gaps.md).
/// </para>
/// </summary>
internal static partial class VbTextCompare
{
    private enum Kind { Weighted, WordSort, Ignorable }

    private readonly record struct Row(char Character, Kind Kind, int Weight, int Accent);

    private static readonly FrozenDictionary<char, Row> ByCharacter = Rows.ToFrozenDictionary(r => r.Character);

    private static readonly FrozenDictionary<char, string> LettersOf =
        Expansions.ToFrozenDictionary(e => e.Character, e => e.Letters);

    // A character the rows do not hold sorts after every one they do, by its invariant lower case. Unmeasured.
    private const int Unmeasured = int.MaxValue - 0x10000;

    /// <summary>A comparer for keys compared as text, as a Collection's are: equal where <see cref="Compare"/> is 0, and
    /// hashed on what that compares, so "straße" and "STRASSE" are one key.</summary>
    public static StringComparer Comparer => Orders.Current;

    internal static StringComparer CommonComparer => Orders.Common.Value;

    /// <summary>-1, 0 or 1, as <c>StrComp(a, b, vbTextCompare)</c> answers.</summary>
    public static int Compare(string a, string b) => Orders.Current.Compare(a, b);

    private static int CompareInOrder(string a, string b, TextOrder table)
    {
        // An empty string is below any other, even one of only ignorable characters, which compares equal to nothing else.
        if (a.Length == 0 || b.Length == 0)
            return (a.Length > 0 ? 1 : 0) - (b.Length > 0 ? 1 : 0);
        var x = new Letters(a, table);
        var y = new Letters(b, table);
        var accents = 0;
        while (true)
        {
            bool hasX = x.Next(out var left), hasY = y.Next(out var right);
            if (!hasX || !hasY)
            {
                if (hasX != hasY) return hasX ? 1 : -1;
                if (accents != 0) return accents;
                return x.HasWordSort || y.HasWordSort ? CompareWordSort(a, b, table) : 0;
            }
            if (left.Primary != right.Primary)
                return left.Primary.CompareTo(right.Primary);
            // Save the first accent difference (the last in French) until all the primaries agree.
            if (accents == 0 || table.Reverse)
            {
                var difference = left.CompareAccent(right);
                if (difference != 0) accents = difference;
            }
        }
    }

    /// <summary>Whether every character has an oracle weight or measured expansion, without the Unicode fallback.</summary>
    public static bool HasMeasuredWeights(string text) =>
        text.All(c => ByCharacter.ContainsKey(c) || LettersOf.ContainsKey(c));

    /// <summary>Whether the two compare equal as text.</summary>
    public static bool AreEqual(string a, string b) => Compare(a, b) == 0;

    private static int CompareWordSort(string a, string b, TextOrder table)
    {
        var x = new WordSortMarks(a, table);
        var y = new WordSortMarks(b, table);
        while (true)
        {
            bool hasX = x.Next(out var positionX, out var rankX), hasY = y.Next(out var positionY, out var rankY);
            if (!hasX || !hasY)
                return (hasX ? 1 : 0) - (hasY ? 1 : 0);
            if (positionX != positionY)
                return positionX > positionY ? -1 : 1;   // a later one sorts first: "a-bc" is below "-abc"
            if (rankX != rankY)
                return Math.Sign(rankX - rankY);
        }
    }

    // Positive primaries are letters, zero is a mark with no letter, negative values encode word-sort ranks.
    private const int Ignorable = int.MinValue;
    private readonly record struct Weight(int Primary, int Form = 0, long Accent = 0, char FirstTone = default)
    {
        internal int CompareAccent(Weight other)
        {
            if (Form != other.Form) return Form.CompareTo(other.Form);
            if (Accent != other.Accent) return Accent.CompareTo(other.Accent);
            return Math.Sign(FirstTone - other.FirstTone);
        }
    }

    // The letters a string compares by, in order: an expansion gives its two, and a word-sort or ignorable character none.
    private struct Letters(string s, TextOrder table)
    {
        private int index;
        private string? parts;
        private int part;
        private char second;
        internal bool HasWordSort;

        public bool Next(out Weight weight)
        {
            while (Read(out weight))
            {
                if (weight.Primary >= 0) return true;
                HasWordSort = true;
            }
            return false;
        }

        // Read the same stream for all three levels and for hashing. A contraction counts as one position,
        // and the two spellings of a letter with a mark count alike even before a word-sort character.
        internal bool Read(out Weight weight)
        {
            while (second != 0 || parts != null || index < s.Length)
            {
                var before = index;
                if (second == 0 && parts == null)
                {
                    // Plain letters that cannot start a unit need no lookup unless a mark follows.
                    var plain = s[index];
                    if (plain < table.Plain.Length && table.Plain[plain].Primary != 0 &&
                        (index + 1 == s.Length || !IsMark(s[index + 1])))
                    {
                        weight = table.Plain[plain];
                        index++;
                        return true;
                    }
                    while (index < s.Length && IsMark(s[index])) index++;
                }
                if (index == s.Length && parts == null && second == 0)
                {
                    weight = default;
                    foreach (var mark in s.AsSpan(before))
                        weight = weight with { Accent = weight.Accent + Orders.Marks[mark] };
                    return true;
                }

                var start = index;
                var c = ReadLetter(out weight);
                if (weight.Primary == Ignorable) continue;
                if (weight.Primary < 0) return true;
                for (var i = before; i < start; i++)
                    AddMark(ref weight, c, s[i]);
                while (second == 0 && parts != null && IsMark(parts[part]))
                    AddMark(ref weight, c, TakePart());
                while (second == 0 && parts == null && index < s.Length && IsMark(s[index]))
                    AddMark(ref weight, c, s[index++]);
                return true;
            }
            weight = default;
            return false;
        }

        private char ReadLetter(out Weight weight)
        {
            char c;
            if (second != 0)
            {
                c = second;
                second = default;
            }
            else if (parts != null)
                c = TakePart();
            else
            {
                c = FoldComparisonCharacter(s[index]);
                if (table.Units.TryGetValue(c, out var units))
                    foreach (var unit in units)
                        if (s.AsSpan(index).StartsWith(unit.Text, StringComparison.Ordinal))
                        {
                            index += unit.Consumed;
                            weight = unit.Weight;
                            return default;
                        }
                index++;
                if (c >= 0xc0 && Orders.Parts.TryGetValue(c, out parts))
                    c = TakePart();
            }
            if (table.Singles.TryGetValue(c, out weight)) return c;
            if (LettersOf.TryGetValue(c, out var letters))
            {
                second = letters[1];
                weight = table.Singles[letters[0]];
                return letters[0];
            }
            weight = Fallback(c);
            return c;
        }

        private char TakePart()
        {
            var c = parts![part++];
            if (part == parts.Length)
            {
                parts = null;
                part = 0;
            }
            return c;
        }

        private static bool IsMark(char c) => c is >= '\u0300' and <= '\u036f' && Orders.Marks.ContainsKey(c);

        private void AddMark(ref Weight weight, char c, char mark)
        {
            var letter = char.ToLowerInvariant(c);
            if (table.Marked.TryGetValue((letter, mark), out var regional))
            {
                weight = weight with { Primary = regional.Primary, Form = regional.Form };
                return;
            }
            var value = Orders.Marks[mark];
            if ((c == default || letter is >= 'a' and <= 'z') && table.LatinMarks.TryGetValue(mark, out var local))
            {
                value = local;
                // #9151 distinguishes Vietnamese tones in opposite orders. Keep the original ordinal
                // distinction when their sums tie, without reordering the combining characters.
                if (table.Tones && weight.FirstTone == 0) weight = weight with { FirstTone = mark };
            }
            weight = weight with { Accent = weight.Accent + value };
        }
    }

    private static char FoldComparisonCharacter(char c)
    {
        // The full-width digits, and every full-width letter in either case (oracle PRs #5252 and #5344); full-width
        // punctuation is unmeasured and keeps its existing order.
        if (c is >= '０' and <= '９' or >= 'Ａ' and <= 'Ｚ' or >= 'ａ' and <= 'ｚ')
            return (char)(c - 0xFEE0);
        if (c is >= 'ｦ' and <= 'ﾝ')
            return "ヲァィゥェォャュョッーアイウエオカキクケコサシスセソタチツテトナニヌネノハヒフヘホマミムメモヤユヨラリルレロワン"[c - 'ｦ'];
        return c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 0x60) : c;
    }

    private static Weight Fallback(char c)
    {
        if (c is >= 'ー' and <= 'ヾ')
            return new Weight(int.MaxValue);
        var accent = 0;
        if (c is >= 'ァ' and <= 'ヺ')
        {
            const string small = "ァィゥェォッャュョヮヵヶ";
            const string full = "アイウエオツヤユヨワカケ";
            var smallIndex = small.IndexOf(c);
            if (smallIndex >= 0)
            {
                c = full[smallIndex];
                accent = -1;
            }
            else
            {
                var decomposed = c.ToString().Normalize(System.Text.NormalizationForm.FormD);
                if (decomposed.Length == 2 && decomposed[1] is '゙' or '゚')
                {
                    c = decomposed[0];
                    accent = decomposed[1] == '゙' ? 1 : 2;
                }
            }
        }
        return new Weight(Unmeasured + char.ToLowerInvariant(c), Accent: accent);
    }

    // The word-sort characters of a string, each with its position: how many letters come before it, an expansion counting
    // as two and an ignorable character as none (measured: "ß-" is below "s-s", and Chr(0) moves nothing).
    private struct WordSortMarks(string s, TextOrder table)
    {
        private Letters stream = new(s, table);
        private int letters;

        public bool Next(out int position, out int rank)
        {
            while (stream.Read(out var weight))
            {
                if (weight.Primary < 0)
                {
                    position = letters;
                    rank = -1 - weight.Primary;
                    return true;
                }
                letters++;
            }
            position = rank = 0;
            return false;
        }
    }

    private sealed class TextComparer(TextOrder table) : StringComparer
    {
        public override int Compare(string? x, string? y) =>
            x is null || y is null ? (x is null ? 0 : 1) - (y is null ? 0 : 1) : CompareInOrder(x, y, table);

        public override bool Equals(string? x, string? y) => Compare(x, y) == 0;

        public override int GetHashCode(string obj)
        {
            var hash = new HashCode();
            var letters = new Letters(obj, table);
            while (letters.Read(out var weight))
                hash.Add(weight);
            return hash.ToHashCode();
        }
    }

    /// <summary>
    /// Where <paramref name="value"/> is first found in <paramref name="source"/>, from the character at
    /// <paramref name="startIndex"/> on, searching as text: the 0-based index of the character the match starts in, or -1.
    /// <paramref name="length"/> is how many characters of <paramref name="source"/> it spans. With
    /// <paramref name="wholeCharacters"/>, as Replace and Split search, a match must start and end on whole characters;
    /// without it, as InStr and Filter search, a match may start or end inside an expansion. An empty value is found where
    /// the search starts.
    /// </summary>
    public static int IndexOf(string source, string value, int startIndex, bool wholeCharacters, out int length) =>
        new Searchable(source).IndexOf(value, startIndex, wholeCharacters, out length);

    /// <summary>A string folded once for searching as text, for a caller that searches it many times, as Replace and Split
    /// do: folding it again for every match would make each of them quadratic in the string's length.</summary>
    internal sealed class Searchable
    {
        private readonly string hay;
        private readonly int[] from;
        private readonly int[] firstLetter;
        private string? lastValue;
        private string lastNeedle = "";
        private readonly bool expandSharpS;
        private readonly bool expandLigature;

        public Searchable(string source, bool expandSharpS = true, bool expandLigature = true)
        {
            this.expandSharpS = expandSharpS;
            this.expandLigature = expandLigature;
            hay = Fold(source, 0, out from, expandSharpS, expandLigature);
            // The first letter each character gives; the string's length maps to the end.
            firstLetter = new int[source.Length + 1];
            for (int c = 0, u = 0; c <= source.Length; c++)
            {
                while (u < from.Length && from[u] < c)
                    u++;
                firstLetter[c] = u;
            }
        }

        /// <summary>As <see cref="VbTextCompare.IndexOf"/>.</summary>
        public int IndexOf(string value, int startIndex, bool wholeCharacters, out int length)
        {
            length = 0;
            if (value.Length == 0)
                return startIndex;
            if (!ReferenceEquals(value, lastValue))
            {
                lastNeedle = Fold(value, 0, out _, expandSharpS, expandLigature);
                lastValue = value;
            }
            var needle = lastNeedle;
            for (var u = firstLetter[Math.Min(startIndex, firstLetter.Length - 1)]; u + needle.Length <= hay.Length; u++)
            {
                if (!Matches(hay, u, needle))
                    continue;
                var end = u + needle.Length - 1;
                if (wholeCharacters && !(StartsCharacter(from, u) && EndsCharacter(from, end)))
                    continue;
                length = from[end] - from[u] + 1;
                return from[u];
            }
            return -1;
        }
    }

    /// <summary>
    /// Where <paramref name="value"/> is last found in <paramref name="source"/>, as InStrRev searches as text: the 0-based
    /// index of the character the match starts in, for the last match that ends at or before
    /// <paramref name="lastIndex"/>, or -1. A match may start or end inside an expansion.
    /// </summary>
    public static int LastIndexOf(string source, string value, int lastIndex)
    {
        if (value.Length == 0)
            return lastIndex;
        var needle = Fold(value, 0, out _);
        var hay = Fold(source, 0, out var from);
        for (var u = hay.Length - needle.Length; u >= 0; u--)
            if (from[u + needle.Length - 1] <= lastIndex && Matches(hay, u, needle))
                return from[u];
        return -1;
    }

    private static bool Matches(string hay, int at, string needle)
    {
        for (var i = 0; i < needle.Length; i++)
            if (hay[at + i] != needle[i])
                return false;
        return true;
    }

    private static bool StartsCharacter(int[] from, int unit) => unit == 0 || from[unit - 1] != from[unit];

    private static bool EndsCharacter(int[] from, int unit) => unit == from.Length - 1 || from[unit + 1] != from[unit];

    // A string as a search reads it, from the character at start: case folded, an expansion as its letters, and every other
    // character as itself. from[i] is the index of the character the i-th letter came from.
    private static string Fold(string s, int start, out int[] from, bool expandSharpS = true, bool expandLigature = true)
    {
        var letters = new System.Text.StringBuilder(s.Length - start);
        var origin = new List<int>(s.Length - start);
        for (var i = start; i < s.Length; i++)
        {
            if ((expandSharpS || s[i] != 'ß') && (expandLigature || s[i] is not ('Æ' or 'æ'))
                && LettersOf.TryGetValue(s[i], out var expansion))
            {
                letters.Append(expansion);
                for (var k = 0; k < expansion.Length; k++)
                    origin.Add(i);
                continue;
            }
            letters.Append(char.ToLowerInvariant(s[i]));
            origin.Add(i);
        }
        from = [.. origin];
        return letters.ToString();
    }
}
