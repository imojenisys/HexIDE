using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.IDE;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9280 and how-a-listview-scrolls-its-bars-the-keys-the-wheel-and-ensurevisible.md, SP6 native and p-code.
public class ListViewHitTestTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 4500
           ClientWidth = 6000
           Begin MSComctlLib.ListView ListView1
              Left = 300
              Top = 150
              Width = 4500
              Height = 3000
              View = 3
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string message) => throw new InvalidOperationException(message);
    }

    private static async Task<VBListView> List(long view, int count = 4, int height = 180,
        bool fullRow = false, bool checkboxes = false)
    {
        var list = new VBListView { Width = 300, Height = height };
        list.LoadView(view);
        list.TrySetProperty("FullRowSelect", new(fullRow));
        list.TrySetProperty("Checkboxes", new(checkboxes));
        list.TrySetProperty(view == 0 ? "Icons" : "SmallIcons", new Vb6Value((Control)ToolbarImageListTests.Images()));
        foreach (var width in new[] { 90, 60, 51 })
            await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Column"), new(width * 15)]);
        for (var i = 0; i < count; i++)
            await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("beta"),
                view == 0 ? new(1) : Vb6Value.Missing, view == 0 ? Vb6Value.Missing : new(1)]);
        return list;
    }

    private static Window Open(VBListView list, double scaling = 1)
    {
        var window = new Window { Content = list, Width = 380, Height = 300 };
        window.SetRenderScaling(scaling);
        window.Show();
        return window;
    }

    private static ListViewItem? Hit(VBListView list, double x, double y) =>
        list.CallMember("HitTest", [new(x * 15), new(y * 15)]).Value as ListViewItem;

    private static float Read(ListViewItem item, string member)
    {
        item.TryGetProperty(member, out var value).Should().BeTrue();
        value.Type.Should().Be(Vb6Value.ValueType.Single);
        return (float)value.Value!;
    }

    private static float MetricTwips(double pixels) => (float)(Math.Truncate((pixels * 2540 + 48) / 96) * 1440 / 2540);

    [AvaloniaTheory]
    [InlineData(0L, false, false)]
    [InlineData(1L, false, false)]
    [InlineData(2L, false, false)]
    [InlineData(3L, false, false)]
    [InlineData(3L, false, true)]
    [InlineData(3L, true, false)]
    public async Task HitTest_follows_drawn_item_edges(long view, bool fullRow, bool checkboxes)
    {
        var list = await List(view, fullRow: fullRow, checkboxes: checkboxes);
        var window = Open(list);
        try
        {
            var item = list.Items.Entries[0];
            var offset = new Vector(-3, -3);
            var icon = list.GetItemIconBounds(0).Translate(offset);
            var label = list.GetItemLabelBounds(0).Translate(offset);
            if (view == 0)
            {
                Hit(list, 13, 0).Should().BeSameAs(item);
                Hit(list, 44, 19).Should().BeSameAs(item);
                Hit(list, 45, 19).Should().BeNull();
                Hit(list, 13, 20).Should().BeNull();
                Hit(list, label.Left, label.Top).Should().BeSameAs(item);
                Hit(list, Math.Ceiling(label.Right) - 1, label.Top).Should().BeSameAs(item);
                Hit(list, Math.Ceiling(label.Right), label.Top).Should().BeNull();
                Hit(list, label.Center.X, label.Bottom - 1).Should().BeSameAs(item);
                Hit(list, label.Center.X, label.Bottom).Should().BeNull();
                return;
            }

            var left = fullRow ? 0 : icon.Left;
            var right = fullRow ? 201 : label.Right;
            Hit(list, left, icon.Top).Should().BeSameAs(item);
            Hit(list, Math.Ceiling(right) - 1, icon.Top + 16).Should().BeSameAs(item);
            Hit(list, Math.Ceiling(right), icon.Top + 16).Should().BeNull();
            if (view == 3 && !fullRow)
                Hit(list, 100, icon.Top + 8).Should().BeNull();
            if (checkboxes)
            {
                // VB6 finds the item from 3 to 15 of its box in Report, at any height of the row, and the label from 18 on.
                Hit(list, 2, icon.Top + 8).Should().BeNull();
                Hit(list, 3, icon.Top).Should().BeSameAs(item);
                Hit(list, 15, icon.Top + 16).Should().BeSameAs(item);
                Hit(list, 16, icon.Top + 8).Should().BeNull();
                Hit(list, 17, icon.Top + 8).Should().BeNull();
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(0L, 21, 2, 1)]
    [InlineData(1L, 0, 0, 1)]
    [InlineData(2L, 0, 0, 1)]
    [InlineData(3L, 2, 17, 1)]
    [InlineData(3L, 2, 17, 1.5)]
    public async Task Geometry_is_Single_and_a_point_in_the_picture_finds_the_same_item(long view, int left, int top, double scaling)
    {
        var list = await List(view);
        var window = Open(list, scaling);
        try
        {
            var item = list.Items.Entries[0];
            var icon = list.GetItemIconBounds(0);
            var label = list.GetItemLabelBounds(0);
            Read(item, "Left").Should().BeApproximately(MetricTwips(left), 0.0001f);
            Read(item, "Top").Should().BeApproximately(MetricTwips(top), 0.0001f);
            var width = view switch
            {
                // Measured (#9308): 16 wider than the picture, and in List the whole column, 96 and the picture.
                0 => Math.Max(icon.Width + 16, label.Width),
                2 => 112,
                _ => label.Right - icon.Left,
            };
            // In Icon view the height counts from the cell's top, 2 pixels above the picture (measured, #9308).
            var height = view == 0 ? label.Bottom - icon.Top + 2 : 17;
            Read(item, "Width").Should().BeApproximately(MetricTwips(width), 0.0003f);
            Read(item, "Height").Should().BeApproximately(MetricTwips(height), 0.0001f);
            Hit(list, Read(item, "Left") / 15 + 8, Read(item, "Top") / 15 + 8).Should().BeSameAs(item);
        }
        finally { window.Close(); }
    }

    // VB6 SP6, #9308. Left, Top, Width and Height in pixels, then where HitTest finds the item in the line at y.
    [AvaloniaTheory]
    [InlineData(3L, false, false, 18, 17, 29, 17, 24, "3-15 18-46")]
    [InlineData(3L, true, false, 18, 17, 45, 17, 24, "3-15 18-62")]
    [InlineData(2L, true, false, 16, 0, 96, 17, 5, "0-56")]
    [InlineData(1L, true, false, 0, 0, 41, 17, 5, "0-40")]
    [InlineData(1L, false, false, 0, 0, 25, 17, 5, "0-40")]
    // Added while Checkboxes is on, a small icon is 16 wider for good.
    [InlineData(1L, true, true, 0, 0, 57, 17, 5, "0-56")]
    public async Task With_checkboxes_the_box_is_found_and_the_places_leave_it_out(long view, bool pictures, bool before, int left, int top, int width, int height, int y, string found)
    {
        var list = new VBListView { Width = 300, Height = 180 };
        list.LoadView(view);
        if (pictures)
        {
            var images = ToolbarImageListTests.Images();
            images.ImageWidth = images.ImageHeight = 16;
            list.TrySetProperty("SmallIcons", new Vb6Value((Control)images));
        }
        await list.Columns.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Column"), new(3000)]);
        list.TrySetProperty("Checkboxes", new(before));
        // 21 pixels wide in the usual font, as the first item of VB6's rows.
        var item = (ListViewItem)(await list.Items.CallAsync("Add", [Vb6Value.Missing, Vb6Value.Missing, new("Kiwi")]))!.Value.Value!;
        list.TrySetProperty("Checkboxes", new(true));
        var window = Open(list, 1);
        try
        {
            var wide = CaptionWidths.Of(HexIDE.Runtime.BuiltinTypes.VBFont.Default, "Kiwi") - 21;
            new[] { "Left", "Top", "Width", "Height" }.Select(name => Math.Round(Read(item, name) / 15))
                .Should().Equal(left, top, width + (view == 2 ? 0 : wide), height);
            var line = string.Concat(Enumerable.Range(0, 100).Select(x => Hit(list, x, y) is null ? ' ' : 'x'));
            string.Join(' ', System.Text.RegularExpressions.Regex.Matches(line, "x+").Select(run => $"{run.Index}-{run.Index + run.Length - 1 - (run.Index + run.Length > 30 ? wide : 0)}"))
                .Should().Be(found);
        }
        finally { window.Close(); }
    }

    // VB6 has a place for an item out of sight too, and it changes as the list scrolls (measured in Report, #9280).
    [AvaloniaTheory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(2L)]
    public async Task An_item_out_of_sight_has_a_place_in_the_views_without_columns(long view)
    {
        var list = await List(view, count: 60, height: 120);
        var window = Open(list);
        try
        {
            var (first, last) = (list.Items.Entries[0], list.Items.Entries[^1]);
            var before = (X: Read(last, "Left"), Y: Read(last, "Top"));
            var room = view == 2 ? (float)list.Width * 15 : 120 * 15f;
            (view == 2 ? before.X : before.Y).Should().BeGreaterThan(room, "the premise: it's out of sight");

            list.EnsureItemVisible(last);

            var after = (X: Read(last, "Left"), Y: Read(last, "Top"));
            (view == 2 ? after.X : after.Y).Should().BeLessThan(room).And.BeGreaterThanOrEqualTo(0);
            (view == 2 ? Read(first, "Left") : Read(first, "Top")).Should().BeNegative("the first one has gone out on the other side");
            Hit(list, after.X / 15 + 8, after.Y / 15 + 8).Should().BeSameAs(last);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, 2, 1)]
    [InlineData(true, 18, 1.5)]
    public async Task Report_header_and_offscreen_geometry_follow_the_wheel(bool checkboxes, int left, double scaling)
    {
        var list = await List(3, count: 12, height: 6 + 5 * 17, fullRow: true, checkboxes: checkboxes);
        var window = Open(list, scaling);
        try
        {
            var items = list.Items.Entries;
            Read(items[0], "Left").Should().BeApproximately(MetricTwips(left), 0.0001f);
            var columnWidth = list.Columns.Entries.Sum(column => Math.Round(column.Width / 15d));
            Read(items[0], "Width").Should().BeApproximately(MetricTwips(columnWidth), 0.0003f);
            Hit(list, 20, 0).Should().BeNull();
            Hit(list, 20, 1).Should().BeSameAs(items[0]);
            Hit(list, 20, 16).Should().BeSameAs(items[0]);
            Read(items[8], "Top").Should().BeApproximately(MetricTwips(9 * 17), 0.0003f);
            Hit(list, 20, 9 * 17).Should().BeNull();

            var pointer = list.TranslatePoint(new Point(30, 30), window)!.Value;
            window.MouseWheel(pointer, new Vector(0, -1));
            Dispatcher.UIThread.RunJobs();
            Read(items[0], "Top").Should().BeApproximately(MetricTwips(-34), 0.0001f);
            Read(items[8], "Top").Should().BeApproximately(MetricTwips(6 * 17), 0.0003f);
            Hit(list, 20, 1).Should().BeSameAs(items[2]);
            Hit(list, 20, 16).Should().BeSameAs(items[2]);
            var first = items[3];
            var x = (Read(first, "Left") + Read(first, "Width") / 2) / 15;
            var y = (Read(first, "Top") + Read(first, "Height") / 2) / 15;
            Hit(list, x, y).Should().BeSameAs(first);
        }
        finally { window.Close(); }
    }

    private static async Task<IReadOnlyList<Vb6Value>> Run(string body, bool pixelForm = false)
    {
        var (root, _, ctx, env) = ContainerRuntimeHarness.Spawn(pixelForm
            ? Form.Replace("   ClientWidth = 6000", "   ClientWidth = 6000\n   ScaleMode = 3") : Form);
        var window = new Window { Content = root, Width = 400, Height = 300 };
        window.Show();
        try
        {
            return await ContainerRuntimeHarness.Run(ctx, env, """
                On Error Resume Next
                ListView1.ColumnHeaders.Add , , "Name", 1500
                ListView1.ListItems.Add , , "beta"
                ListView1.FullRowSelect = True
                """ + "\n" + body, appInfo: new AppInfo(ControlLibraries: [ControlLibraries.MSComctlLib]));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("\"300\", 400")]
    [InlineData("300.7, 400.2")]
    [InlineData("Empty, 400")]
    public async Task Numeric_arguments_are_twips_even_on_a_pixel_form(string arguments)
    {
        (await Run($"Debug.Print ListView1.HitTest({arguments}).Text", pixelForm: true))
            .Should().Equal(new Vb6Value("beta"));
    }

    [AvaloniaTheory]
    [InlineData("Debug.Print ListView1.HitTest(Null, 0)", 13)]
    [InlineData("Debug.Print list.HitTest(300, 400, 0)", 450)]
    [InlineData("Call list.HitTest(300, 400, 0)", 450)]
    public async Task Measured_argument_errors_are_trappable(string statement, int error)
    {
        (await Run($"Dim list As Object\nSet list = ListView1\n{statement}\nDebug.Print Err.Number"))
            .Should().Equal(new Vb6Value((long)error));
    }

    [AvaloniaTheory]
    [InlineData("-15, 400")]
    [InlineData("300, -15")]
    [InlineData("100000, 100000")]
    [InlineData("1E20, 400")]
    [InlineData("300, 600")]
    public async Task A_point_outside_the_items_returns_Nothing(string arguments)
    {
        (await Run($"Debug.Print ListView1.HitTest({arguments}) Is Nothing")).Should().Equal(new Vb6Value(true));
    }

    [AvaloniaFact]
    public async Task Report_positions_use_container_units_and_ignore_writes()
    {
        var printed = await Run("""
            Dim item As ListItem
            Set item = ListView1.ListItems(1)
            item.Left = 50
            item.Top = 50
            Debug.Print Err.Number, TypeName(item.Top), item.Left, item.Top
            """, pixelForm: true);
        printed.Take(2).Should().Equal(new Vb6Value(0L), new Vb6Value("Single"));
        printed.Should().HaveCount(4);
        ((float)printed[2].Value!).Should().BeApproximately(MetricTwips(2) / 15, 0.0001f);
        ((float)printed[3].Value!).Should().BeApproximately(MetricTwips(17) / 15, 0.0001f);
    }

    [AvaloniaTheory]
    [InlineData("Width")]
    [InlineData("Height")]
    public async Task Geometry_sizes_are_read_only(string member)
    {
        (await Run($"ListView1.ListItems(1).{member} = 5\nDebug.Print Err.Number"))
            .Should().Equal(new Vb6Value(383L));
    }

    [AvaloniaTheory]
    [InlineData(0, "Left")]
    [InlineData(0, "Top")]
    [InlineData(1, "Left")]
    [InlineData(1, "Top")]
    public async Task Moving_an_icon_is_explicitly_deferred(int view, string member)
    {
        Func<Task> run = () => Run($"ListView1.View = {view}\nListView1.ListItems(1).{member} = 5");
        await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*" + member + "*mov*#9280*");
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Right_click_in_MouseDown_finds_the_second_item_and_misses_beside_it(double scaling)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        project.AddObjectLine(ControlLibraries.MSComctlLib.ProjectLine);
        var source = Form + "\n" + """
            Private Sub Form_Load()
                ListView1.ColumnHeaders.Add , , "Name", 1500
                ListView1.ColumnHeaders.Add , , "Details", 1500
                ListView1.ListItems.Add , , "First"
                ListView1.ListItems.Add , , "Second"
            End Sub
            Private Sub ListView1_MouseDown(Button As Integer, Shift As Integer, x As Single, y As Single)
                Dim it As ListItem
                Set it = ListView1.HitTest(x, y)
                If Not it Is Nothing Then
                    it.Selected = True
                    If Button = vbRightButton Then Debug.Print it.Text & " " & CStr(it.Selected)
                Else
                    Debug.Print "Beside"
                End If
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
        using var watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((opened, _) => window = opened);
        using var cancel = new CancellationTokenSource();
        try
        {
            _ = VBLoader.RunForm(form, cancel.Token, out _);
            Dispatcher.UIThread.RunJobs();
            window.Should().NotBeNull();
            window!.SetRenderScaling(scaling);
            var list = window.GetVisualDescendants().OfType<VBListView>().Single();
            var label = list.GetItemLabelBounds(1);
            // The debug output marks the branch that would call PopupMenu, which is still a separate runtime stub.
            RightClick(label.Center);
            errors.Should().BeEmpty();
            RightClick(new Point(140, label.Center.Y));
            errors.Should().BeEmpty();
            printed.Should().Equal("Second True", "Beside");

            void RightClick(Point local)
            {
                var point = list.TranslatePoint(local, window)!.Value;
                window.MouseDown(point, MouseButton.Right);
                window.MouseUp(point, MouseButton.Right);
                Dispatcher.UIThread.RunJobs();
            }
        }
        finally
        {
            cancel.Cancel();
            Dispatcher.UIThread.RunJobs();
            window?.Close();
            VBDebugConsole.Output -= Print;
            VBWindowContext.Faulted -= Fault;
        }
    }
}
