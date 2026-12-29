using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Utilities;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.RichText;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>The whole-text layout before #9224 is the reference, except that an undrawn selection or a caret no longer splits a run.</summary>
public class RichTextBoxLayoutTests
{
    private static readonly string[] Pieces =
    [
        "abc ", "one two three ", "AWordMuchWiderThanTheBoxWithNoSpaces", "\t", "e\u0301", "👩‍💻", "שלום",
        "\r\n", "\r", "\n", "\v", "\f", "\u0085", "\u2028", "\u2029"
    ];

    [AvaloniaFact]
    public void Edited_lines_match_the_whole_text_even_after_their_layouts_have_been_dropped()
    {
        var random = new Random(9224);
        var away = new Button();
        var panel = new Canvas { Children = { away } };
        var window = new Window { Content = panel, Width = 300, Height = 100 };
        try
        {
            window.Show();
            for (var sample = 0; sample < 100; sample++)
            {
                var box = new VBRichTextBox { Width = random.Next(50, 200), Height = 64, MultiLine = sample % 5 != 0 };
                box.Layout.Limit = 3;
                panel.Children.Add(box);
                window.UpdateLayout();
                box.Focus();
                box.SetRtf(Document(string.Concat(random.GetItems(Pieces, 15))));
                for (var step = 1; step <= 25; step++)
                {
                    var length = box.Document.Text.Length;
                    var start = random.Next(length + 1);
                    var count = random.Next(length - start + 1);
                    var change = random.Next(9);
                    switch (change)
                    {
                        case 0: box.Select(start, count + 2); break;
                        case 1: box.Select(start, 0); break;
                        case 2:
                            box.Select(start, count);
                            box.ReplaceSelection(RtfDocument.Empty, plain: false);
                            break;
                        case 3:
                        case 4:
                            box.Select(change == 3 ? start : length, 0);
                            box.ReplaceSelection(Document(string.Concat(random.GetItems(Pieces, 3))), plain: false);
                            break;
                        case 5:
                            box.Select(start, count);
                            box.FormatSelection(f => f with
                            {
                                Bold = !f.Bold, Italic = !f.Italic, PointSize = random.Next(6, 24),
                                Underline = !f.Underline, StrikeThrough = !f.StrikeThrough,
                                Color = random.Next(0x1000000), Highlight = random.Next(0x1000000)
                            });
                            break;
                        case 6: box.IsEnabled = !box.IsEnabled; break;
                        case 7:
                            box.Width = random.Next(50, 200);
                            window.UpdateLayout();
                            break;
                        case 8:
                            if (box.IsFocused) away.Focus();
                            else box.Focus();
                            break;
                    }
                    Compare(box, $"box {sample}, step {step}, change {change}", step % 5 == 0 ? random.NextDouble() : null);
                }
                panel.Children.Remove(box);
            }
        }
        finally { window.Close(); }

        // Keep the Unicode input intact, independent of the machine's ANSI code page.
        static RtfDocument Document(string text) => new([new RtfRun(text, new())], default);
    }

    private static void Compare(VBRichTextBox box, string where, double? scroll)
    {
        using var expected = WholeText(box);
        var actual = box.Layout;
        actual.TextLines.Count.Should().Be(expected.TextLines.Count, where);
        var top = 0.0;
        for (var i = 0; i < expected.TextLines.Count; i++)
        {
            var wanted = expected.TextLines[i];
            var line = actual.TextLines[i];
            (line.FirstTextSourceIndex, line.Length, line.NewLineLength, line.Height, line.Top).Should()
                .Be((wanted.FirstTextSourceIndex, wanted.Length, wanted.NewLineLength, wanted.Height, top), where);
            line.TextRuns.Select(Look).Should().Equal(wanted.TextRuns.Select(Look), where);
            for (var x = 0; x < 12; x++)
            {
                var distance = x * box.Bounds.Width / 10;
                line.GetCharacterHitFromDistance(distance).Should().Be(wanted.GetCharacterHitFromDistance(distance), where);
            }
            top += wanted.Height;
        }
        for (var i = 0; i <= box.Document.Text.Length; i++)
            actual.HitTestTextPosition(i).Should().Be(expected.HitTestTextPosition(i), $"{where}, position {i}");
        if (scroll is { } fraction)
        {
            var origin = new Point(2, 2 - fraction * top);
            var pixels = Pixels(context => expected.Draw(context, origin));
            pixels.AsSpan().SequenceEqual(Pixels(context => actual.Draw(context, origin, 64))).Should().BeTrue(where);
        }
    }

    private static object Look(TextRun run)
    {
        var properties = run.Properties;
        return new
        {
            Type = run.GetType(), run.Length, Text = run.Text.ToString(), Font = properties?.Typeface.FontFamily.Name,
            properties?.Typeface.Style, properties?.Typeface.Weight, properties?.FontRenderingEmSize,
            Foreground = (properties?.ForegroundBrush as ISolidColorBrush)?.Color,
            Background = (properties?.BackgroundBrush as ISolidColorBrush)?.Color,
            Decorations = string.Join(",", properties?.TextDecorations?.Select(d => d.Location) ?? [])
        };
    }

    private static byte[] Pixels(Action<DrawingContext> draw)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(200, 64));
        using (var context = bitmap.CreateDrawingContext()) draw(context);
        var bytes = new byte[200 * 64 * 4];
        var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try { bitmap.CopyPixels(new PixelRect(0, 0, 200, 64), handle.AddrOfPinnedObject(), bytes.Length, 200 * 4); }
        finally { handle.Free(); }
        return bytes;
    }

    [AvaloniaFact]
    public void Redraw_navigation_scroll_and_edits_lay_out_only_the_changed_paragraphs()
    {
        const string row = "a line\r\n";
        var box = new VBRichTextBox();
        box.SetText(string.Concat(Enumerable.Repeat(row, 5000)));
        var window = new Window { Content = box, Width = 300, Height = 100 };
        try
        {
            window.Show();
            window.UpdateLayout();
            box.Focus();
            box.Select(box.Document.Text.Length, 0);
            var layout = box.Layout;
            RichTextBoxInputTests.Pixels(box);
            var before = layout.LayoutCount;
            RichTextBoxInputTests.Pixels(box);
            window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            window.KeyRelease(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
            box.Start.Should().Be(4999 * row.Length);
            box.Select(4900 * row.Length, 0);
            RichTextBoxInputTests.Pixels(box);
            layout.LayoutCount.Should().Be(before);

            box.Select(box.Document.Text.Length, 0);
            box.ReplaceSelection(RtfDocument.FromText(row), plain: true);
            layout.LayoutCount.Should().BeInRange(before + 1, before + 2);
            before = layout.LayoutCount;
            box.Select(4900 * row.Length + 1, row.Length);
            layout.LayoutCount.Should().Be(before + 2);
            box.Select(4910 * row.Length + 1, 2);
            layout.LayoutCount.Should().Be(before + 5);

            box.Select(0, 0);
            before = layout.LayoutCount;
            box.ReplaceSelection(RtfDocument.FromText("first\r\n"), plain: true);
            layout.LayoutCount.Should().BeInRange(before + 1, before + 2);

            // Of 501 paragraphs made again in order, only the first has lost its letters.
            for (var i = 1000; i <= 1500; i++) _ = layout.TextLines[i].TextRuns;
            before = layout.LayoutCount;
            _ = layout.TextLines[1001].TextRuns;
            layout.LayoutCount.Should().Be(before);
            _ = layout.TextLines[1000].TextRuns;
            layout.LayoutCount.Should().Be(before + 1);

            window.Content = null;
            window.UpdateLayout();
            before = layout.LayoutCount;
            window.Content = box;
            window.UpdateLayout();
            RichTextBoxInputTests.Pixels(box);
            layout.LayoutCount.Should().BeGreaterThan(before);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_click_and_GetLineFromChar_still_find_lines_outside_the_last_500()
    {
        const string row = "a line\r\n";
        var box = new VBRichTextBox();
        box.SetText(string.Concat(Enumerable.Repeat(row, 2000)));
        var window = new Window { Content = box, Width = 300, Height = 100 };
        try
        {
            window.SetRenderScaling(1.5);
            window.Show();
            window.UpdateLayout();
            box.Focus();
            // Even if the window has already painted its first lines, neither place is in the 500 now.
            var layout = box.Layout;
            for (var i = 200; i < 700; i++) _ = layout.TextLines[i].TextRuns;
            using var first = new TextLayout(row, new Typeface("MS Sans Serif"), 11, Brushes.Black);
            var point = new Point(first.HitTestTextPosition(3).X + 2, 5);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            box.Start.Should().Be(3);
            RichTextBoxMembers.TryCall(box, "GetLineFromChar", [new Vb6Value(1000 * row.Length + 1)], out var line).Should().BeTrue();
            line.Should().Be(new Vb6Value(1000L));
        }
        finally { window.Close(); }
    }

    private static SolidColorBrush BrushOf(int color) => new(Color.FromRgb((byte)color, (byte)(color >> 8), (byte)(color >> 16)));

    private static TextLayout WholeText(VBRichTextBox box)
    {
        var spans = new List<ValueSpan<TextRunProperties>>();
        var offset = 0;
        foreach (var run in box.Document.Runs)
        {
            var format = run.Format;
            var decorations = new TextDecorationCollection();
            if (format.Underline) decorations.AddRange(TextDecorations.Underline);
            if (format.StrikeThrough) decorations.AddRange(TextDecorations.Strikethrough);
            var color = format.Color;
            TextRunProperties Properties(bool selected) => new GenericTextRunProperties(
                new Typeface(string.IsNullOrWhiteSpace(format.FontName) ? FontFamily.Default : new FontFamily(format.FontName), format.Italic ? FontStyle.Italic : FontStyle.Normal,
                    format.Bold ? FontWeight.Bold : FontWeight.Normal),
                Math.Max(format.PointSize, 0.5) * 96 / 72, decorations,
                !box.IsEffectivelyEnabled ? VBColor.FromSystemColor(VbSystemColor.Graytext).ToBrush()
                    : selected ? Brushes.White : BrushOf(color),
                selected && box.IsEffectivelyEnabled ? Brushes.Black : format.Highlight is { } behind ? BrushOf(behind) : null);
            var end = offset + run.Text.Length;
            var selectedFrom = Math.Clamp(box.Start, offset, end);
            var selectedTo = Math.Clamp(box.Start + box.Length, selectedFrom, end);
            if (!box.IsFocused || box.TextLength == 0) selectedTo = selectedFrom = end;
            if (selectedFrom > offset) spans.Add(new(offset, selectedFrom - offset, Properties(false)));
            if (selectedTo > selectedFrom) spans.Add(new(selectedFrom, selectedTo - selectedFrom, Properties(true)));
            if (end > selectedTo) spans.Add(new(selectedTo, end - selectedTo, Properties(false)));
            offset = end;
        }
        return new TextLayout(box.Document.Text, new Typeface("MS Sans Serif"), 11, Brushes.Black,
            textWrapping: box.MultiLine ? TextWrapping.Wrap : TextWrapping.NoWrap,
            maxWidth: Math.Max(1, box.Bounds.Width - 4), textStyleOverrides: spans, textRunCache: null);
    }
}
