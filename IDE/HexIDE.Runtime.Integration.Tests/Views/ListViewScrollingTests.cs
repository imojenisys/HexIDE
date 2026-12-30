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
public class ListViewScrollingTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private sealed class Recorder(VBListView list) : Decorator, IModuleExecutionRoot
    {
        public List<(string Event, string? First, string? Selected)> Calls { get; } = [];
        // GotFocus and LostFocus are FocusOfLibraryControlsTests' (#8035).
        public void ExecuteSub(string name, IReadOnlyList<Vb6Value>? args = null)
        {
            if (!name.EndsWith("Focus")) Calls.Add((name, First(list)?.Caption, list.SelectedItem?.Caption));
        }
    }

    private static async Task<VBListView> Report(int count, int rows = 5, bool header = true, int remainder = 9)
    {
        var list = new VBListView { Width = 300, Height = 6 + (rows + (header ? 1 : 0)) * 18 + remainder };
        list.TrySetProperty("View", new(3L));
        VBProps.SetName(list, "ListView1");
        if (header)
            await AddColumn(list);
        for (var i = 1; i <= count; i++)
            await Add(list, $"Row {i:000}");
        return list;
    }

    private static Task<Vb6Value?> AddColumn(VBListView list) =>
        list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Name"), new(4500)]);

    private static async Task<ListViewItem> Add(VBListView list, string text, Vb6Value? at = null) =>
        (ListViewItem)(await list.Items.CallAsync("Add", [at ?? Vb6Value.Missing, Vb6Value.Missing, new(text)]))!.Value.Value!;

    private static ListViewItem? First(VBListView list) => list.CallMember("GetFirstVisible", []).Value as ListViewItem;

    private static async Task<bool> Ensure(ListViewItem item) => (bool)(await item.CallAsync("EnsureVisible", []))!.Value.Value!;

    private static ScrollBar Bar(VBListView list) => list.GetVisualChildren().OfType<ScrollBar>().Single();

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
            Click(window, list.TranslatePoint(new Point(200, 114), window)!.Value);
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

            list.Height += 18;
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
            list.TrySetProperty("SelectedItem", new(item));
            await list.CallAsync("StartLabelEdit", []);
            window.UpdateLayout();
            First(list).Should().BeSameAs(list.Items.Entries[^5]);
            var editor = list.Child.Should().BeOfType<TextBox>().Subject;
            editor.Text.Should().Be(item.Caption);
            editor.Bounds.Top.Should().Be(94);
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
            for (var y = 3; y < 39; y++)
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

    [AvaloniaTheory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(2L)]
    public async Task Other_views_keep_their_current_EnsureVisible_and_GetFirstVisible_behavior(long view)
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
            printed.Should().Equal("Row 92");
            var list = window!.GetVisualDescendants().OfType<VBListView>().Single();
            First(list)!.Caption.Should().Be("Row 92");
            list.SelectedItem!.Caption.Should().Be("Row 1");
            list.Focus().Should().BeTrue();
            KeyStroke(window, Key.Down);
            errors.Should().BeEmpty();
            printed.Should().Equal("Row 92", "down Row 92", "Row 2 clicked with Row 92 first", "up Row 2");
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
