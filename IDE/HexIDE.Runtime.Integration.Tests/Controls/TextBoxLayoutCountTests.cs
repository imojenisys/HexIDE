using System;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Controls;

public class TextBoxLayoutCountTests
{
    [AvaloniaTheory]
    [InlineData(Key.Left)]
    [InlineData(Key.Right)]
    [InlineData(Key.Up)]
    [InlineData(Key.Down)]
    [InlineData(Key.Home)]
    [InlineData(Key.End)]
    public void Moving_the_caret_does_not_lay_out_the_text(Key key)
    {
        using var box = new LongTextBox(2000);
        var end = box.Editor.Text!.Length;
        var origin = key is Key.Right or Key.Down or Key.End ? end - 6 : end;
        if (key == Key.Down)
            origin -= "line 2000 abc\r\n".Length;
        box.Editor.CaretIndex = origin;
        box.Flush();
        var before = box.Presenter.LayoutCount;

        box.Press(key);

        box.Editor.CaretIndex.Should().NotBe(origin);
        box.Editor.SelectionStart.Should().Be(box.Editor.SelectionEnd);
        (box.Presenter.LayoutCount - before).Should().Be(0);
    }

    [AvaloniaFact]
    public void Typing_a_letter_lays_out_the_text_once()
    {
        using var box = new LongTextBox(2000);
        var text = box.Editor.Text;
        var before = box.Presenter.LayoutCount;

        box.Window.KeyTextInput("x");
        box.Flush();

        box.Editor.Text.Should().Be(text + "x");
        (box.Presenter.LayoutCount - before).Should().Be(1);
    }

    [AvaloniaFact]
    public void Extending_a_selection_with_an_arrow_lays_out_the_text_once()
    {
        using var box = new LongTextBox(2000);
        var before = box.Presenter.LayoutCount;

        box.Press(Key.Left, RawInputModifiers.Shift);

        box.Editor.SelectedText.Should().Be("c");
        (box.Presenter.LayoutCount - before).Should().Be(1);
    }

    [AvaloniaFact]
    public void Clicking_to_move_the_caret_does_not_lay_out_the_text()
    {
        using var box = new LongTextBox(2000);
        var index = box.Editor.Text!.Length - 2;
        var point = box.AtCharacter(index);
        var before = box.Presenter.LayoutCount;

        box.Window.MouseDown(point, MouseButton.Left);
        box.Window.MouseUp(point, MouseButton.Left);
        box.Flush();

        box.Editor.CaretIndex.Should().Be(index);
        (box.Presenter.LayoutCount - before).Should().Be(0);
    }

    [AvaloniaFact]
    public void A_drag_step_lays_out_the_text_once()
    {
        using var box = new LongTextBox(2000);
        var end = box.Editor.Text!.Length;
        var start = box.AtCharacter(end - 5);
        var finish = box.AtCharacter(end - 2);
        box.Window.MouseDown(start, MouseButton.Left);
        box.Flush();
        var before = box.Presenter.LayoutCount;

        box.Window.MouseMove(finish, RawInputModifiers.LeftMouseButton);
        box.Flush();
        var layouts = box.Presenter.LayoutCount - before;
        box.Window.MouseUp(finish, MouseButton.Left);

        box.Editor.SelectedText.Should().Be("0 a");
        layouts.Should().Be(1);
    }

    [AvaloniaFact]
    public void Writing_SelText_lays_out_the_text_at_most_twice()
    {
        using var box = new LongTextBox(2000);
        box.SelectLastThree();
        var text = box.Editor.Text!;
        var before = box.Presenter.LayoutCount;

        TextBoxMembers.TrySet(box.Editor, "SelText", new Vb6Value("x")).Should().BeTrue();
        box.Flush();

        box.Editor.Text.Should().Be(text[..^3] + "x");
        (box.Presenter.LayoutCount - before).Should().BeInRange(1, 2);
    }

    [AvaloniaFact]
    public void Writing_SelStart_without_a_selection_does_not_lay_out_the_text()
    {
        using var box = new LongTextBox(2000);
        var before = box.Presenter.LayoutCount;

        TextBoxMembers.TrySet(box.Editor, "SelStart", new Vb6Value(5)).Should().BeTrue();
        box.Flush();

        box.Editor.CaretIndex.Should().Be(5);
        (box.Presenter.LayoutCount - before).Should().Be(0);
    }

    private sealed class LongTextBox : IDisposable
    {
        public VBTextBox Editor { get; } = new() { SelectionForegroundBrush = Brushes.White };
        public Window Window { get; }
        public VBTextPresenter Presenter { get; }

        public LongTextBox(int lines)
        {
            Editor.ApplyLayout(true, 2);
            Editor.Text = string.Join("\r\n", Enumerable.Range(1, lines)
                .Select(i => "line " + i.ToString(CultureInfo.InvariantCulture) + " abc"));
            Window = new Window { Content = Editor, Width = 300, Height = 120 };
            Window.SetRenderScaling(1.5);
            Window.Show();
            Editor.Focus();
            Presenter = Editor.GetVisualDescendants().OfType<VBTextPresenter>().Single();
            Editor.CaretIndex = Editor.Text.Length;
            Flush();
        }

        public void Press(Key key, RawInputModifiers modifiers = default)
        {
            Window.KeyPress(key, modifiers, PhysicalKey.None, null);
            Window.KeyRelease(key, modifiers, PhysicalKey.None, null);
            Flush();
        }

        public Point AtCharacter(int index)
        {
            var rect = Presenter.TextLayout.HitTestTextPosition(index);
            return Presenter.TranslatePoint(new Point(rect.X + 0.1, rect.Center.Y), Window)!.Value;
        }

        public void SelectLastThree()
        {
            Editor.SelectionStart = Editor.Text!.Length - 3;
            Editor.SelectionEnd = Editor.Text.Length;
            Flush();
        }

        public void Flush()
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void Dispose() => Window.Close();
    }
}
