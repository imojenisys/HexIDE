using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;
using HexIDE.Runtime.RichText;

namespace HexIDE.Runtime.BuiltinControls;

/// <summary>
/// Keep the measures of every line, but the letters of only the last 500 paragraphs laid out. One TextLayout with
/// style overrides for the whole box walked the remaining text for every line (Avalonia #17054, measured in #9224).
/// </summary>
internal sealed class RichTextLines
{
    private static readonly TextRunProperties Default = new GenericTextRunProperties(new Typeface("MS Sans Serif"), 11, foregroundBrush: Brushes.Black);
    private static readonly TextParagraphProperties Wrapped = new GenericTextParagraphProperties(Default, textWrapping: TextWrapping.Wrap, lineHeight: double.NaN);
    private static readonly TextParagraphProperties Unwrapped = new GenericTextParagraphProperties(Default, lineHeight: double.NaN);

    private readonly List<Paragraph> paragraphs = [];
    private readonly List<Line> lines = [];
    private readonly LinkedList<Paragraph> kept = new();
    private readonly Dictionary<(RtfCharacterFormat Format, bool Selected), TextRunProperties> properties = [];
    private RtfDocument? document;
    private (int From, int To) selection;
    private double width;
    private bool wrap;
    private IBrush? grey;
    private Color? greyColor;

    internal int Limit { get; set; } = 500;
    internal int LayoutCount { get; private set; }
    internal IReadOnlyList<Line> TextLines => lines;

    internal RichTextLines For(VBRichTextBox box)
    {
        var next = box.Document;
        (int From, int To) selected = box.IsFocused && box.TextLength > 0 ? (box.Start, box.Start + box.TextLength) : (int.MaxValue, int.MaxValue);
        var available = Math.Max(1, box.Bounds.Width - 4);
        var disabled = box.IsEffectivelyEnabled ? null : VBColor.FromSystemColor(VbSystemColor.Graytext).ToBrush();
        var color = (disabled as ISolidColorBrush)?.Color;
        if (width != available || wrap != box.MultiLine || grey != disabled || greyColor != color)
        {
            Clear();
            (width, wrap, grey, greyColor) = (available, box.MultiLine, disabled, color);
        }
        var sameDocument = document == next;
        if (sameDocument && selection == selected) return this;

        var difference = document == null ? 0 : sameDocument ? int.MaxValue : FirstDifference(document, next);
        if (selection != selected)
            difference = Math.Min(difference, selection.From == selected.From
                ? Math.Min(selection.To, selected.To) : Math.Min(selection.From, selected.From));
        // A box that changes colour repeatedly needn't keep every colour it ever used.
        if (!sameDocument && properties.Count > 2 * next.Runs.Count)
        {
            var formats = next.Runs.Select(run => run.Format).ToHashSet();
            foreach (var key in properties.Keys)
                if (!formats.Contains(key.Format)) properties.Remove(key);
        }
        (document, selection) = (next, selected);
        ReplaceFrom(difference, sameDocument);
        return this;
    }

    private static int FirstDifference(RtfDocument before, RtfDocument after)
    {
        var same = before.Text.AsSpan().CommonPrefixLength(after.Text);
        var offset = 0;
        for (var i = 0; offset < same && i < before.Runs.Count && i < after.Runs.Count; i++)
        {
            var old = before.Runs[i];
            var next = after.Runs[i];
            if (old.Format != next.Format) return offset;
            if (old.Text.Length != next.Text.Length) return Math.Min(same, offset + Math.Min(old.Text.Length, next.Text.Length));
            offset += old.Text.Length;
        }
        return same;
    }

    private void ReplaceFrom(int difference, bool onlySelection)
    {
        // An end right at the change may have been the end of the text, or a CR that's now part of a CR LF.
        var first = paragraphs.Count;
        while (first > 0 && paragraphs[first - 1].End >= difference) first--;
        var start = first == 0 ? 0 : paragraphs[first - 1].End;
        var next = Split(start);
        var oldEnd = paragraphs.Count;
        var newEnd = next.Count;
        while (oldEnd > first && newEnd > 0 && paragraphs[oldEnd - 1].Matches(next[newEnd - 1]))
            next[--newEnd] = paragraphs[--oldEnd];

        // Between two selections the paragraphs neither touched can stay too.
        for (var i = first; i < oldEnd; i++)
        {
            if (onlySelection && i - first < newEnd && paragraphs[i].Matches(next[i - first])) next[i - first] = paragraphs[i];
            else paragraphs[i].Drop();
        }
        if (first < paragraphs.Count)
        {
            var line = paragraphs[first].FirstLine;
            lines.RemoveRange(line, lines.Count - line);
            paragraphs.RemoveRange(first, paragraphs.Count - first);
        }
        var top = lines.Count == 0 ? 0 : lines[^1].Top + lines[^1].Height;
        foreach (var paragraph in next)
        {
            paragraph.Place(start, ref top);
            paragraphs.Add(paragraph);
            start = paragraph.End;
        }
    }

    private List<Paragraph> Split(int start)
    {
        var text = document!.Text;
        var runs = document.Runs;
        var result = new List<Paragraph>();
        var parts = new List<Part>();
        var run = 0;
        var offset = 0;
        while (true)
        {
            // U+0085, U+2028 and U+2029 break lines inside the layout, not paragraphs (#9224).
            var at = text.AsSpan(start).IndexOfAny("\r\n\v\f");
            var end = at < 0 ? text.Length : start + at + 1;
            if (at >= 0 && text[end - 1] == '\r' && end < text.Length && text[end] == '\n') end++;
            for (var pos = start; pos < end;)
            {
                while (offset + runs[run].Text.Length <= pos) offset += runs[run++].Text.Length;
                var selected = pos >= selection.From && pos < selection.To;
                var until = Math.Min(end, offset + runs[run].Text.Length);
                if (pos < selection.From) until = Math.Min(until, selection.From);
                else if (selected) until = Math.Min(until, selection.To);
                parts.Add(new Part(until - start, runs[run].Format, selected));
                pos = until;
            }
            result.Add(new Paragraph(this, text[start..end], [.. parts], at < 0));
            if (at < 0) return result;
            parts.Clear();
            start = end;
        }
    }

    internal readonly record struct Part(int End, RtfCharacterFormat Format, bool Selected);

    internal sealed class Paragraph(RichTextLines owner, string text, Part[] parts, bool last) : ITextSource
    {
        private readonly string content = text;
        private readonly Part[] looks = parts;
        private TextLayout? layout;
        private LinkedListNode<Paragraph>? node;
        private Line[]? measured;

        internal int Start { get; private set; }
        internal int End => Start + content.Length;
        internal int FirstLine { get; private set; }
        internal bool Matches(Paragraph other) => content == other.content && looks.AsSpan().SequenceEqual(other.looks);

        internal void Place(int start, ref double top)
        {
            (Start, FirstLine) = (start, owner.lines.Count);
            if (measured == null)
            {
                var lines = Layout.TextLines;
                var count = lines.Count;
                // The empty line after a break belongs to the next paragraph.
                if (!last && lines[^1].Length == 0) count--;
                measured = new Line[count];
                for (var i = 0; i < count; i++) measured[i] = new Line(this, i, lines[i]);
            }
            foreach (var line in measured)
            {
                line.Top = top;
                top += line.Height;
                owner.lines.Add(line);
            }
        }

        internal TextLayout Layout
        {
            get
            {
                if (layout != null) return layout;
                if (owner.kept.Count >= owner.Limit) owner.kept.First!.Value.Drop();
                layout = new TextLayout(this, owner.wrap ? Wrapped : Unwrapped, maxWidth: owner.width, textRunCache: null);
                node = owner.kept.AddLast(this);
                owner.LayoutCount++;
                return layout;
            }
        }

        internal void Drop()
        {
            if (node == null) return;
            owner.kept.Remove(node);
            node = null;
            layout!.Dispose();
            layout = null;
        }

        public TextRun? GetTextRun(int index)
        {
            if (index >= content.Length) return null;
            var i = 0;
            while (looks[i].End <= index) i++;
            var part = looks[i];
            var length = part.End - index;
            if (part.End < content.Length)
            {
                // As in FormattedTextSource, a change of look in the middle of a grapheme waits until its end.
                var letters = new GraphemeEnumerator(content.AsSpan(index));
                while (letters.MoveNext(out var letter))
                    if (letter.Offset + letter.Length >= length) { length = letter.Offset + letter.Length; break; }
            }
            return new TextCharacters(content.AsMemory(index, length), owner.Properties(part.Format, part.Selected));
        }
    }

    private static SolidColorBrush BrushOf(int color) => new(Color.FromRgb((byte)color, (byte)(color >> 8), (byte)(color >> 16)));

    private TextRunProperties Properties(RtfCharacterFormat format, bool selected)
    {
        if (properties.TryGetValue((format, selected), out var existing)) return existing;
        var decorations = new TextDecorationCollection();
        if (format.Underline) decorations.AddRange(TextDecorations.Underline);
        if (format.StrikeThrough) decorations.AddRange(TextDecorations.Strikethrough);
        return properties[(format, selected)] = new GenericTextRunProperties(
            new Typeface(string.IsNullOrWhiteSpace(format.FontName) ? FontFamily.Default : new FontFamily(format.FontName), format.Italic ? FontStyle.Italic : FontStyle.Normal,
                format.Bold ? FontWeight.Bold : FontWeight.Normal),
            Math.Max(format.PointSize, 0.5) * 96 / 72, decorations,
            grey ?? (selected ? Brushes.White : BrushOf(format.Color)),
            selected && grey == null ? Brushes.Black : format.Highlight is { } behind ? BrushOf(behind) : null);
    }

    internal sealed class Line(Paragraph paragraph, int index, TextLine line)
    {
        private TextLine Current => paragraph.Layout.TextLines[index];
        private readonly int first = line.FirstTextSourceIndex;
        internal int FirstTextSourceIndex => paragraph.Start + first;
        internal int Length { get; } = line.Length;
        internal int NewLineLength { get; } = line.NewLineLength;
        internal double Height { get; } = line.Height;
        internal double Top { get; set; }
        internal IReadOnlyList<TextRun> TextRuns => Current.TextRuns;
        internal void Draw(DrawingContext context, Point origin) => Current.Draw(context, origin.WithY(origin.Y + Top));

        internal CharacterHit GetCharacterHitFromDistance(double distance)
        {
            var hit = Current.GetCharacterHitFromDistance(distance);
            return new CharacterHit(paragraph.Start + hit.FirstCharacterIndex, hit.TrailingLength);
        }

        internal double GetDistanceFromCharacterHit(CharacterHit hit) =>
            Current.GetDistanceFromCharacterHit(new CharacterHit(hit.FirstCharacterIndex - paragraph.Start, hit.TrailingLength));

        internal Rect HitTestTextPosition(int position) =>
            paragraph.Layout.HitTestTextPosition(position - paragraph.Start).WithY(Top);
    }

    internal Rect HitTestTextPosition(int position)
    {
        var first = 0;
        var last = lines.Count - 1;
        while (first < last)
        {
            var mid = (first + last) / 2;
            if (position < lines[mid].FirstTextSourceIndex + lines[mid].Length) last = mid;
            else first = mid + 1;
        }
        return lines[first].HitTestTextPosition(position);
    }

    internal int LineAt(double y)
    {
        var first = 0;
        var last = lines.Count - 1;
        while (first < last)
        {
            var mid = (first + last) / 2;
            if (y < lines[mid].Top + lines[mid].Height) last = mid;
            else first = mid + 1;
        }
        return first;
    }

    internal void Draw(DrawingContext context, Point origin, double height)
    {
        // A letter can reach above or below its line.
        for (var i = Math.Max(0, LineAt(-origin.Y) - 1); i < lines.Count; i++)
        {
            lines[i].Draw(context, origin);
            if (lines[i].Top + origin.Y >= height) break;
        }
    }

    internal void Clear()
    {
        while (kept.First != null) kept.First.Value.Drop();
        properties.Clear();
        lines.Clear();
        paragraphs.Clear();
        document = null;
    }
}
