using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9272, Report table and supervisor comment, VB6 SP6 native and p-code. Use the existing 18-DIP
// text-only row and header from #9271, with 3-D bordered client edges (3 DIPs per side, #2730).
// #9308/#9316 correct the text-only row and header to 14 and 17 DIPs.
public class ListViewScrollingTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private sealed class Recorder(VBListView list) : Decorator, IModuleExecutionRoot
    {
        public List<(string Event, string? First, string? Selected)> Calls { get; } = [];
        public string? ClickedColumn { get; private set; }
        public List<int> KeyCodes { get; } = [];

        public void ExecuteSub(string name, IReadOnlyList<Vb6Value>? args = null)
        {
            // GotFocus and LostFocus are FocusOfLibraryControlsTests' (#8035).
            if (!name.EndsWith("Focus")) Calls.Add((name, First(list)?.Caption, list.SelectedItem?.Caption));
            if (name == "ListView1_ColumnClick" && args?[0].Value is ListViewColumn column)
                ClickedColumn = column.Text;
            if (name is "ListView1_KeyDown" or "ListView1_KeyUp")
                KeyCodes.Add(Convert.ToInt32(args![0].Value));
        }
    }

    private static async Task<VBListView> Report(int count, int rows = 5, bool header = true, int remainder = 9)
    {
        var list = new VBListView { Width = 300, Height = 6 + rows * 14 + (header ? 17 : 0) + remainder };
        list.LoadView(3);
        VBProps.SetName(list, "ListView1");
        if (header)
            await AddColumn(list);
        for (var i = 1; i <= count; i++)
            await Add(list, $"Row {i:000}");
        return list;
    }

    private static Task<Vb6Value?> AddColumn(VBListView list) =>
        list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name"), new(4050)]);

    private static async Task<ListViewItem> Add(VBListView list, string text, Vb6Value? at = null) =>
        (ListViewItem)(await list.Items.CallAsync("Add", [at ?? Vb6Value.Missing, Vb6Value.Missing, new(text)]))!.Value.Value!;

    private static ListViewItem? First(VBListView list) => list.CallMember("GetFirstVisible", []).Value as ListViewItem;

    private static async Task<bool> Ensure(ListViewItem item) => (bool)(await item.CallAsync("EnsureVisible", []))!.Value.Value!;

    private static ScrollBar Bar(VBListView list, Orientation orientation = Orientation.Vertical) =>
        list.GetVisualChildren().OfType<ScrollBar>().Single(bar => bar.Orientation == orientation);

    private static Window Open(Control content, double scaling = 1)
    {
        var window = new Window { Content = content, Width = 380, Height = 300 };
        window.SetRenderScaling(scaling);
        window.Show();
        return window;
    }

    private static void Click(Window window, Point point)
    {
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
    }

    private static void KeyStroke(Window window, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Right_bar_appears_at_one_more_than_the_whole_row_count(bool header)
    {
        var list = await Report(5, header: header);
        var window = Open(list);
        try
        {
            list.GetVisualChildren().OfType<ScrollBar>().Should().NotContain(bar => bar.IsVisible);
            First(list).Should().BeSameAs(list.Items.Entries[0]);
            var selected = list.SelectedItem;
            var sixth = await Add(list, "Row 006");
            window.UpdateLayout();
            var bar = Bar(list);
            bar.IsVisible.Should().BeTrue();
            bar.Bounds.Should().Be(new Rect(280, 3, 17, list.Height - 6));
            bar.Maximum.Should().Be(1);
            bar.ViewportSize.Should().Be(5);
            First(list).Should().BeSameAs(selected);
            list.SelectedItem.Should().BeSameAs(selected);

            (await Ensure(sixth)).Should().BeTrue();
            First(list).Should().BeSameAs(list.Items.Entries[1]);
            list.SelectedItem.Should().BeSameAs(selected);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task EnsureVisible_moves_minimally_and_keeps_selection_even_while_hidden()
    {
        var list = await Report(12);
        list.IsVisible = false;
        var items = list.Items.Entries;
        (await Ensure(items[4])).Should().BeTrue();
        First(list).Should().BeSameAs(items[0]);
        (await Ensure(items[5])).Should().BeTrue();
        First(list).Should().BeSameAs(items[1]);
        (await Ensure(items[10])).Should().BeTrue();
        First(list).Should().BeSameAs(items[6]);
        (await Ensure(items[8])).Should().BeTrue();
        First(list).Should().BeSameAs(items[6]);
        (await Ensure(items[3])).Should().BeTrue();
        First(list).Should().BeSameAs(items[3]);
        list.SelectedItem.Should().BeSameAs(items[0]);
    }

    [AvaloniaFact]
    public async Task EnsureVisible_on_a_held_item_uses_the_still_pending_order()
    {
        var list = await Report(0, rows: 2);
        list.TrySetProperty("Sorted", new(true));
        var selected = await Add(list, "d");
        await Add(list, "b");
        await Add(list, "a");
        var held = await Add(list, "c");
        (await Ensure(held)).Should().BeTrue();
        list.Items.Entries.Select(item => item.Caption).Should().Equal("d", "b", "a", "c");
        First(list)!.Caption.Should().Be("a");
        list.SelectedItem.Should().BeSameAs(selected);
        list.CallMember("Refresh", []);
        First(list).Should().BeSameAs(held);
        list.SelectedItem.Should().BeSameAs(selected);
    }

    [AvaloniaTheory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(3, 2, 2)]
    [InlineData(5, 3, 4)]
    public async Task Wheel_and_PageDown_limit_the_step_by_whole_rows(int rows, int wheel, int page)
    {
        var list = await Report(20, rows);
        var window = Open(list);
        var point = list.TranslatePoint(new Point(8, 25), window)!.Value;
        try
        {
            list.Focus().Should().BeTrue();
            window.MouseWheel(point, new Vector(0, -1));
            First(list).Should().BeSameAs(list.Items.Entries[wheel]);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[0]);
            window.MouseWheel(point, new Vector(0, 1));
            First(list).Should().BeSameAs(list.Items.Entries[0]);
            // A touchpad sends the same notch in small pieces.
            for (var i = 0; i < 10; i++)
                window.MouseWheel(point, new Vector(0, -0.1));
            First(list).Should().BeSameAs(list.Items.Entries[wheel]);
            window.MouseWheel(point, new Vector(0, 1));

            KeyStroke(window, Key.PageDown);
            var firstPage = rows == 1 ? 1 : rows - 1;
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[firstPage]);
            First(list).Should().BeSameAs(list.Items.Entries[rows == 1 ? 1 : 0]);
            KeyStroke(window, Key.PageDown);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[firstPage + page]);
            First(list).Should().BeSameAs(list.Items.Entries[(rows == 1 ? 1 : 0) + page]);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Key.Down, 8, 9, 4, 10, 6, true)]
    [InlineData(Key.Up, 8, 2, 4, 1, 1, true)]
    [InlineData(Key.Home, 8, 9, 4, 0, 0, true)]
    [InlineData(Key.End, 8, 2, 4, 11, 7, true)]
    [InlineData(Key.PageDown, 8, 2, 4, 8, 4, true)]
    [InlineData(Key.PageDown, 8, 8, 4, 11, 7, true)]
    [InlineData(Key.PageUp, 8, 10, 4, 4, 4, true)]
    [InlineData(Key.PageUp, 8, 4, 4, 0, 0, true)]
    [InlineData(Key.Down, 11, 11, 7, 11, 7, false)]
    [InlineData(Key.PageDown, 11, 11, 7, 11, 7, true)]
    public async Task Report_keys_select_raise_ItemClick_then_scroll_before_KeyUp(Key key, int show, int select,
        int before, int selected, int after, bool itemClick)
    {
        var list = await Report(12);
        var rows = list.Items.Entries;
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder);
        try
        {
            await Ensure(rows[show]);
            list.TrySetProperty("SelectedItem", new(rows[select]));
            list.Focus().Should().BeTrue();
            KeyStroke(window, key);

            var calls = new List<(string Event, string? First, string? Selected)>
            {
                ("ListView1_KeyDown", rows[before].Caption, rows[select].Caption),
            };
            if (itemClick)
                calls.Add(("ListView1_ItemClick", rows[before].Caption, rows[selected].Caption));
            calls.Add(("ListView1_KeyUp", rows[after].Caption, rows[selected].Caption));
            recorder.Calls.Should().Equal(calls);
            First(list).Should().BeSameAs(rows[after]);
            list.SelectedItem.Should().BeSameAs(rows[selected]);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Bar_arrows_and_track_take_pointer_input_without_ListView_mouse_events(double scaling)
    {
        var list = await Report(40);
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder, scaling);
        try
        {
            var bar = Bar(list);
            bar.Bounds.Width.Should().Be(17);
            void Press(string part)
            {
                window.UpdateLayout();
                var button = bar.GetVisualDescendants().OfType<RepeatButton>().Single(b => b.Name == part);
                Click(window, button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value);
            }

            Press("PART_LineDownButton");
            First(list).Should().BeSameAs(list.Items.Entries[1]);
            Press("PART_PageDownButton");
            First(list).Should().BeSameAs(list.Items.Entries[6]);
            Press("PART_LineUpButton");
            First(list).Should().BeSameAs(list.Items.Entries[5]);
            Press("PART_PageUpButton");
            First(list).Should().BeSameAs(list.Items.Entries[0]);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[0]);
            recorder.Calls.Where(call => call.Event is "ListView1_MouseDown" or "ListView1_MouseUp" or "ListView1_Click"
                or "ListView1_ItemClick" or "ListView1_ColumnClick").Should().BeEmpty();
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Pointer_hits_the_fixed_header_the_scrolled_row_and_the_cut_row(double scaling)
    {
        var list = await Report(12);
        list.TrySetProperty("FullRowSelect", new(true));
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder, scaling);
        try
        {
            var rows = list.Items.Entries;
            await Ensure(rows[7]);
            Click(window, list.TranslatePoint(new Point(200, 10), window)!.Value);
            recorder.Calls.Should().Contain(("ListView1_ColumnClick", rows[3].Caption, rows[0].Caption));
            Click(window, list.TranslatePoint(new Point(200, 30), window)!.Value);
            list.SelectedItem.Should().BeSameAs(rows[3]);
            Click(window, list.TranslatePoint(new Point(200, 94), window)!.Value);
            list.SelectedItem.Should().BeSameAs(rows[8]);
            First(list).Should().BeSameAs(rows[3]);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Selection_and_model_changes_keep_the_numeric_position_until_it_must_clamp()
    {
        var list = await Report(12);
        var rows = list.Items.Entries;
        var first = rows[3];
        await Ensure(rows[7]);
        list.TrySetProperty("SelectedItem", new(rows[11]));
        rows[10].TrySetProperty("Selected", new(true));
        rows[9].TrySetProperty("Checked", new(true));
        rows[8].TrySetProperty("Text", new("Renamed row"));
        list.CallMember("FindItem", [new("Row 012")]).Value.Should().BeSameAs(rows[11]);
        list.CallMember("Refresh", []);
        First(list).Should().BeSameAs(first);
        list.TrySetProperty("Sorted", new(true));
        First(list)!.Caption.Should().Be("Row 003");
        var beforeInsertion = rows[2];
        await Add(list, "New first", new(1));
        First(list).Should().BeSameAs(beforeInsertion);
        await list.Items.CallAsync("Remove", [new(1)]);
        First(list)!.Caption.Should().Be("Row 003");
        await Add(list, "Last");
        First(list)!.Caption.Should().Be("Row 003");

        await Ensure(rows[^1]);
        await list.Items.CallAsync("Remove", [new(rows.Count)]);
        First(list).Should().BeSameAs(rows[^5]);
        list.SelectedItem.Should().BeSameAs(rows.Single(item => item.Caption == "Row 011"));
    }

    [AvaloniaFact]
    public async Task Resize_and_header_removal_clamp_and_ChangeView_and_Clear_reset()
    {
        var list = await Report(12);
        var window = Open(list);
        try
        {
            var rows = list.Items.Entries;
            await Ensure(rows[^1]);
            First(list).Should().BeSameAs(rows[^5]);
            AttachedProperties.SetFont(list, new VBFont("Arial", 18));
            window.UpdateLayout();
            First(list).Should().BeSameAs(rows[^5]);
            await Ensure(rows[^1]);
            Bar(list).ViewportSize.Should().BeLessThan(5);
            AttachedProperties.SetFont(list, VBFont.Default);
            window.UpdateLayout();
            First(list).Should().BeSameAs(rows[^5]);

            list.Height += 14;
            window.UpdateLayout();
            First(list).Should().BeSameAs(rows[^6]);
            list.TrySetProperty("HideColumnHeaders", new(true));
            First(list).Should().BeSameAs(rows[^7]);
            list.TrySetProperty("HideColumnHeaders", new(false));
            await Ensure(rows[^1]);
            await list.Columns.CallAsync("Clear", []);
            window.UpdateLayout();
            First(list).Should().BeSameAs(rows[^7]);
            list.TrySetProperty("View", new(2L));
            list.TrySetProperty("View", new(3L));
            First(list).Should().BeSameAs(rows[0]);

            await Ensure(rows[^1]);
            await list.Items.CallAsync("Clear", []);
            First(list).Should().BeNull();
            await Add(list, "New first");
            window.UpdateLayout();
            First(list).Should().BeSameAs(rows[0]);
            Bar(list).IsVisible.Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task StartLabelEdit_brings_the_selected_item_to_the_last_whole_row()
    {
        var list = await Report(12);
        var window = Open(list);
        try
        {
            var item = list.Items.Entries[^1];
            list.Focus().Should().BeTrue();
            list.TrySetProperty("SelectedItem", new(item));
            await list.CallAsync("StartLabelEdit", []);
            window.UpdateLayout();
            First(list).Should().BeSameAs(list.Items.Entries[^5]);
            var editor = list.GetVisualDescendants().OfType<TextBox>().Should().ContainSingle().Which;
            editor.Text.Should().Be(item.Caption);
            editor.TranslatePoint(default, list)!.Value.Y.Should().Be(77);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task No_whole_rows_and_an_empty_list_are_safe_to_arrange_and_render(int height)
    {
        var list = await Report(2, header: false);
        list.Height = height;
        var window = Open(list);
        try
        {
            await Ensure(list.Items.Entries[1]);
            First(list).Should().BeSameAs(list.Items.Entries[1]);
            window.UpdateLayout();
            using var before = window.CaptureRenderedFrame();
            before.Should().NotBeNull();
            await list.Items.CallAsync("Remove", [new(2)]);
            await list.Items.CallAsync("Remove", [new(1)]);
            window.UpdateLayout();
            using var after = window.CaptureRenderedFrame();
            after.Should().NotBeNull();
            First(list).Should().BeNull();
            Bar(list).IsVisible.Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Overflowing_Report_renders_twice_without_invalidating_layout()
    {
        var list = await Report(20);
        var window = Open(list);
        try
        {
            for (var i = 0; i < 2; i++)
            {
                list.InvalidateVisual();
                using var frame = window.CaptureRenderedFrame();
                frame.Should().NotBeNull();
                list.IsMeasureValid.Should().BeTrue();
                list.IsArrangeValid.Should().BeTrue();
                var bar = Bar(list);
                bar.IsVisible.Should().BeTrue();
                bar.Bounds.Should().Be(new Rect(280, 3, 17, list.Height - 6));
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Drawn_bar_is_visible_and_row_90_renders_in_the_same_place_as_row_1()
    {
        var list = await Report(100);
        list.TrySetProperty("FullRowSelect", new(true));
        list.TrySetProperty("HideSelection", new(false));
        list.TrySetProperty("GridLines", new(true));
        var rows = list.Items.Entries;
        rows[0].TrySetProperty("Text", new("Matching label"));
        rows[89].TrySetProperty("Text", new("Matching label"));
        var window = Open(list);
        try
        {
            using var start = window.CaptureRenderedFrame();
            await Ensure(rows[93]);
            list.TrySetProperty("SelectedItem", new(rows[89]));
            using var scrolled = window.CaptureRenderedFrame();
            First(list).Should().BeSameAs(rows[89]);
            var origin = list.TranslatePoint(default, window)!.Value;
            PixelAt(start!, origin + new Point(288, 10)).Should().NotBe(PixelAt(start!, origin + new Point(299, 10)));
            for (var y = 3; y < 34; y++)
                for (var x = 3; x < 280; x++)
                    PixelAt(scrolled!, origin + new Point(x, y)).Should().Be(PixelAt(start!, origin + new Point(x, y)));
        }
        finally { window.Close(); }
    }

    private static uint PixelAt(WriteableBitmap bitmap, Point point)
    {
        using var buffer = bitmap.Lock();
        return (uint)System.Runtime.InteropServices.Marshal.ReadInt32(buffer.Address, (int)point.Y * buffer.RowBytes + (int)point.X * 4);
    }

    // The last item of a line stood outside when the names were long.
    [AvaloniaFact]
    public async Task Small_icon_puts_only_as_many_items_in_a_line_as_fit()
    {
        var list = await Report(0, header: false);
        list.Width = 302;
        for (var i = 1; i <= 6; i++)
            await Add(list, $"A name of some length {i}");
        list.TrySetProperty("View", new(1L));
        list.TrySetProperty("SmallIcons", new((Control)ToolbarImageListTests.Images()));
        var window = Open(list);
        try
        {
            var first = list.GetItemLabelBounds(0);
            for (var i = 1; i < 6; i++)
                list.GetItemLabelBounds(i).Right.Should().BeLessThanOrEqualTo(302);
            Enumerable.Range(1, 5).Should().Contain(i => list.GetItemLabelBounds(i).Top > first.Top);
        }
        finally { window.Close(); }
    }

    // docs/vb6-fidelity-oracle/how-a-listview-scrolls-its-bars-the-keys-the-wheel-and-ensurevisible.md
    // Report has a two-pixel tolerance. The bottom bar can make the right one necessary.
    [AvaloniaTheory]
    [InlineData(296, false)]
    [InlineData(297, true)]
    public async Task Report_overflow_couples_the_two_bars(int width, bool overflow)
    {
        var list = await Report(5, header: true, remainder: 3);
        list.TrySetProperty("HideColumnHeaders", new(true));
        list.Height -= 17;
        list.Columns.Entries[0].TrySetProperty("Width", new(width * 15));
        var window = Open(list);
        try
        {
            var bottom = list.GetVisualChildren().OfType<ScrollBar>().SingleOrDefault(bar => bar.Orientation == Orientation.Horizontal);
            (bottom?.IsVisible == true).Should().Be(overflow);
            Bar(list).IsVisible.Should().Be(overflow);
            if (overflow)
            {
                bottom!.Bounds.Should().Be(new Rect(3, 59, 277, 17));
                Bar(list).Bounds.Should().Be(new Rect(280, 3, 17, 56));
                bottom.Maximum.Should().Be(20);
                Bar(list).ViewportSize.Should().Be(4);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Report_horizontal_steps_move_headers_and_keep_selection(double scaling)
    {
        var list = await Report(20);
        list.Columns.Entries[0].TrySetProperty("Width", new(1500));
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Second"), new(7500)]);
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder, scaling);
        try
        {
            var first = list.Items.Entries[0];
            var label = list.GetItemLabelBounds(0);
            var bar = Bar(list, Orientation.Horizontal);
            bar.IsVisible.Should().BeTrue();
            PressBar(window, bar, "PART_LineDownButton");
            bar.Value.Should().Be(6);
            list.GetItemLabelBounds(0).X.Should().Be(label.X - 6);
            recorder.Calls.Should().BeEmpty();
            Click(window, list.TranslatePoint(new Point(100, 10), window)!.Value);
            recorder.ClickedColumn.Should().Be("Second");
            recorder.Calls.Clear();

            list.Focus().Should().BeTrue();
            KeyStroke(window, Key.Right);
            bar.Value.Should().Be(12);
            KeyStroke(window, Key.Left);
            bar.Value.Should().Be(6);
            recorder.KeyCodes.Should().Equal(39, 39, 37, 37);
            recorder.Calls.Should().Equal(
                ("ListView1_KeyDown", first.Caption, first.Caption), ("ListView1_ItemClick", first.Caption, first.Caption),
                ("ListView1_KeyUp", first.Caption, first.Caption), ("ListView1_KeyDown", first.Caption, first.Caption),
                ("ListView1_ItemClick", first.Caption, first.Caption), ("ListView1_KeyUp", first.Caption, first.Caption));
            await list.CallAsync("StartLabelEdit", []);
            window.UpdateLayout();
            var editor = list.GetVisualDescendants().OfType<TextBox>().Should().ContainSingle().Which;
            var editorLeft = editor.TranslatePoint(default, list)!.Value.X;
            editorLeft.Should().BeApproximately(list.GetItemLabelBounds(0).X, 0.5 / scaling);
            editor.Clip!.Bounds.Left.Should().BeApproximately(3 - editorLeft, .001);
            KeyStroke(window, Key.Escape);
            list.GetVisualDescendants().OfType<TextBox>().Should().BeEmpty();
            using var afterEditing = window.CaptureRenderedFrame();
            afterEditing.Should().NotBeNull();

            recorder.Calls.Clear();
            PressBar(window, bar, "PART_PageDownButton");
            bar.Value.Should().Be(283);
            recorder.Calls.Should().BeEmpty();
            await Ensure(list.Items.Entries[^1]);
            bar.Value.Should().Be(283);
            list.SelectedItem.Should().BeSameAs(first);

            list.Columns.Entries[1].TrySetProperty("Width", new(3000));
            window.UpdateLayout();
            bar.Value.Should().Be(23);
            await list.Columns.CallAsync("Remove", [new(2)]);
            window.UpdateLayout();
            bar.Value.Should().Be(0);
            bar.IsVisible.Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(10, false)]
    [InlineData(20, true)]
    public async Task Report_wheel_uses_the_available_axis_after_a_whole_notch(int count, bool vertical)
    {
        var list = await Report(count, rows: 12);
        list.Columns.Entries[0].TrySetProperty("Width", new(6000));
        var window = Open(list);
        try
        {
            var bar = Bar(list, Orientation.Horizontal);
            bar.IsVisible.Should().BeTrue();
            Bar(list).IsVisible.Should().Be(vertical);
            var point = list.TranslatePoint(new Point(8, 30), window)!.Value;
            window.MouseWheel(point, new Vector(0, -.5));
            bar.Value.Should().Be(0);
            First(list).Should().BeSameAs(list.Items.Entries[0]);
            window.MouseWheel(point, new Vector(0, -.5));
            bar.Value.Should().Be(vertical ? 0 : 18); // #9272 supervisor comment chooses 18 for bottom-only.
            First(list).Should().BeSameAs(list.Items.Entries[vertical ? 3 : 0]);
        }
        finally { window.Close(); }
    }

    // List fits 12 items per column and 3 whole columns in the 294 by 194 inside with the lower bar.
    [AvaloniaFact]
    public async Task List_scrolls_by_columns_and_preserves_the_column_on_resize()
    {
        var list = await OverflowingView(2, 29);
        var window = Open(list);
        try
        {
            var bar = Bar(list, Orientation.Horizontal);
            bar.IsVisible.Should().BeFalse();
            for (var i = 30; i <= 100; i++)
                await Add(list, $"Row {i:000}");
            window.UpdateLayout();
            bar.IsVisible.Should().BeTrue();
            Bar(list).IsVisible.Should().BeFalse();
            bar.ViewportSize.Should().Be(3);
            bar.Maximum.Should().Be(6);

            PressBar(window, bar, "PART_LineDownButton");
            First(list).Should().BeSameAs(list.Items.Entries[12]);
            PressBar(window, bar, "PART_PageDownButton");
            First(list).Should().BeSameAs(list.Items.Entries[48]);
            window.MouseWheel(list.TranslatePoint(new Point(8, 25), window)!.Value, new Vector(0, 1));
            First(list).Should().BeSameAs(list.Items.Entries[24]);
            list.Height += 14;
            window.UpdateLayout();
            First(list).Should().BeSameAs(list.Items.Entries[26]);
            var original = list.Items.Entries[0];
            var added = await Add(list, "New first", new(1));
            First(list).Should().BeSameAs(added);
            list.SelectedItem.Should().BeSameAs(original);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Key.Up, 13, 12, 0, 2)]
    [InlineData(Key.Down, 11, 12, 0, 2)]
    [InlineData(Key.Left, 13, 1, 0, 2)]
    [InlineData(Key.Right, 25, 37, 12, 2)]
    [InlineData(Key.PageDown, 13, 49, 24, 2)]
    [InlineData(Key.PageUp, 49, 13, 12, 2)]
    [InlineData(Key.PageDown, 73, 97, 72, 2)]
    [InlineData(Key.End, 13, 99, 72, 2)]
    [InlineData(Key.Home, 49, 0, 0, 2)]
    [InlineData(Key.Up, 25, 19, 0, 0)]
    [InlineData(Key.Down, 25, 31, 6, 0)]
    [InlineData(Key.Left, 25, 24, 0, 0)]
    [InlineData(Key.Right, 25, 26, 0, 0)]
    [InlineData(Key.PageDown, 1, 25, 0, 0)]
    [InlineData(Key.PageUp, 25, 1, 0, 0)]
    [InlineData(Key.PageDown, 97, 99, 72, 0)]
    [InlineData(Key.End, 25, 99, 72, 0)]
    [InlineData(Key.Home, 49, 0, 0, 0)]
    // Two in a line: the bar that Report had counts for the first places (#9308).
    [InlineData(Key.Up, 27, 25, 0, 1)]
    [InlineData(Key.Down, 27, 29, 2, 1)]
    [InlineData(Key.Left, 27, 26, 0, 1)]
    [InlineData(Key.Right, 26, 27, 0, 1)]
    [InlineData(Key.PageDown, 1, 27, 0, 1)]
    [InlineData(Key.PageUp, 27, 1, 0, 1)]
    [InlineData(Key.PageDown, 97, 99, 72, 1)]
    [InlineData(Key.End, 27, 99, 72, 1)]
    [InlineData(Key.Home, 49, 0, 0, 1)]
    public async Task Other_views_use_their_own_arrow_and_page_targets(Key key, int select, int selected, int after, int view)
    {
        var list = await OverflowingView(view);
        var items = list.Items.Entries;
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder);
        try
        {
            if (key is Key.PageUp or Key.Home)
                await Ensure(items[select]);
            var before = First(list)!.Caption;
            list.TrySetProperty("SelectedItem", new(items[select]));
            list.Focus().Should().BeTrue();
            KeyStroke(window, key);
            recorder.Calls.Should().Equal(
                ("ListView1_KeyDown", before, items[select].Caption),
                ("ListView1_ItemClick", before, items[selected].Caption),
                ("ListView1_KeyUp", items[after].Caption, items[selected].Caption));
            First(list).Should().BeSameAs(items[after]);
            list.SelectedItem.Should().BeSameAs(items[selected]);
        }
        finally { window.Close(); }
    }

    // Five items in 2800 twips, without pictures four in a line of 43 each, with pictures of 16 three of 59 (VB6 SP6, #9272).
    [AvaloniaTheory]
    [InlineData(false, Key.Right, 1, 2)]
    [InlineData(false, Key.Right, 3, 3)]
    [InlineData(false, Key.Left, 4, 4)]
    [InlineData(false, Key.Down, 0, 4)]
    [InlineData(false, Key.Down, 2, 2)]
    [InlineData(false, Key.Up, 4, 0)]
    [InlineData(true, Key.Right, 2, 2)]
    [InlineData(true, Key.Left, 3, 3)]
    [InlineData(true, Key.Down, 0, 3)]
    [InlineData(true, Key.Down, 2, 4)]
    [InlineData(true, Key.Right, 3, 4)]
    public async Task An_arrow_goes_to_the_nearest_icon_that_lies_its_way(bool pictures, Key key, int select, int selected)
    {
        var list = await Report(5, header: false);
        (list.Width, list.Height) = (2800 / 15d, 160);
        if (pictures)
            list.TrySetProperty("Icons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        list.TrySetProperty("View", new(0L));
        list.TrySetProperty("SelectedItem", new(list.Items.Entries[select]));
        var window = Open(list);
        try
        {
            list.Focus().Should().BeTrue();
            KeyStroke(window, key);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[selected]);
        }
        finally { window.Close(); }
    }

    // 5 x 59 = 295 of 296 stays five in a line with a bar of 17 at the right. The bar at the bottom brings the last one into sight.
    [AvaloniaFact]
    public async Task The_bar_at_the_right_takes_no_icon_out_of_the_line()
    {
        var list = await Report(40, header: false);
        list.Width = 5 * 59 + 1 + 2 * VBProps.GetClientInset(list);
        list.Height = 200;
        list.TrySetProperty("Icons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        list.TrySetProperty("View", new(0L));
        var window = Open(list);
        try
        {
            var bars = list.GetVisualDescendants().OfType<ScrollBar>().Where(bar => bar.IsVisible).Select(bar => bar.Orientation).ToArray();
            bars.Should().BeEquivalentTo([Avalonia.Layout.Orientation.Vertical, Avalonia.Layout.Orientation.Horizontal]);
            list.GetItemLabelBounds(4).Y.Should().Be(list.GetItemLabelBounds(0).Y);
            var before = list.GetItemLabelBounds(4).X;
            await Ensure(list.Items.Entries[4]);
            // Its picture + 16 about the cell's middle ends 13 before the cell does, and the bar takes 17 of a line that has 1 to spare: 16 - 13 = 3, or the name's half where that's wider.
            var reach = Math.Max(16 + 16, list.GetItemLabelBounds(4).Width) / 2;
            list.GetItemLabelBounds(4).X.Should().Be(before - (4 * 59 + 29.5 + reach - (5 * 59 + 1 - 17)));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0, 6)]
    [InlineData(1, 8)]
    public async Task Icon_bars_and_wheel_scroll_by_pixels_and_find_the_half_visible_line(int view, int first)
    {
        var list = await OverflowingView(view);
        var window = Open(list);
        try
        {
            var bar = Bar(list);
            bar.IsVisible.Should().BeTrue();
            Bar(list, Orientation.Horizontal).IsVisible.Should().BeFalse();
            bar.LargeChange.Should().Be(196);
            PressBar(window, bar, "PART_LineDownButton");
            bar.Value.Should().Be(21);
            PressBar(window, bar, "PART_LineUpButton");
            var point = list.TranslatePoint(new Point(8, 30), window)!.Value;
            window.MouseWheel(point, new Vector(0, -1));
            bar.Value.Should().Be(63);
            First(list).Should().BeSameAs(list.Items.Entries[first]);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[0]);
            if (view == 1)
            {
                bar.Value = 65;
                First(list).Should().BeSameAs(list.Items.Entries[10]);
            }
            var firstPlaced = list.Items.Entries[0];
            await Add(list, "New first", new(1));
            First(list).Should().BeSameAs(firstPlaced);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(2L)]
    public async Task EnsureVisible_leaves_views_that_fit_at_the_start(long view)
    {
        var list = await Report(12);
        list.TrySetProperty("View", new(view));
        var window = Open(list);
        try
        {
            (await Ensure(list.Items.Entries[^1])).Should().BeTrue();
            First(list).Should().BeSameAs(list.Items.Entries[0]);
            list.SelectedItem.Should().BeSameAs(list.Items.Entries[0]);
            list.GetVisualChildren().OfType<ScrollBar>().Should().NotContain(bar => bar.IsVisible);
        }
        finally { window.Close(); }
    }

    // It goes by the names, not by the cells (measured, #9308).
    [AvaloniaFact]
    public async Task Small_icons_have_a_bar_at_the_bottom_only_for_a_name_that_goes_over_the_edge()
    {
        var list = await OverflowingView(1);
        var window = Open(list);
        try
        {
            bool Bottom()
            {
                window.UpdateLayout();
                return Bar(list, Orientation.Horizontal).IsVisible;
            }
            Bottom().Should().BeFalse();
            var second = list.Items.Entries[1];
            second.TrySetProperty("Text", new("A name that is a good deal longer than the others")).Should().BeTrue();
            Bottom().Should().BeTrue();
            second.TrySetProperty("Text", new("Row 002")).Should().BeTrue();
            Bottom().Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task EnsureVisible_goes_to_the_end_and_back_and_view_changes_reset_both_axes(int view)
    {
        var list = await OverflowingView(view);
        var items = list.Items.Entries;
        var window = Open(list);
        try
        {
            (await Ensure(items[^1])).Should().BeTrue();
            First(list).Should().BeSameAs(items[72]);
            list.SelectedItem.Should().BeSameAs(items[0]);
            (await Ensure(items[0])).Should().BeTrue();
            First(list).Should().BeSameAs(items[0]);
            await Ensure(items[^1]);
            list.TrySetProperty("View", new(3L));
            list.TrySetProperty("View", new((long)view));
            First(list).Should().BeSameAs(items[0]);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Small_icon_with_sixteen_pixel_images_places_two_across_and_the_last_one_can_be_clicked()
    {
        var list = await Report(100, header: false);
        (list.Width, list.Height) = (302, 200);
        var images = ToolbarImageListTests.Images();
        images.ImageWidth = images.ImageHeight = 16;
        list.TrySetProperty("SmallIcons", new((Control)images));
        list.TrySetProperty("View", new(1L));
        var window = Open(list, 1.5);
        try
        {
            (list.GetItemLabelBounds(1).X - list.GetItemLabelBounds(0).X).Should().Be(112);
            (list.GetItemLabelBounds(2).Y - list.GetItemLabelBounds(0).Y).Should().Be(17);
            var last = list.Items.Entries[^1];
            await Ensure(last);
            var label = list.GetItemLabelBounds(99);
            label.Bottom.Should().BeLessThanOrEqualTo(197);
            label.Top.Should().BeGreaterThan(3);
            Click(window, list.TranslatePoint(label.Center, window)!.Value);
            list.SelectedItem.Should().BeSameAs(last);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0, 0)]
    [InlineData(0, 5)]
    [InlineData(1, 0)]
    [InlineData(1, 5)]
    [InlineData(2, 0)]
    [InlineData(2, 5)]
    public async Task Empty_and_short_views_can_render_after_removing_items_at_the_end(int view, int height)
    {
        var list = await OverflowingView(view);
        var window = Open(list);
        try
        {
            await Ensure(list.Items.Entries[^1]);
            var bar = Bar(list, view == 2 ? Orientation.Horizontal : Orientation.Vertical);
            bar.Value.Should().BeGreaterThan(0);
            list.Height = height;
            window.UpdateLayout();
            using var shortFrame = window.CaptureRenderedFrame();
            shortFrame.Should().NotBeNull();
            while (list.Items.Entries.Count > 0)
                await list.Items.CallAsync("Remove", [new(list.Items.Entries.Count)]);
            window.UpdateLayout();
            using var empty = window.CaptureRenderedFrame();
            empty.Should().NotBeNull();
            First(list).Should().BeNull();
            list.GetVisualChildren().OfType<ScrollBar>().Should().NotContain(b => b.IsVisible);
        }
        finally { window.Close(); }
    }

    // Space without check boxes, #9272's second supervisor comment.
    [AvaloniaFact]
    public async Task Space_raises_ItemClick_without_moving_or_toggling_the_item()
    {
        var list = await OverflowingView(2);
        var recorder = new Recorder(list) { Child = list };
        var window = Open(recorder);
        try
        {
            await Ensure(list.Items.Entries[^1]);
            var first = First(list)!.Caption;
            var selected = list.SelectedItem!;
            var wasChecked = selected.Checked;
            list.Focus().Should().BeTrue();
            KeyStroke(window, Key.Space);
            recorder.Calls.Should().Equal(("ListView1_KeyDown", first, selected.Caption),
                ("ListView1_KeyPress", first, selected.Caption),
                ("ListView1_ItemClick", first, selected.Caption), ("ListView1_KeyUp", first, selected.Caption));
            selected.Checked.Should().Be(wasChecked);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0, Orientation.Vertical)]
    [InlineData(1, Orientation.Vertical)]
    [InlineData(2, Orientation.Horizontal)]
    [InlineData(3, Orientation.Horizontal)]
    public async Task Each_overflowing_view_draws_its_bar_and_moving_items_without_invalidating_layout(int view, Orientation orientation)
    {
        var list = await OverflowingView(view);
        if (view == 3)
            await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name"), new(9000)]);
        var window = Open(list);
        try
        {
            var bar = Bar(list, orientation);
            bar.IsVisible.Should().BeTrue();
            using var start = window.CaptureRenderedFrame();
            var origin = list.TranslatePoint(default, window)!.Value;
            var point = orientation == Orientation.Horizontal ? new Point(10, 185) : new Point(288, 10);
            PixelAt(start!, origin + point).Should().NotBe(PixelAt(start!, origin + new Point(299, 199)));
            var first = First(list);
            await Ensure(list.Items.Entries[^1]);
            if (view == 3)
                PressBar(window, bar, "PART_PageDownButton");
            using var end = window.CaptureRenderedFrame();
            var rowsChanged = Enumerable.Range(25, 65).Any(y => Enumerable.Range(4, 120).Any(x =>
                PixelAt(start!, origin + new Point(x, y)) != PixelAt(end!, origin + new Point(x, y))));
            rowsChanged.Should().BeTrue();
            First(list).Should().NotBeSameAs(first);
            list.IsMeasureValid.Should().BeTrue();
            list.IsArrangeValid.Should().BeTrue();
            bar.Value.Should().BeGreaterThan(0);
            PixelAt(end!, origin + point).Should().NotBe(PixelAt(end!, origin + new Point(299, 199)));
        }
        finally { window.Close(); }
    }

    private static async Task<VBListView> OverflowingView(int view, int count = 100)
    {
        var list = await Report(count, header: false);
        list.Height = 200;
        list.TrySetProperty("View", new((long)view));
        return list;
    }

    private static void PressBar(Window window, ScrollBar bar, string part)
    {
        window.UpdateLayout();
        var button = bar.GetVisualDescendants().OfType<RepeatButton>().Single(b => b.Name == part);
        Click(window, button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value);
    }

    [AvaloniaFact]
    public void Form_Load_can_open_a_saved_form_with_the_last_row_visible()
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var source = """
            VERSION 5.00
            Begin VB.Form Form1
               ClientWidth = 6000
               ClientHeight = 4500
               Begin MSComctlLib.ListView ListView1
                  Width = 4500
                  Height = 3000
                  BorderStyle = 1
                  View = 3
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
                Dim i As Integer
                ListView1.ColumnHeaders.Add , , "Name", 2000
                For i = 1 To 100
                    ListView1.ListItems.Add , , "Row " & i
                Next
                ListView1.ListItems(100).EnsureVisible
                Debug.Print ListView1.GetFirstVisible.Text
            End Sub
            Private Sub ListView1_KeyDown(KeyCode As Integer, Shift As Integer)
                Debug.Print "down " & ListView1.GetFirstVisible.Text
            End Sub
            Private Sub ListView1_ItemClick(ByVal Item As MSComctlLib.ListItem)
                Debug.Print Item.Text & " clicked with " & ListView1.GetFirstVisible.Text & " first"
            End Sub
            Private Sub ListView1_KeyUp(KeyCode As Integer, Shift As Integer)
                Debug.Print "up " & ListView1.GetFirstVisible.Text
            End Sub
            """;
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var printed = new List<string>();
        var errors = new List<Exception>();
        VBFormRuntime? window = null;
        void Print(string value) => printed.Add(value);
        void Fault(VBWindowContext _, Exception error) => errors.Add(error);
        VBDebugConsole.Output += Print;
        VBWindowContext.Faulted += Fault;
        var watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((opened, _) => window = opened);
        using var cancel = new System.Threading.CancellationTokenSource();
        try
        {
            _ = VBLoader.RunForm(form, cancel.Token, out _);
            Dispatcher.UIThread.RunJobs();
            errors.Should().BeEmpty();
            window.Should().NotBeNull();
            printed.Should().Equal("Row 89");
            var list = window!.GetVisualDescendants().OfType<VBListView>().Single();
            First(list)!.Caption.Should().Be("Row 89");
            list.SelectedItem!.Caption.Should().Be("Row 1");
            list.Focus().Should().BeTrue();
            KeyStroke(window, Key.Down);
            errors.Should().BeEmpty();
            printed.Should().Equal("Row 89", "down Row 89", "Row 2 clicked with Row 89 first", "up Row 2");
        }
        finally
        {
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
            watch.Dispose();
            window?.Close();
            VBDebugConsole.Output -= Print;
            VBWindowContext.Faulted -= Fault;
        }
    }
}
