using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Controls;

public class TextBoxLineBreakTests
{
    // The mixed string and line counts measured in a-textboxs-multiline-and-scrollbars.md (#1340, #7918).
    [AvaloniaTheory]
    [InlineData(false, 1)]
    [InlineData(true, 2)]
    public void Only_CR_LF_in_a_MultiLine_box_starts_a_new_line(bool multiLine, int lines)
    {
        const string text = "a\r\nb\nc\rd";
        using var box = new ShownBox(text, multiLine);
        var layout = box.Presenter.TextLayout;
        layout.TextLines.Count.Should().Be(lines);
        var (a, b, c, d) = (layout.HitTestTextPosition(0), layout.HitTestTextPosition(3),
            layout.HitTestTextPosition(5), layout.HitTestTextPosition(7));
        c.Y.Should().Be(b.Y);
        d.Y.Should().Be(b.Y);
        (b.Y > a.Y).Should().Be(multiLine);

        box.Editor.Text.Should().Be(text);
        box.Editor.CaretIndex = 5;
        var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        box.Editor.RaiseEvent(request);
        request.Client.Should().NotBeNull();
        request.Client!.SetPreeditText("x", 1);
        box.Window.UpdateLayout();
        box.Presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns).OfType<ShapedTextRun>()
            .Should().Contain(run => run.Properties.TextDecorations == TextDecorations.Underline);
        box.Editor.Text.Should().Be(text);
        request.Client.SetPreeditText(null);

        TextBoxMembers.TrySet(box.Editor, "SelStart", new Vb6Value(4)).Should().BeTrue();
        TextBoxMembers.TrySet(box.Editor, "SelLength", new Vb6Value(4)).Should().BeTrue();
        box.Selection.Should().Be((4, 4));
        TextBoxMembers.TryGet(box.Editor, "SelText", out var selected).Should().BeTrue();
        selected.Value.Should().Be("\nc\rd");
    }

    // #7918 changes the visual lines, with the original offsets still used by the key and pointer routes.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Keys_and_pointer_use_the_original_offsets_across_a_tab_and_lone_breaks(bool multiLine)
    {
        const string text = "a\tb\rc\nd";
        using var box = new ShownBox(text, multiLine);
        box.Editor.CaretIndex = text.Length;
        box.Press(Key.Home);
        box.Selection.Should().Be((0, 0));

        for (var length = 1; length <= text.Length; length++)
        {
            box.Press(Key.Right, RawInputModifiers.Shift);
            box.Selection.Should().Be((0, length));
            box.Editor.SelectedText.Should().Be(text[..length]);
        }

        box.Press(Key.Left, RawInputModifiers.Shift);
        box.Selection.Should().Be((0, text.Length - 1));
        box.Press(Key.End);
        box.Selection.Should().Be((text.Length, 0));

        var y = box.Presenter.TextLayout.TextLines[0].Height / 2;
        var start = box.Presenter.TranslatePoint(new Point(0.1, y), box.Window)!.Value;
        var end = start.WithX(start.X + 150);
        box.Window.MouseDown(end, MouseButton.Left);
        box.Window.MouseUp(end, MouseButton.Left);
        box.Selection.Should().Be((text.Length, 0), "a click beyond the last letter on the first row reaches the end");

        box.Window.MouseDown(start, MouseButton.Left);
        box.Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
        box.Window.MouseUp(end, MouseButton.Left);
        box.Editor.SelectedText.Should().Be(text);

        box.Window.KeyTextInput("X");
        Dispatcher.UIThread.RunJobs();
        box.Editor.Text.Should().Be("X");
        box.Selection.Should().Be((1, 0));
    }

    private sealed class ShownBox : IDisposable
    {
        public VBTextBox Editor { get; } = new();
        public Window Window { get; }
        public TextPresenter Presenter => Editor.GetVisualDescendants().OfType<TextPresenter>().Single();

        public ShownBox(string text, bool multiLine)
        {
            Editor.ApplyLayout(multiLine, 0);
            Editor.Text = text;
            Window = new Window { Content = Editor, Width = 300, Height = 120 };
            Window.SetRenderScaling(1.5);
            Window.Show();
            Editor.Focus();
            Dispatcher.UIThread.RunJobs();
            using var frame = Window.CaptureRenderedFrame();
            frame.Should().NotBeNull();
        }

        public (int Start, int Length) Selection
        {
            get
            {
                TextBoxMembers.TryGet(Editor, "SelStart", out var start).Should().BeTrue();
                TextBoxMembers.TryGet(Editor, "SelLength", out var length).Should().BeTrue();
                return (Convert.ToInt32(start.Value), Convert.ToInt32(length.Value));
            }
        }

        public void Press(Key key, RawInputModifiers modifiers = default)
        {
            Window.KeyPress(key, modifiers, PhysicalKey.None, null);
            Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
            Dispatcher.UIThread.RunJobs();
        }

        public void Dispose() => Window.Close();
    }
}
