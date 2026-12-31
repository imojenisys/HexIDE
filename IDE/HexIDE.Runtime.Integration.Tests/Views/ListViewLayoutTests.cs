using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9308, VB6 SP6: cells are allocated as items arrive. Coordinates in the issue are relative to the client.
public class ListViewLayoutTests
{
    private static VBListView Create(long view = 0, int picture = 0, int height = 750)
    {
        var list = new VBListView { Width = 300, Height = height };
        list.LoadView(view);
        if (picture != 0)
        {
            var images = ToolbarImageListTests.Images();
            images.ImageWidth = images.ImageHeight = picture;
            list.TrySetProperty(view == 0 ? "Icons" : "SmallIcons", new((Control)images));
        }
        return list;
    }

    private static async Task<ListViewItem> Add(VBListView list, string text, Vb6Value? index = null, bool picture = false) =>
        (ListViewItem)(await list.Items.CallAsync("Add",
            [index ?? Vb6Value.Missing, Vb6Value.Missing, new(text), picture ? new(1) : Vb6Value.Missing]))!.Value.Value!;

    private static int Pixels(ListViewItem item, string property)
    {
        item.TryGetProperty(property, out var value).Should().BeTrue();
        value.Value.Should().BeOfType<float>();
        return (int)Math.Round((float)value.Value! / 15);
    }

    private static Window Open(VBListView list)
    {
        var window = new Window { Content = list, Width = 400, Height = 800 };
        window.Show();
        return window;
    }

    private static Point Picture(VBListView list, int index) =>
        list.GetItemIconBounds(index).Position - new Vector(3, 3);

    [AvaloniaTheory]
    [InlineData(false, 96, 21, 77)]
    [InlineData(true, 171, 171, 77)]
    public async Task Short_and_long_labels_take_the_measured_cells(bool longNames, int secondX, int fourthX, int fourthY)
    {
        var list = Create(picture: 32);
        for (var n = 1; n <= 16; n++)
            await Add(list, longNames ? $"Quarterly report {n}" : $"i{n}");
        var window = Open(list);
        try
        {
            Picture(list, 0).Should().Be(new Point(21, 2));
            Picture(list, 1).Should().Be(new Point(secondX, 2));
            Picture(list, 3).Should().Be(new Point(fourthX, fourthY));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0, 32, "21,2 96,2 21,77 96,77 21,152 96,152 171,152 21,227 96,227 21,302 96,302 171,302 21,377 96,377 21,452 96,452")]
    [InlineData(0, 16, "21,2 80,2 198,2 21,61 139,61 198,61 21,120 139,120 198,120 21,179 80,179 139,179 21,238 80,238 198,238 21,297")]
    [InlineData(1, 0, "0,0 96,0 0,14 96,14 0,28 96,28 192,28 0,42 96,42 0,56 96,56 192,56 0,70 96,70 0,84 96,84")]
    public async Task Mixed_labels_reserve_cells_on_their_own_line(int view, int picture, string expected)
    {
        string[] names = ["a", "Quarterly report for the year", "bb", "Letter to the bank", "c"];
        var list = Create(view, picture);
        for (var n = 0; n < 16; n++)
            await Add(list, $"{names[n % names.Length]} {n + 1}");
        var window = Open(list);
        try
        {
            Enumerable.Range(0, 16).Select(i => Picture(list, i))
                .Select(p => FormattableString.Invariant($"{p.X},{p.Y}"))
                .Should().Equal(expected.Split(' '));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 602)]
    [InlineData(true, 77)]
    public async Task Insertion_at_one_uses_the_first_free_cell(bool remove, int top)
    {
        var list = Create(picture: 32);
        for (var n = 1; n <= 16; n++)
            await Add(list, $"Quarterly report {n}");
        var window = Open(list);
        try
        {
            if (remove)
            {
                await list.Items.CallAsync("Remove", [new(3)]);
                Picture(list, 2).Should().Be(new Point(171, 77));
            }
            await Add(list, "New first", new(1));
            window.UpdateLayout();
            Picture(list, 0).Should().Be(new Point(21, top));
            Picture(list, 1).Should().Be(new Point(21, 2));
            Picture(list, 2).Should().Be(new Point(171, 2));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Small_icons_filled_before_Show_use_the_whole_width()
    {
        var list = Create(1, height: 60);
        for (var n = 1; n <= 16; n++)
            await Add(list, $"i{n}");
        var window = Open(list);
        try { Picture(list, 2).Should().Be(new Point(192, 0)); }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task An_arrow_crosses_the_gap_between_long_icon_labels()
    {
        var list = Create(picture: 32, height: 225);
        for (var n = 1; n <= 4; n++)
            await Add(list, $"Quarterly report {n}");
        var window = Open(list);
        try
        {
            list.Focus().Should().BeTrue();
            foreach (var (key, index) in new[] { (Key.Right, 1), (Key.Down, 3), (Key.Left, 2), (Key.Up, 0) })
            {
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
                Dispatcher.UIThread.RunJobs();
                list.SelectedItem.Should().BeSameAs(list.Items.Entries[index]);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("MS Sans Serif", 8.25, false, 14, 96)]
    [InlineData("MS Sans Serif", 12, false, 21, 144)]
    [InlineData("MS Sans Serif", 18, false, 30, 208)]
    [InlineData("Arial", 8.25, false, 15, 96)]
    [InlineData("Arial", 14, true, 23, 176)]
    public async Task List_columns_and_rows_use_the_measured_font(string face, double points, bool bold, int row, int column)
    {
        var list = Create(2, height: 6 + 3 * row + 17);
        list.Width = 800;
        AttachedProperties.SetFont(list, new VBFont(face, points, bold: bold));
        for (var n = 0; n < 4; n++)
            await Add(list, new string('W', 60));
        var window = Open(list);
        try
        {
            var first = list.GetItemLabelBounds(0);
            (list.GetItemLabelBounds(1).Y - first.Y).Should().Be(row);
            (list.GetItemLabelBounds(3).X - first.X).Should().Be(column);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task List_and_small_icon_editors_use_the_measured_height(long view)
    {
        var list = Create(view);
        await Add(list, "i1");
        var window = Open(list);
        try
        {
            list.Focus().Should().BeTrue();
            await list.CallAsync("StartLabelEdit", []);
            window.UpdateLayout();
            var editor = list.GetVisualDescendants().OfType<TextBox>().Single();
            editor.Bounds.Height.Should().Be(17);
            editor.Bounds.Width.Should().Be(36);
            var label = list.GetItemLabelBounds(0);
            editor.TranslatePoint(default, list)!.Value.X.Should().Be(label.X - 1);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("i1", 15)]
    [InlineData("Quarterly report 1", 28)]
    public async Task Icon_label_hit_area_ends_at_the_last_line(string text, int height)
    {
        var list = Create(picture: 32);
        await Add(list, text);
        var window = Open(list);
        try { list.GetItemLabelBounds(0).Height.Should().Be(height); }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Text_refresh_resize_and_a_trip_to_report_keep_icon_positions()
    {
        var list = Create(picture: 32);
        var first = await Add(list, "Quarterly report 1");
        await Add(list, "Quarterly report 2");
        await Add(list, "Quarterly report 3");
        var window = Open(list);
        try
        {
            first.TrySetProperty("Text", new("i1"));
            list.CallMember("Refresh", []);
            list.Width = 380;
            list.TrySetProperty("View", new(3L));
            list.TrySetProperty("View", new(0L));
            window.UpdateLayout();
            Picture(list, 1).Should().Be(new Point(171, 2));
            Picture(list, 2).Should().Be(new Point(21, 77));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task The_visible_right_bar_counts_only_for_later_additions()
    {
        var list = Create(1, height: 60);
        for (var n = 1; n <= 16; n++)
            await Add(list, $"i{n}");
        var window = Open(list);
        try
        {
            await Add(list, "i17");
            await Add(list, "i18");
            list.Height = 200;
            window.UpdateLayout();
            Picture(list, 2).Should().Be(new Point(192, 0));
            Picture(list, 16).Should().Be(new Point(96, 70));
            Picture(list, 17).Should().Be(new Point(0, 84));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Arrange_two_reflows_after_removal_and_width_changes()
    {
        var list = Create(picture: 32);
        for (var n = 1; n <= 5; n++)
            await Add(list, $"Quarterly report {n}");
        var window = Open(list);
        try
        {
            Picture(list, 1).Should().Be(new Point(171, 2));
            list.TrySetProperty("Arrange", new(2L));
            Picture(list, 1).Should().Be(new Point(96, 2));
            Picture(list, 3).Should().Be(new Point(21, 77));
            await list.Items.CallAsync("Remove", [new(1)]);
            Picture(list, 2).Should().Be(new Point(171, 2));
            list.Width = 380;
            window.UpdateLayout();
            Picture(list, 3).Should().Be(new Point(246, 2));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Sorting_places_items_again_in_sorted_order()
    {
        var list = Create(picture: 32);
        var quarterly = await Add(list, "Quarterly report 1");
        var shortName = await Add(list, "i1");
        var window = Open(list);
        try
        {
            Picture(list, 1).Should().Be(new Point(171, 2));
            list.TrySetProperty("Sorted", new(true));
            list.Items.Entries.Should().Equal(shortName, quarterly);
            Picture(list, 0).Should().Be(new Point(21, 2));
            Picture(list, 1).Should().Be(new Point(96, 2));
        }
        finally { window.Close(); }
    }

    // Each line is a list of steps on a form in VB6 SP6, native and p-code, with what the control said after each: the cell's width (LVM_GETITEMSPACING), and in Icon and SmallIcon
    // the places of items 2 to 5 (LVM_GETITEMPOSITION).
    [AvaloniaFact]
    public async Task Cells_and_places_follow_VB6_through_the_order_of_the_steps()
    {
        var wrong = new System.Collections.Generic.List<string>();
        var lines = System.IO.File.ReadAllLines(System.IO.Path.Join(HexIDE.Integration.Tests.RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "ListViewCells.txt"))
            .Where(line => line.StartsWith("saved ", StringComparison.Ordinal)).ToArray();
        lines.Length.Should().Be(413);
        foreach (var line in lines)
        {
            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            var name = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var was = await Steps(long.Parse(name[1]), name[2]);
            if (was != parts[1])
                wrong.Add($"{parts[0]}\n  VB6    {parts[1]}\n  HexIDE {was}");
        }
        wrong.Should().BeEmpty("{0} of {1} lines are wrong:\n{2}", wrong.Count, lines.Length, string.Join("\n", wrong));
    }

    private static async Task<string> Steps(long saved, string steps)
    {
        var list = Create(saved, height: 0);
        var inset = 2 * VBProps.GetClientInset(list);
        (list.Width, list.Height) = (396 + inset, 96 + inset);
        var window = new Window { Content = list, Width = 500, Height = 300 };
        var said = new System.Collections.Generic.List<string>();
        try
        {
            foreach (var step in steps)
            {
                switch (step)
                {
                    case 'V': list.TrySetProperty("View", new(1L)); break;
                    case 'I': list.TrySetProperty("View", new(0L)); break;
                    case 'L': list.TrySetProperty("View", new(2L)); break;
                    case 'R': list.TrySetProperty("View", new(3L)); break;
                    case 'm': await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("N"), new(1500)]); break;
                    case 'P':
                        var images = ToolbarImageListTests.Images();
                        images.ImageWidth = images.ImageHeight = 16;
                        list.TrySetProperty("SmallIcons", new((Control)images));
                        break;
                    case 's' or 'p':
                        foreach (var text in new[] { "abc", "de", "x", "file 10", "abc", "abc" })
                            await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new(text), Vb6Value.Missing, step == 'p' ? new(1) : Vb6Value.Missing]);
                        break;
                    case 'q': foreach (var item in list.Items.Entries) ((ICSharpPropertyBag)item).TrySetProperty("SmallIcon", new(1)); break;
                    case 'a': await Add(list, "abc"); break;
                    case 'c': await list.Items.CallAsync("Clear", []); break;
                    case 'o': list.TrySetProperty("Arrange", new(2L)); break;
                    case 'f': list.CallMember("Refresh", []); break;
                    case 'w': list.Width = 300 + inset; break;
                    case 'K' or 'k': list.TrySetProperty("Checkboxes", new(step == 'K')); break;
                    case 'S': window.Show(); break;
                    case 'D': break;
                    default: throw new NotSupportedException(step.ToString());
                }
                if (step is 'S' or 'D')
                {
                    window.UpdateLayout();
                    using (window.CaptureRenderedFrame()) { }
                    Dispatcher.UIThread.RunJobs();
                }
                list.TryGetProperty("View", out var view);
                var icon = Convert.ToInt64(view.Value) == 0;
                var places = icon || Convert.ToInt64(view.Value) == 1
                    ? Enumerable.Range(1, Math.Max(0, Math.Min(5, list.Items.Entries.Count) - 1)).Select(index => list.IconPosition(index) + (icon ? new Vector(21, 2) : default))
                        .Select(at => at.Y == 0 ? $"{at.X}" : $"{at.X},{at.Y}").ToArray() : [];
                said.Add($"{step}{list.CellWidth}" + (places.Length == 0 ? "" : $"({string.Join(' ', places)})"));
            }
        }
        finally { window.Close(); }
        return string.Join(' ', said);
    }

    [AvaloniaFact]
    public async Task Places_and_gaps_follow_VB6_when_items_come_and_go()
    {
        var wrong = new System.Collections.Generic.List<string>();
        var lines = System.IO.File.ReadAllLines(System.IO.Path.Join(HexIDE.Integration.Tests.RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "ListViewGaps.txt"))
            .Where(line => line.StartsWith("saved ", StringComparison.Ordinal)).ToArray();
        lines.Length.Should().Be(318);
        var compared = 0;
        foreach (var line in lines)
        {
            var parts = line.Split('|', StringSplitOptions.TrimEntries);
            var name = parts[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            // VB6 muddles these itself, with items on top of each other: from SmallIcon over a gap to Icon, and Arrange = 1 over a gap.
            if (name[2].TrimStart('S') is "pIDV4I" or "pID4DVDI" || name[2].TrimStart('S') == "pI4l" && name[1] != "0")
                continue;
            compared++;
            var stand = await PlacesAfter(long.Parse(name[1]), name[2]);
            if (stand != parts[1])
                wrong.Add($"{parts[0]}\n  VB6    {parts[1]}\n  HexIDE {stand}");
        }
        compared.Should().Be(302);
        wrong.Should().BeEmpty("{0} of {1} lines are wrong:\n{2}", wrong.Count, lines.Length, string.Join("\n", wrong));
    }

    private static async Task<string> PlacesAfter(long saved, string steps)
    {
        var list = Create(saved);
        // 300 by 120 in VB6, whose edge takes two pixels on each side.
        var inset = 2 * VBProps.GetClientInset(list);
        (list.Width, list.Height) = (296 + inset, 116 + inset);
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("N"), new(1500)]);
        var window = new Window { Content = list, Width = 500, Height = 300 };
        string Places() => string.Join(' ', list.Items.Entries.Select(item => $"{item.Caption}@{Pixels(item, "Left")},{Pixels(item, "Top")}"));
        try
        {
            foreach (var step in steps)
                switch (step)
                {
                    case 'V': list.TrySetProperty("View", new(1L)); break;
                    case 'I': list.TrySetProperty("View", new(0L)); break;
                    case 'L': list.TrySetProperty("View", new(2L)); break;
                    case 'R': list.TrySetProperty("View", new(3L)); break;
                    case 'p':
                        for (var n = 1; n <= 8; n++)
                            await Add(list, $"a{n}");
                        break;
                    case 'a': await Add(list, "new"); break;
                    case 'b': await Add(list, "two", new(2)); break;
                    case '1' or '4': await list.Items.CallAsync("Remove", [new(step - '0')]); break;
                    case '8': await list.Items.CallAsync("Remove", [new(list.Items.Entries.Count)]); break;
                    case 'c': await list.Items.CallAsync("Clear", []); break;
                    case 'o': list.TrySetProperty("Arrange", new(2L)); break;
                    case 'l': list.TrySetProperty("Arrange", new(1L)); break;
                    case 'n': list.TrySetProperty("Arrange", new(0L)); break;
                    case 's': list.TrySetProperty("Sorted", new(true)); break;
                    case 'f': list.CallMember("Refresh", []); break;
                    case 'w': list.Width = 196 + inset; break;
                    case '?': Places(); break;
                    case 'S' or 'D':
                        if (step == 'S')
                            window.Show();
                        // Nothing is painted before the form shows.
                        if (!window.IsVisible)
                            break;
                        window.UpdateLayout();
                        using (window.CaptureRenderedFrame()) { }
                        Dispatcher.UIThread.RunJobs();
                        break;
                    default: throw new NotSupportedException(step.ToString());
                }
            return Places();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task List_with_saved_View_has_a_column_minimum_until_it_leaves_Icon_view()
    {
        var (root, canvas, _, _) = ContainerRuntimeHarness.Spawn("""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4500
               ClientWidth = 6000
               Begin MSComctlLib.ListView ListView1
                  Height = 2500
                  Width = 5000
                  View = 2
               End
            End
            Attribute VB_Name = "Form1"
            """);
        var list = canvas.Children.OfType<VBListView>().Single();
        var images = ToolbarImageListTests.Images();
        images.ImageWidth = images.ImageHeight = 16;
        list.LoadImageList("SmallIcons", images);
        var item = await Add(list, "x");
        var window = new Window { Content = root, Width = 400, Height = 300 };
        window.Show();
        try
        {
            using (window.CaptureRenderedFrame()) { }
            Pixels(item, "Width").Should().Be(112);
            list.TrySetProperty("View", new(3L));
            list.TrySetProperty("View", new(2L));
            Pixels(item, "Width").Should().Be(112);
            list.TrySetProperty("View", new(0L));
            list.TrySetProperty("View", new(2L));
            Pixels(item, "Width").Should().Be(33);
            await list.Items.CallAsync("Clear", []);
            item = await Add(list, "x");
            Pixels(item, "Width").Should().Be(112);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task A_text_only_List_fits_labels_at_the_repaint_after_a_later_add()
    {
        var list = Create(2);
        var first = await Add(list, "Quarterly report 30");
        var window = Open(list);
        try
        {
            using (window.CaptureRenderedFrame()) { }
            Pixels(first, "Width").Should().Be(96);
            await Add(list, "x");
            Pixels(first, "Width").Should().Be(96);
            using (window.CaptureRenderedFrame()) { }
            Pixels(first, "Width").Should().Be(99);
            await list.Items.CallAsync("Remove", [new(2)]);
            first.TrySetProperty("Text", new("x"));
            using (window.CaptureRenderedFrame()) { }
            Pixels(first, "Width").Should().Be(99);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0L, 21, 2, 48, 53, 60, 25, 30, 53)]
    [InlineData(1L, 0, 0, 41, 17, 40, 8, 41, 8)]
    [InlineData(2L, 0, 0, 112, 17, 40, 8, 41, 8)]
    [InlineData(3L, 2, 17, 45, 17, 46, 25, 47, 25)]
    public async Task Geometry_and_HitTest_follow_the_measured_item_edges(
        long view, int left, int top, int width, int height, int hitX, int hitY, int missX, int missY)
    {
        var list = Create(view, picture: view == 0 ? 32 : 16);
        if (view == 3)
            await list.Columns.CallAsync("Add", []);
        var item = await Add(list, "beta", picture: view == 0);
        var window = Open(list);
        try
        {
            (Pixels(item, "Left"), Pixels(item, "Top"), Pixels(item, "Width"), Pixels(item, "Height"))
                .Should().Be((left, top, width, height));
            list.CallMember("HitTest", [new(15 * hitX), new(15 * hitY)]).Value.Should().BeSameAs(item);
            list.CallMember("HitTest", [new(15 * missX), new(15 * missY)]).Should().Be(Vb6Value.Nothing);
            if (view != 0)
            {
                var icon = list.GetItemIconBounds(0).Position - new Vector(3, 3);
                list.CallMember("HitTest", [new((int)icon.X * 15), new(((int)icon.Y + 2) * 15)])
                    .Value.Should().BeSameAs(item);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task An_icon_outside_the_viewport_still_has_geometry()
    {
        var list = Create(picture: 32, height: 150);
        ListViewItem last = null!;
        for (var n = 1; n <= 16; n++)
            last = await Add(list, $"Quarterly report {n}", picture: true);
        var window = Open(list);
        try
        {
            Pixels(last, "Left").Should().Be(171);
            Pixels(last, "Top").Should().Be(527);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("i1")]
    [InlineData("Quarterly report 1")]
    public async Task Without_pictures_an_icon_has_the_first_places_Left_and_Top(string text)
    {
        var list = Create();
        var item = await Add(list, text);
        var window = Open(list);
        try { (Pixels(item, "Left"), Pixels(item, "Top")).Should().Be((21, 2)); }
        finally { window.Close(); }
    }

    // The room beside a cell's name doesn't count: three of 75 end at 225, and what's in the last one ends at 211 with a short name (measured, #9308).
    [AvaloniaTheory]
    [InlineData("i1", 212, false)]
    [InlineData("i1", 210, true)]
    public async Task A_bar_comes_at_the_bottom_where_an_icon_reaches_over_the_edge(string text, int inside, bool bar)
    {
        var list = Create(picture: 32, height: 306);
        list.Width = 231;
        for (var n = 0; n < 3; n++)
            await Add(list, text, picture: true);
        var window = Open(list);
        try
        {
            Picture(list, 2).Should().Be(new Point(171, 2));
            list.Width = inside + 6;
            window.UpdateLayout();
            list.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Any(one => one.IsVisible).Should().Be(bar);
        }
        finally { window.Close(); }
    }

    // Four items added in Report, then Checkboxes, then View = 0, in a list with an inside of 296 (measured, #9308).
    [AvaloniaTheory]
    [InlineData(0, 86, 172, 0, 43)]
    [InlineData(16, 118, 236, 0, 59)]
    [InlineData(32, 150, 0, 150, 75)]
    public async Task With_boxes_an_icon_from_Report_takes_two_cells(int picture, int second, int third, int fourth, int nextRow)
    {
        var list = Create(0, picture, height: 200);
        list.Width = 296 + 2 * VBProps.GetClientInset(list);
        list.TrySetProperty("View", new(3L));
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("One"), new(1000)]);
        foreach (var name in new[] { "beta", "Alpha", "gamma 10", "delta" })
            await Add(list, name);
        list.TrySetProperty("Checkboxes", new(true));
        list.TrySetProperty("View", new(0L));

        new[] { list.IconPosition(1).X, list.IconPosition(2).X, list.IconPosition(3).X, list.IconPosition(3).Y }.Should().Equal(second, third, fourth, nextRow);
    }

    // As many below each other as fit, and then the next column, also past the right edge (measured, #9308).
    [AvaloniaFact]
    public async Task Arranged_on_the_left_a_column_ends_where_the_list_does()
    {
        var list = Create(picture: 16, height: 206);
        list.TrySetProperty("Arrange", new(1L));
        for (var n = 1; n <= 16; n++)
            await Add(list, $"i{n}");
        var window = Open(list);
        try
        {
            list.IconPosition(2).Should().Be(new Point(0, 118));
            list.IconPosition(3).Should().Be(new Point(59, 0));
            list.IconPosition(15).Should().Be(new Point(5 * 59, 0));
            list.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Single(bar => bar.IsVisible).Orientation
                .Should().Be(Avalonia.Layout.Orientation.Horizontal);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task In_List_a_column_leaves_room_for_a_bar_that_isnt_there()
    {
        var list = Create(2, height: 200);
        for (var n = 1; n <= 13; n++)
            await Add(list, $"i{n}");
        var window = Open(list);
        try
        {
            list.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>().Should().NotContain(bar => bar.IsVisible);
            var first = list.GetItemLabelBounds(0);
            (list.GetItemLabelBounds(11).X, list.GetItemLabelBounds(11).Y - first.Y).Should().Be((first.X, 11 * 14));
            (list.GetItemLabelBounds(12).X - first.X, list.GetItemLabelBounds(12).Y).Should().Be((96, first.Y));
        }
        finally { window.Close(); }
    }

    // What VB6 does with the gap wasn't measured. Two on one place would hide an item.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task After_a_removal_no_two_icons_stand_on_one_place(bool boxes)
    {
        var list = Create();
        list.TrySetProperty("Checkboxes", new(boxes));
        foreach (var name in new[] { "a", "b", "c" })
            await Add(list, name);
        await list.Items.CallAsync("Remove", [new(1)]);
        list.TrySetProperty("View", new(3L));
        await Add(list, "d");
        await Add(list, "e");
        list.TrySetProperty("View", new(0L));

        Enumerable.Range(0, 4).Select(list.IconPosition).Should().OnlyHaveUniqueItems();
    }

    // Five seconds where each removal measured all the names again, and half a second or less without.
    [AvaloniaTheory]
    [InlineData(1, 0)]
    [InlineData(2000, 0)]
    [InlineData(1, 1)]
    [InlineData(2000, 2)]
    public async Task Taking_two_thousand_icons_out_of_a_scrolled_list_measures_no_name_again(int index, long arrange)
    {
        var list = Create(height: 200);
        list.TrySetProperty("Arrange", new(arrange));
        for (var n = 1; n <= 2000; n++)
            await Add(list, $"Item {n}");
        var window = Open(list);
        try
        {
            list.CallMember("Refresh", []);
            await ((ListViewItem)list.Items.Entries[^1]).CallAsync("EnsureVisible", []);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            for (var n = 2000; n > 0; n--)
                await list.Items.CallAsync("Remove", [new(Math.Min(index, n))]);
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task Five_thousand_icons_can_be_added_in_under_a_second()
    {
        var list = Create(picture: 32);
        await Add(list, "Quarterly report warmup");
        var time = Stopwatch.StartNew();
        for (var n = 1; n <= 5000; n++)
            await Add(list, $"Quarterly report {n}");
        time.Stop();
        time.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(1));
    }
}
