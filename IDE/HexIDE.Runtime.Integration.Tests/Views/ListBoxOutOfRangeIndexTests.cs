using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #9202, supervisor comment: VB6 SP6 native and p-code, on loaded and shown forms, with real keys and clicks.
public class ListBoxOutOfRangeIndexTests : WindowTestFixture
{
    private const int Checkboxes = 0;
    private const string Fill = "For i = 0 To count - 1\nList1.AddItem \"i\" & i\nNext\n";

    private sealed class Recorder : Decorator, IModuleExecutionRoot
    {
        internal required VBListBox List { get; init; }
        internal List<int> Clicks { get; } = [];
        internal int Scrolls { get; private set; }
        public void ExecuteSub(string name, IReadOnlyList<Vb6Value>? args = null)
        {
            if (name == "List1_Click") Clicks.Add(List.ListIndex);
            if (name == "List1_Scroll") Scrolls++;
        }
    }

    private sealed record Loaded(Window Window, Recorder Recorder, ModuleExecutionContext Context, ExecutionEnvironment Environment)
    {
        internal VBListBox List => Recorder.List;
        internal async Task<object?[]> Run(string code) =>
            (await ContainerRuntimeHarness.Run(Context, Environment, code.ReplaceLineEndings("\r\n")))
                .Select(v => v.Value).ToArray();
    }

    private static string Form(int mode, bool plain = false) => $$"""
        VERSION 5.00
        Begin VB.Form Form1
           Begin VB.ListBox List1
              Width = 2400
              Height = 900
              MultiSelect = {{mode}}
              Style = {{(mode == Checkboxes && !plain ? 1 : 0)}}
           End
        End
        Attribute VB_Name = "Form1"
        """;

    private static async Task<Loaded> Start(int mode, int count = 0, bool shown = false, bool plain = false)
    {
        var (root, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(Form(mode, plain).ReplaceLineEndings("\r\n"));
        var recorder = new Recorder { Child = root, List = (VBListBox)ContainerRuntimeHarness.Child(canvas, "List1") };
        var window = new Window { Content = recorder, Width = 400, Height = 300 };
        ContainerRuntimeHarness.MergeAppResources(window);
        var run = new Loaded(window, recorder, ctx, env);
        if (shown)
            window.Show();
        if (count > 0)
            await run.Run($"count = {count}\n" + Fill);
        if (shown)
            Dispatcher.UIThread.RunJobs();
        return run;
    }

    public static TheoryData<int, bool, int, int> IntegerPositions()
    {
        var rows = new TheoryData<int, bool, int, int>();
        foreach (var mode in new[] { 1, 2, Checkboxes })
        foreach (var shown in new[] { false, true })
        foreach (var count in new[] { 0, 2 })
        foreach (var index in new[] { 0, 5, -2, 32767, -32768 })
            rows.Add(mode, shown, count, index);
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(IntegerPositions))]
    public async Task Integer_positions_read_back_and_Click_runs_once_inside_a_changed_assignment(int mode, bool shown, int count, int index)
    {
        var run = await Start(mode, count, shown);
        var result = mode == Checkboxes && count == 0 ? -1 : index;
        (await run.Run($"On Error Resume Next\nList1.ListIndex = {index}\nDebug.Print Err.Number\nDebug.Print List1.ListIndex"))
            .Should().Equal(0L, result);
        run.Recorder.Clicks.Should().Equal(index == 0 ? [] : [result]);
        run.Recorder.Clicks.Clear();

        (await run.Run($"On Error Resume Next\nList1.ListIndex = {index}\nDebug.Print Err.Number\nDebug.Print List1.ListIndex"))
            .Should().Equal(0L, result);
        run.Recorder.Clicks.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task An_empty_list_can_restore_its_own_index(int mode)
    {
        var run = await Start(mode);
        (await run.Run("""
            On Error Resume Next
            List1.ListIndex = List1.ListIndex
            Debug.Print Err.Number
            Debug.Print List1.ListIndex
            """)).Should().Equal(0L, 0);
        run.Recorder.Clicks.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(1, 1, 0)]
    [InlineData(2, 1, 0)]
    [InlineData(Checkboxes, -1, -1)]
    public async Task Click_runs_between_statements_and_empty_Clear_keeps_the_position(int mode, int assigned, int reset)
    {
        var printed = await ContainerRuntimeHarness.RunSubMain(Form(mode) + """

            Private Sub Form_Load()
                On Error Resume Next
                Debug.Print "before"
                List1.ListIndex = 1
                Debug.Print Err.Number
                List1.Clear
                List1.ListIndex = 1
                List1.ListIndex = 0
                Debug.Print "after"
            End Sub

            Private Sub List1_Click()
                Debug.Print "Click " & List1.ListIndex
            End Sub
            """, """
            Sub Main()
                Load Form1
                Unload Form1
            End Sub
            """);

        printed.Select(v => v.Value).Should().Equal("before", $"Click {assigned}", 0L, $"Click {reset}", "after");
    }

    public static TheoryData<int, int, string, int, int> Conversions()
    {
        var rows = new TheoryData<int, int, string, int, int>();
        foreach (var mode in new[] { 1, 2, Checkboxes })
        foreach (var binding in new[] { 0, 1, 2 })
        {
            rows.Add(mode, binding, "\"5\"", 5, 0);
            rows.Add(mode, binding, "2.5", 2, 0);
            rows.Add(mode, binding, "Empty", 0, 0);
            rows.Add(mode, binding, "40000", 0, 6);
            rows.Add(mode, binding, "\"x\"", 0, 13);
            // The oracle's true-null-and-a-date-into-a-member-through-an-object.md distinguishes early and late.
            rows.Add(mode, binding, "Null", 0, binding == 0 ? 94 : 13);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Conversions))]
    public async Task ListIndex_converts_as_Integer_in_early_and_late_bound_assignments(int mode, int binding, string value, int index, int error)
    {
        var run = await Start(mode, 2);
        var assignment = binding switch
        {
            0 => $"List1.ListIndex = {value}",
            1 => $"Dim obj As Object\nSet obj = List1\nobj.ListIndex = {value}",
            _ => $"CallByName List1, \"ListIndex\", vbLet, {value}"
        };
        (await run.Run($"On Error Resume Next\n{assignment}\nDebug.Print Err.Number\nDebug.Print List1.ListIndex"))
            .Should().Equal((long)error, index);
        run.Recorder.Clicks.Should().Equal(index == 0 ? [] : [index]);
    }

    public static TheoryData<int, int> OutsideIndices()
    {
        var rows = new TheoryData<int, int>();
        foreach (var mode in new[] { 1, 2, Checkboxes })
        foreach (var index in new[] { 5, -2 })
            rows.Add(mode, index);
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(OutsideIndices))]
    public async Task Text_and_List_are_empty_but_Selection_and_ItemData_require_an_item(int mode, int index)
    {
        var run = await Start(mode, 2);
        (await run.Run($$"""
            List1.Selected(1) = True
            List1.ListIndex = {{index}}
            On Error Resume Next
            Debug.Print List1.Text
            Debug.Print List1.List(List1.ListIndex)
            v = List1.Selected(List1.ListIndex)
            Debug.Print Err.Number
            Err.Clear
            v = List1.ItemData(List1.ListIndex)
            Debug.Print Err.Number
            Err.Clear
            List1.Selected(List1.ListIndex) = True
            Debug.Print Err.Number
            Debug.Print List1.SelCount
            Debug.Print List1.Selected(1)
            """)).Should().Equal("", "", 381L, 381L, 381L, 1, true);
        run.Recorder.Clicks.Should().Equal(1, index);
    }

    private static void FitFourRows(Loaded run)
    {
        _ = run.List.TopIndex;
        var list = run.List;
        var height = list.ContainerFromIndex(0)!.Bounds.Height;
        list.Height += 4 * height - list.Scroll!.Viewport.Height;
        if (!run.Window.IsVisible)
        {
            list.Measure(new Size(list.Width, list.Height));
            list.Arrange(new Rect(list.Bounds.Position, list.DesiredSize));
        }
        list.UpdateLayout();
        list.Scroll.Viewport.Height.Should().BeApproximately(4 * height, 0.01);
    }

    public static TheoryData<int, bool, int, int> ScrollPositions()
    {
        var rows = new TheoryData<int, bool, int, int>();
        foreach (var mode in new[] { 1, 2 })
        foreach (var shown in new[] { false, true })
        foreach (var (index, top) in new[] { (60, 56), (100, 56), (32767, 56), (-1, 0), (-2, 0), (5, 5), (31, 30), (34, 31), (59, 56) })
            rows.Add(mode, shown, index, top);
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ScrollPositions))]
    public async Task Code_scrolls_the_row_into_view_or_stops_at_the_end_of_the_list(int mode, bool shown, int index, int top)
    {
        var run = await Start(mode, 60, shown);
        FitFourRows(run);
        await run.Run("List1.TopIndex = 30");
        run.List.TopIndex.Should().Be(30);
        (await run.Run($"List1.ListIndex = {index}\nDebug.Print List1.TopIndex\nDebug.Print List1.ListIndex"))
            .Should().Equal(top, index);
        if (!shown)
            run.Window.Show();
        Dispatcher.UIThread.RunJobs();
        run.List.TopIndex.Should().Be(top);
        run.Recorder.Clicks.Should().Equal(index);
        run.Recorder.Scrolls.Should().Be(1);
    }

    [AvaloniaFact]
    public async Task Ordinary_list_keeps_its_top_row_when_deselected()
    {
        var run = await Start(0, 60, shown: true, plain: true);
        FitFourRows(run);
        (await run.Run("List1.ListIndex = 31\nList1.TopIndex = 30\nList1.ListIndex = -1\nDebug.Print List1.TopIndex"))
            .Should().Equal(30);
    }

    public static TheoryData<int, int, string, string, int, bool> ItemEdits()
    {
        var rows = new TheoryData<int, int, string, string, int, bool>();
        foreach (var mode in new[] { 1, 2, Checkboxes })
        foreach (var position in new[] { 9, -2, -1 })
        {
            var index = position.ToString(System.Globalization.CultureInfo.InvariantCulture);
            rows.Add(mode, 4, index, "List1.AddItem \"z\"", position, false);
            rows.Add(mode, 4, index, "List1.AddItem \"z\", 0", position, false);
            for (var item = 0; item < 4; item++)
                rows.Add(mode, 4, index, $"List1.RemoveItem {item}", position == 9 ? 2 : position, false);
            rows.Add(mode, 4, index, "List1.Clear", mode == Checkboxes ? -1 : 0, false);
            rows.Add(mode, 0, index, "List1.Clear", mode == Checkboxes ? -1 : position, false);
            rows.Add(mode, 0, index, "List1.AddItem \"z\"", 0, false);
            rows.Add(mode, 4, index, "List1.Selected(1) = True", 1, true);
            rows.Add(mode, 4, index, "List1.Text = \"i2\"", position, true);
            rows.Add(mode, 4, index, "List1.List(1) = \"q\"", position == 9 && mode == 2 ? 2 : position, false);
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(ItemEdits))]
    public async Task The_next_edit_uses_the_measured_position_and_Click_rule(
        int mode, int count, string position, string statement, int expected, bool click)
    {
        var run = await Start(mode, count);
        await run.Run($"List1.ListIndex = {position}");
        run.Recorder.Clicks.Clear();
        (await run.Run($"{statement}\nDebug.Print List1.ListIndex")).Should().Equal(expected);
        run.Recorder.Clicks.Should().Equal(click ? [expected] : []);
    }

    private static readonly Key[] Navigation = [Key.Down, Key.Up, Key.End, Key.PageUp, Key.PageDown, Key.Space, Key.Home, Key.I];

    public static TheoryData<int, int, int, Key, int> NavigationFromOutside()
    {
        var rows = new TheoryData<int, int, int, Key, int>();
        foreach (var mode in new[] { 1, 2 })
        foreach (var (count, index) in new[] { (2, 5), (60, 100), (60, -2), (60, -1) })
        foreach (var key in Navigation)
        {
            var expected = key switch
            {
                Key.Home or Key.I => 0,
                Key.End => count - 1,
                _ when index >= count => count - 1,
                Key.PageDown => index + 3,
                _ => 0
            };
            rows.Add(mode, count, index, key, expected);
        }
        return rows;
    }

    private static void Press(Loaded run, Key key)
    {
        run.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        if (key == Key.I)
            run.Window.KeyTextInput("i");
        run.Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    [AvaloniaTheory]
    [MemberData(nameof(NavigationFromOutside))]
    public async Task A_key_on_a_shown_list_moves_the_focus_to_an_item_and_raises_one_Click(
        int mode, int count, int index, Key key, int expected)
    {
        var run = await Start(mode, count, shown: true);
        FitFourRows(run);
        run.List.Focus().Should().BeTrue();
        await run.Run($"List1.ListIndex = {index}");
        run.Recorder.Clicks.Clear();

        Press(run, key);

        run.List.ListIndex.Should().Be(expected);
        run.Recorder.Clicks.Should().Equal(expected);
        if (mode == 1 && key == Key.Space)
            run.List.IsItemSelected(expected).Should().BeTrue();
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Keys_on_an_empty_list_keep_its_outside_index(int mode)
    {
        var run = await Start(mode, shown: true);
        run.List.Focus().Should().BeTrue();
        await run.Run("List1.ListIndex = 5");
        run.Recorder.Clicks.Clear();

        foreach (var key in Navigation)
            Press(run, key);

        run.List.ListIndex.Should().Be(5);
        run.Recorder.Clicks.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(1, 5)]
    [InlineData(2, 5)]
    [InlineData(1, -2)]
    [InlineData(2, -2)]
    public async Task Pointer_click_on_an_item_replaces_the_outside_index(int mode, int index)
    {
        var run = await Start(mode, 2, shown: true);
        await run.Run($"List1.ListIndex = {index}");
        run.Recorder.Clicks.Clear();
        var row = run.List.ContainerFromIndex(0)!;
        var point = row.TranslatePoint(new Point(row.Bounds.Width / 2, row.Bounds.Height / 2), run.Window)!.Value;

        run.Window.MouseDown(point, MouseButton.Left);
        run.Window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();

        run.List.ListIndex.Should().Be(0);
        run.Recorder.Clicks.Should().Equal(0);
    }
}
