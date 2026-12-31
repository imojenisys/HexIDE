using System;
using Avalonia;
using Avalonia.Controls.Presenters;

namespace HexIDE.Runtime.BuiltinControls;

internal sealed class VBTextPresenter : TextPresenter
{
    public static readonly StyledProperty<bool> MultiLineProperty =
        AvaloniaProperty.Register<VBTextPresenter, bool>(nameof(MultiLine));

    public bool MultiLine
    {
        get => GetValue(MultiLineProperty);
        set => SetValue(MultiLineProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextPresenter);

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
