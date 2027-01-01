using System;
using System.Linq;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Controls;

public class TextBoxLayoutDrawingTests
{
    [AvaloniaFact]
    public void Selected_layout_matches_the_Avalonia_presenter()
    {
        var actual = new VBTextPresenter { MultiLine = true };
        var expected = new TextPresenter();
        foreach (var presenter in new[] { actual, expected })
        {
            presenter.ShowSelectionHighlight = true;
            // The stock HitTestTextRange throws for some of these ranges through Unicode clusters.
            // Compare selected glyphs here and exercise the background highlight on the box below.
            presenter.SelectionBrush = null;
            presenter.SelectionForegroundBrush = Brushes.White;
            presenter.Foreground = Brushes.Black;
            presenter.Background = Brushes.White;
            presenter.FontSize = 15;
            presenter.LineHeight = 19;
            presenter.LetterSpacing = 0.25;
            presenter.FontFeatures = new FontFeatureCollection { FontFeature.Parse("-liga") };
        }

        var leftClip = new Border { ClipToBounds = true, Child = actual };
        var rightClip = new Border { ClipToBounds = true, Child = expected };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("105,105"), Children = { leftClip, rightClip } };
        Grid.SetColumn(rightClip, 1);
        var window = new Window { Content = grid, Width = 210, Height = 180 };
        window.Show();
        try
        {
            // Include selection ends inside CR LF, accents, surrogate pairs, joined emoji and regional-indicator pairs.
            string[] pieces = ["ab AV fi ", "\r\n", "\n", "\r", "\t", "e\u0301", "\u0301", "👩🏽‍💻", "🇮🇪🇬🇧", " שָׁלוֹם ", new string('w', 30)];
            var random = new Random(9397);
            for (var sample = 0; sample < 200; sample++)
            {
                var text = string.Concat(Enumerable.Range(0, 12).Select(_ => pieces[random.Next(pieces.Length)]));
                actual.Text = text;
                // The normal presenter lays out the same text, after the TextBox's existing CR/LF coercion.
                expected.Text = actual.Text;
                actual.TextWrapping = expected.TextWrapping = sample % 2 == 0 ? TextWrapping.Wrap : TextWrapping.NoWrap;
                actual.TextAlignment = expected.TextAlignment = (sample / 2 % 3) switch
                {
                    0 => TextAlignment.Left,
                    1 => TextAlignment.Center,
                    _ => TextAlignment.Right
                };
                actual.FlowDirection = expected.FlowDirection = sample % 5 == 0 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

                for (var selection = 0; selection < 10; selection++)
                {
                    actual.SelectionStart = expected.SelectionStart = random.Next(text.Length + 1);
                    actual.SelectionEnd = expected.SelectionEnd = random.Next(text.Length + 1);
                    window.UpdateLayout();

                    var actualLayout = actual.TextLayout;
                    var expectedLayout = expected.TextLayout;
                    var where = $"text {sample}, selection {selection} ({actual.SelectionStart}, {actual.SelectionEnd})";
                    actualLayout.TextLines.Select(line => (line.FirstTextSourceIndex, line.Length, line.Height))
                        .Should().Equal(expectedLayout.TextLines.Select(line => (line.FirstTextSourceIndex, line.Length, line.Height)), where);
                    for (var i = 0; i <= text.Length; i++)
                        actualLayout.HitTestTextPosition(i).Should().Be(expectedLayout.HitTestTextPosition(i), $"{where}, position {i}");

                    if (selection == 9)
                    {
                        using var frame = window.CaptureRenderedFrame()!;
                        var left = Pixels(frame, new PixelRect(0, 0, 105, frame.PixelSize.Height));
                        var right = Pixels(frame, new PixelRect(105, 0, 105, frame.PixelSize.Height));
                        left.AsSpan().SequenceEqual(right).Should().BeTrue(where);
                    }
                }
            }
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData("Text")]
    [InlineData("Font")]
    [InlineData("Foreground")]
    [InlineData("SelectionForeground")]
    [InlineData("Width")]
    [InlineData("Alignment")]
    [InlineData("MultiLine")]
    [InlineData("PasswordChar")]
    [InlineData("RevealPassword")]
    public void A_changed_box_renders_like_a_fresh_box(string property)
    {
        using var actual = new DrawingBox();
        actual.ConfigureInitialState(property);
        actual.Show();
        var initial = actual.Render();
        var layout = actual.Presenter.TextLayout;

        actual.Change(property);
        var changed = actual.Render();
        actual.Presenter.TextLayout.Should().NotBeSameAs(layout);

        using var expected = new DrawingBox();
        expected.ConfigureInitialState(property);
        expected.Change(property);
        expected.Show();
        changed.AsSpan().SequenceEqual(expected.Render()).Should().BeTrue(property);
        changed.AsSpan().SequenceEqual(initial).Should().BeFalse(property);
    }

    [AvaloniaTheory]
    [InlineData("made")]
    [InlineData("moved")]
    [InlineData("cleared")]
    [InlineData("focus lost")]
    public void The_final_selection_renders_like_a_fresh_box(string change)
    {
        using var actual = new DrawingBox();
        if (change != "made")
            actual.Select(1, 4);
        actual.Show();
        var initial = actual.Render();

        actual.ChangeSelection(change);
        var changed = actual.Render();

        using var expected = new DrawingBox();
        if (change != "focus lost")
            expected.ChangeSelection(change);
        expected.Show(focusEditor: change != "focus lost");
        changed.AsSpan().SequenceEqual(expected.Render()).Should().BeTrue(change);
        changed.AsSpan().SequenceEqual(initial).Should().BeFalse(change);
    }

    [AvaloniaFact]
    public void New_font_features_reach_both_colours_of_an_existing_selection()
    {
        using var box = new DrawingBox();
        box.Select(1, 4);
        box.Show();
        box.Render();

        var features = new FontFeatureCollection { FontFeature.Parse("-kern") };
        box.Presenter.FontFeatures = features;
        box.Render();

        var runs = box.Presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns).OfType<ShapedTextRun>().ToArray();
        runs.Should().Contain(run => run.Properties.ForegroundBrush == Brushes.White);
        runs.Select(run => run.Properties.FontFeatures).Should().OnlyContain(value => value == features);
    }

    private static byte[] Pixels(Bitmap frame, PixelRect region)
    {
        var stride = region.Width * 4;
        var pixels = new byte[stride * region.Height];
        var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { frame.CopyPixels(region, pin.AddrOfPinnedObject(), pixels.Length, stride); }
        finally { pin.Free(); }
        return pixels;
    }

    private sealed class DrawingBox : IDisposable
    {
        private readonly VBTextBox editor = new()
        {
            Width = 180,
            CaretBrush = Brushes.Transparent,
            SelectionBrush = Brushes.DarkBlue,
            SelectionForegroundBrush = Brushes.White,
            ClearSelectionOnLostFocus = false,
        };
        private readonly Button other = new() { Width = 40, Height = 18 };
        private readonly Window window;

        public DrawingBox()
        {
            editor.ApplyLayout(true, 0);
            editor.Text = "AV abc lorem ipsum dolor sit amet sem.\r\nThe next line.";
            window = new Window { Content = new StackPanel { Children = { editor, other } }, Width = 210, Height = 170 };
            window.SetRenderScaling(1.5);
        }

        public void Show(bool focusEditor = true)
        {
            window.Show();
            editor.Focus();
            if (!focusEditor)
                other.Focus();
        }

        public VBTextPresenter Presenter => editor.GetVisualDescendants().OfType<VBTextPresenter>().Single();

        public void Select(int start, int end)
        {
            editor.SelectionStart = start;
            editor.SelectionEnd = end;
        }

        public void ConfigureInitialState(string property)
        {
            if (property is "PasswordChar" or "RevealPassword")
            {
                editor.ApplyLayout(false, 0);
                editor.Text = "secret";
            }
            if (property == "RevealPassword")
                editor.PasswordChar = '*';
            Select(1, 5);
        }

        public void Change(string property)
        {
            switch (property)
            {
                case "Text":
                    editor.Text = "changed text";
                    Select(1, 5);
                    break;
                case "Font":
                    editor.FontSize = 19;
                    editor.FontWeight = FontWeight.Bold;
                    break;
                case "Foreground":
                    editor.Foreground = Brushes.Red;
                    break;
                case "SelectionForeground":
                    editor.SelectionForegroundBrush = Brushes.Yellow;
                    break;
                case "Width":
                    editor.Width = 110;
                    break;
                case "Alignment":
                    editor.TextAlignment = TextAlignment.Right;
                    break;
                case "MultiLine":
                    editor.ApplyLayout(false, 0);
                    break;
                case "PasswordChar":
                    editor.PasswordChar = '*';
                    break;
                case "RevealPassword":
                    editor.RevealPassword = true;
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(property));
            }
        }

        public void ChangeSelection(string change)
        {
            switch (change)
            {
                case "made": Select(1, 4); break;
                case "moved": Select(4, 7); break;
                case "cleared": editor.CaretIndex = 4; break;
                case "focus lost": Select(1, 4); other.Focus(); break;
                default: throw new ArgumentOutOfRangeException(nameof(change));
            }
        }

        public byte[] Render()
        {
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame()!;
            return Pixels(frame, new PixelRect(0, 0, frame.PixelSize.Width, 120));
        }

        public void Dispose() => window.Close();
    }
}
