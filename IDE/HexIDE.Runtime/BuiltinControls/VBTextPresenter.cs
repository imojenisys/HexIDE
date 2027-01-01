using System;
using Avalonia;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Media.TextFormatting.Unicode;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed class VBTextPresenter : TextPresenter
{
    private Size constraint;
    private Size? arrangeConstraint;
    private (int Start, int End) layoutSelection;
    private bool changingSelection;

    public static readonly StyledProperty<bool> MultiLineProperty =
        AvaloniaProperty.Register<VBTextPresenter, bool>(nameof(MultiLine));

    public bool MultiLine
    {
        get => GetValue(MultiLineProperty);
        set => SetValue(MultiLineProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextPresenter);

    internal int LayoutCount { get; private set; }

    protected override TextLayout CreateTextLayout()
    {
        if (arrangeConstraint is { } arranged)
            constraint = arranged;

        LayoutCount++;
        layoutSelection = DrawnSelection();
        var (start, end) = layoutSelection;
        if (start == end || Text is not { Length: > 0 } text)
            return base.CreateTextLayout();

        if (PasswordChar != default && !RevealPassword)
            text = new string(PasswordChar, text.Length);

        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var unselected = new GenericTextRunProperties(typeface, FontSize, foregroundBrush: Foreground, fontFeatures: FontFeatures);
        var selected = new GenericTextRunProperties(typeface, FontSize, foregroundBrush: SelectionForegroundBrush, fontFeatures: FontFeatures);
        var paragraph = new GenericTextParagraphProperties(FlowDirection, TextAlignment, true, false,
            unselected, TextWrapping, LineHeight, 0, LetterSpacing);
        var source = new SelectionTextSource(text, GraphemeEnd(text, start), GraphemeEnd(text, end), unselected, selected);
        return new TextLayout(source, paragraph,
            maxWidth: LayoutLimit(constraint.Width), maxHeight: LayoutLimit(constraint.Height));
    }

    private (int Start, int End) DrawnSelection()
    {
        if (!ShowSelectionHighlight || SelectionForegroundBrush is null || !string.IsNullOrEmpty(PreeditText) ||
            SelectionStart == SelectionEnd)
            return default;

        return (Math.Min(SelectionStart, SelectionEnd), Math.Max(SelectionStart, SelectionEnd));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        var previous = changingSelection;
        changingSelection = change.Property == SelectionStartProperty || change.Property == SelectionEndProperty;
        try
        {
            base.OnPropertyChanged(change);
            if (change.Property == MultiLineProperty || change.Property == TextElement.FontFeaturesProperty)
                InvalidateTextLayout();
        }
        finally
        {
            changingSelection = previous;
        }
    }

    protected override void InvalidateTextLayout()
    {
        if (!changingSelection || !string.IsNullOrEmpty(PreeditText))
        {
            base.InvalidateTextLayout();
            return;
        }

        // The two ends change separately. Touch handles can query geometry in between, while only
        // the range left at measure time needs to be shaped with the selection foreground (#9397).
        if (layoutSelection != DrawnSelection())
            InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (availableSize != constraint || layoutSelection != DrawnSelection())
        {
            constraint = availableSize;
            return base.MeasureOverride(availableSize);
        }

        // The base measure disposes even a valid layout. Keep it when a transient selection
        // collapsed again, or an input route already built the layout at this constraint.
        InvalidateArrange();
        var layout = TextLayout;
        _ = CursorRectangle;
        return new Size(layout.WidthIncludingTrailingWhitespace, layout.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var measured = TextLayout;
        var arranged = new Size(Math.Ceiling(finalSize.Width), double.PositiveInfinity);
        if (arranged == constraint)
            return finalSize.WithWidth(Math.Max(finalSize.Width, Math.Ceiling(measured.WidthIncludingTrailingWhitespace)));

        // The base first reads the measured layout. It calls CreateTextLayout again only if it
        // changes its private constraint to the arranged width.
        arrangeConstraint = arranged;
        try
        {
            return base.ArrangeOverride(finalSize);
        }
        finally
        {
            arrangeConstraint = null;
        }
    }

    // TextPresenter treats constraints within ten machine epsilons of zero as unbounded.
    private static double LayoutLimit(double value) => Math.Abs(value) < 2.220446049250313e-15 ? double.PositiveInfinity : value;

    // Avalonia extends a style run through the end of an intersected grapheme. Start at a known
    // boundary near the endpoint, since a fixed lookbehind could cut a joiner sequence or a flag pair.
    private static int GraphemeEnd(string text, int index)
    {
        if (index >= text.Length)
            return text.Length;

        var start = index;
        while (start > 0 && !IsSafeGraphemeBoundary(text[start - 1], text[start]))
            start--;

        var graphemes = new GraphemeEnumerator(text.AsSpan(start));
        while (start < index && graphemes.MoveNext(out var grapheme))
            start += grapheme.Length;
        return start;
    }

    private static bool IsSafeGraphemeBoundary(char before, char after) =>
        before == '\n' || (before == '\r' ? after != '\n' : char.IsAscii(before) && char.IsAscii(after));

    private sealed class SelectionTextSource(string text, int start, int end, TextRunProperties unselected,
        TextRunProperties selected) : ITextSource
    {
        public TextRun? GetTextRun(int textSourceIndex)
        {
            if (textSourceIndex >= text.Length)
                return null;
            if (textSourceIndex < start)
                return new TextCharacters(text.AsMemory(textSourceIndex, start - textSourceIndex), unselected);
            if (textSourceIndex < end)
                return new TextCharacters(text.AsMemory(textSourceIndex, end - textSourceIndex), selected);
            return new TextCharacters(text.AsMemory(textSourceIndex), unselected);
        }
    }

    static VBTextPresenter()
    {
        TextProperty.OverrideMetadata<VBTextPresenter>(new StyledPropertyMetadata<string?>(
            coerce: (presenter, text) => DisplayText(text, ((VBTextPresenter)presenter).MultiLine)));
        MultiLineProperty.Changed.AddClassHandler<VBTextPresenter>((presenter, _) => presenter.CoerceValue(TextProperty));
    }

    // Of CR and LF, only a CR LF pair in a MultiLine box starts a line (measured, #7918). Use an invisible word joiner
    // for each suppressed break character so Avalonia's layout keeps the original caret and selection offsets.
    private static string? DisplayText(string? text, bool multiLine)
    {
        if (text is null)
            return null;

        var first = NextSuppressedBreak(text.AsSpan(), multiLine);
        if (first < 0)
            return text;

        return string.Create(text.Length, (text, first, multiLine), static (buffer, state) =>
        {
            state.text.AsSpan().CopyTo(buffer);
            var index = state.first;
            do
            {
                buffer[index] = '\u2060';
                buffer = buffer[(index + 1)..];
                index = NextSuppressedBreak(buffer, state.multiLine);
            } while (index >= 0);
        });
    }

    private static int NextSuppressedBreak(ReadOnlySpan<char> text, bool multiLine)
    {
        var start = 0;
        while (true)
        {
            var next = text[start..].IndexOfAny('\r', '\n');
            if (next < 0)
                return -1;

            var index = start + next;
            if (!multiLine || text[index] != '\r' || index + 1 == text.Length || text[index + 1] != '\n')
                return index;

            start = index + 2;
        }
    }
}
