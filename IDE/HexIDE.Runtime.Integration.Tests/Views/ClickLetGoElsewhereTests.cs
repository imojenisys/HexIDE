using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using HexIDE.Runtime;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// Real-mouse measurements in #9302 (including its comment on #9303 and #9304), VB6 SP6 native and p-code.
public class ClickLetGoElsewhereTests
{
    private const string Toolbar = "MSComctlLib.Toolbar";
    private const string TabStrip = "MSComctlLib.TabStrip";
    private const string FlexGrid = "MSFlexGridLib.MSFlexGrid";
    private const string ListView = "MSComctlLib.ListView";
    private const string TreeView = "MSComctlLib.TreeView";
    private const string MonthView = "MSComCtl2.MonthView";
    private const string ListBox = "VB.ListBox";
    private const string Slider = "MSComctlLib.Slider";

    private const string MouseHandlers = """
        Private Sub Subject_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
            If Button = 4 Then Debug.Print "Down 4" Else Debug.Print "Down"
        End Sub
        Private Sub Subject_MouseUp(Button As Integer, Shift As Integer, X As Single, Y As Single)
            If Button = 4 Then Debug.Print "Up 4" Else Debug.Print "Up"
        End Sub
        Private Sub Subject_Click()
            Debug.Print "Click"
        End Sub
        Private Sub Subject_DblClick()
            Debug.Print "DblClick"
        End Sub
        Private Sub StartHere_LostFocus()
            Debug.Print "LostFocus"
        End Sub
        Private Sub Subject_GotFocus()
            Debug.Print "GotFocus"
        End Sub
        Private Sub Form_MouseUp(Button As Integer, Shift As Integer, X As Single, Y As Single)
            Debug.Print "FormUp " & Button & " " & X & " " & Y
        End Sub
        Private Sub Form_Click()
            Debug.Print "FormClick"
        End Sub
        """;

    private static OptionTabStopTests.Run Start(string kind, string properties = "", string load = "", string handlers = "", string? boxIn = null) =>
        OptionTabStopTests.Start($"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientWidth = 6000
               ClientHeight = 3750
               Begin VB.TextBox StartHere
                  Left = 300
                  Top = 2900
                  Width = 1200
                  Height = 300
                  TabIndex = 0
               End
               Begin {kind} Subject
                  Left = 300
                  Top = 300
                  Width = 3000
                  Height = 2100
                  TabIndex = 1
                  {properties}
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
                {load}
            End Sub
            {(boxIn is null ? MouseHandlers : MouseHandlers.ReplaceLineEndings("\n").Replace(boxIn, boxIn + "\nMsgBox \"wait\""))}
            {handlers}
            """);

    private static T Subject<T>(OptionTabStopTests.Run run) where T : Control =>
        run.Window.GetVisualDescendants().OfType<T>().Single(c => VBProps.GetName(c) == "Subject");

    private static Point At(OptionTabStopTests.Run run, Control control, double x, double y) =>
        control.TranslatePoint(new Point(x, y), run.Window)!.Value;

    private static readonly Point OnForm = new(310, 150);

    private static void Move(Window window, Point point, MouseButton button) => window.MouseMove(point, button switch
    {
        MouseButton.Left => RawInputModifiers.LeftMouseButton,
        MouseButton.Right => RawInputModifiers.RightMouseButton,
        _ => RawInputModifiers.MiddleMouseButton,
    });

    private static void Gesture(Window window, Point start, Point end, MouseButton button, Point? via = null)
    {
        window.MouseDown(start, button);
        if (via is { } middle)
            Move(window, middle, button);
        Move(window, end, button);
        window.MouseUp(end, button);
        OptionTabStopTests.Pump();
    }

    internal static void DoubleClick(Window window, Point point, MouseButton button)
    {
        // Use gesture time at the raw input boundary, as MouseEventTests does.
        var platform = window.PlatformImpl!;
        var property = platform.GetType().GetProperty("Input")!;
        var input = (Action<RawInputEventArgs>)property.GetValue(platform)!;
        var timestampProperty = typeof(RawInputEventArgs).GetProperty("Timestamp")!;
        ulong timestamp = 100;
        property.SetValue(platform, (Action<RawInputEventArgs>)(e =>
        {
            if (e is RawPointerEventArgs)
                timestampProperty.SetValue(e, timestamp);
            input(e);
        }));
        try
        {
            Gesture(window, point, point, button);
            timestamp += 100;
            Gesture(window, point, point, button);
        }
        finally { property.SetValue(platform, input); }
    }

    private static void Expect(OptionTabStopTests.Run run, string expected)
    {
        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal(expected.Split('|'));
    }

    private static OptionTabStopTests.Run StartToolbar() => Start(Toolbar, "Align = 1",
        """
        Subject.Buttons.Add , "first", "First"
        Subject.Buttons.Add , "second", "Second"
        """,
        """
        Private Sub Subject_ButtonClick(ByVal Item As MSComctlLib.Button)
            Debug.Print "Button " & Item.Index
        End Sub
        """);

    private static Point ButtonAt(OptionTabStopTests.Run run, int index)
    {
        var button = Subject<VBToolbar>(run).GetVisualDescendants().OfType<Button>().ElementAt(index);
        return At(run, button, button.Bounds.Width / 2, button.Bounds.Height / 2);
    }

    private static Point EmptyToolbarAt(OptionTabStopTests.Run run, VBToolbar bar, Point button)
    {
        var second = bar.GetVisualDescendants().OfType<Button>().ElementAt(1);
        var local = second.TranslatePoint(new Point(second.Bounds.Width + 10, second.Bounds.Height / 2), bar)!.Value;
        return At(run, bar, local.X, run.Window.TranslatePoint(button, bar)!.Value.Y);
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "form", "Down|Up")]
    [InlineData(MouseButton.Left, "second", "Down|Up|Click")]
    [InlineData(MouseButton.Left, "empty", "Down|Up|Click")]
    [InlineData(MouseButton.Left, "back", "Down|Up|Click|Button 1")]
    [InlineData(MouseButton.Right, "form", "Down|Up")]
    [InlineData(MouseButton.Right, "second", "Down|Up|Click")]
    [InlineData(MouseButton.Right, "empty", "Down|Up|Click")]
    [InlineData(MouseButton.Right, "back", "Down|Up|Click")]
    public void Toolbar_uses_the_release_point_at_150_percent(MouseButton button, string place, string expected)
    {
        using var run = StartToolbar();
        run.Window.SetRenderScaling(1.5);
        run.Window.UpdateLayout();
        var bar = Subject<VBToolbar>(run);
        var start = ButtonAt(run, 0);
        var end = place switch
        {
            "form" => OnForm,
            "second" => ButtonAt(run, 1),
            "empty" => EmptyToolbarAt(run, bar, start),
            _ => start,
        };
        Gesture(run.Window, start, end, button, place == "back" ? OnForm : null);
        Expect(run, expected);
    }

    [AvaloniaTheory]
    [InlineData(false, "Down|Up|Click|DblClick|Up")]
    [InlineData(true, "Down|Up|Click|Button 1|Button 1")]
    public void Toolbar_double_click_distinguishes_buttons_from_empty_space(bool onButton, string expected)
    {
        using var run = StartToolbar();
        var bar = Subject<VBToolbar>(run);
        var first = ButtonAt(run, 0);
        DoubleClick(run.Window, onButton ? first : EmptyToolbarAt(run, bar, first), MouseButton.Left);
        Expect(run, expected);
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "form", "Down|LostFocus|GotFocus|Up")]
    [InlineData(MouseButton.Left, "second", "Down|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Left, "empty", "Down|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Left, "back", "Down|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Right, "form", "Down|Up")]
    [InlineData(MouseButton.Right, "second", "Down|Up|Click")]
    [InlineData(MouseButton.Right, "empty", "Down|Up|Click")]
    [InlineData(MouseButton.Right, "back", "Down|Up|Click")]
    [InlineData(MouseButton.Middle, "back", "Down 4|LostFocus|GotFocus|Up 4|Click")]
    public void TabStrip_clicks_on_release_over_the_strip(MouseButton button, string place, string expected)
    {
        using var run = Start(TabStrip, load: """
            Subject.Tabs(1).Caption = "First tab"
            Subject.Tabs.Add , "second", "Second tab"
            """);
        var strip = Subject<VBTabStrip>(run);
        var start = At(run, strip, 10, 10);
        var end = place switch
        {
            "form" => OnForm,
            "second" => At(run, strip, 70, 10),
            "empty" => At(run, strip, 160, 10),
            _ => start,
        };
        Gesture(run.Window, start, end, button, place == "back" ? OnForm : null);
        Expect(run, expected);
        strip.Model.SelectedItem.Should().BeSameAs(strip.Model.Tabs[0]);
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "form", "Down|LostFocus|GotFocus|SelChange|Up")]
    [InlineData(MouseButton.Left, "second", "Down|LostFocus|GotFocus|SelChange|Up|Click")]
    [InlineData(MouseButton.Left, "back", "Down|LostFocus|GotFocus|SelChange|Up|Click")]
    [InlineData(MouseButton.Right, "form", "Down|FormUp 2 4650 2250")]
    [InlineData(MouseButton.Right, "second", "Down|Up|Click")]
    [InlineData(MouseButton.Right, "back", "Down|Up|Click")]
    public void FlexGrid_clicks_on_release_over_the_grid(MouseButton button, string place, string expected)
    {
        using var run = Start(FlexGrid, "Rows = 6\nCols = 5", handlers: """
            Private Sub Subject_SelChange()
                Debug.Print "SelChange"
            End Sub
            """);
        var grid = Subject<VBMSFlexGrid>(run);
        var start = At(run, grid, 22, 38);
        var end = place switch { "form" => OnForm, "second" => At(run, grid, 90, 38), _ => start };
        Gesture(run.Window, start, end, button, place == "back" ? OnForm : null);
        Expect(run, expected);
        (grid.Model.Row, grid.Model.Col).Should().Be(button == MouseButton.Left ? (2, 1) : (1, 1));
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "form", "Down|Item first|LostFocus|GotFocus|FormUp 1 4650 2250")]
    [InlineData(MouseButton.Left, "second", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Left, "empty", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Left, "back", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Right, "form", "Down|Item first|LostFocus|GotFocus|FormUp 2 4650 2250")]
    [InlineData(MouseButton.Right, "second", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Right, "empty", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    [InlineData(MouseButton.Right, "back", "Down|Item first|LostFocus|GotFocus|Up|Click")]
    public void ListView_selects_on_press_and_sends_MouseUp_where_measured(MouseButton button, string place, string expected)
    {
        using var run = Start(ListView, "View = 3", """
            Subject.ColumnHeaders.Add , , "Column", 1900
            Subject.ListItems.Add , "first", "First item"
            Subject.ListItems.Add , "second", "Second item"
            """, """
            Private Sub Subject_ItemClick(ByVal Item As MSComctlLib.ListItem)
                Debug.Print "Item " & Item.Key
            End Sub
            """);
        var list = Subject<VBListView>(run);
        var start = At(run, list, 25, 27);
        var end = place switch
        {
            "form" => OnForm,
            "second" => At(run, list, 25, 45),
            "empty" => At(run, list, 25, 90),
            _ => start,
        };
        Gesture(run.Window, start, end, button, place == "back" ? OnForm : null);
        Expect(run, expected);
        list.SelectedItem.Should().BeSameAs(list.Items.Entries[0]);
    }

    private static OptionTabStopTests.Run StartTree(bool children = false) => Start(TreeView, "LabelEdit = 1", $"""
        Subject.Nodes.Add , , "first", "First node"
        Subject.Nodes.Add , , "second", "Second node"
        {(children ? """Subject.Nodes.Add "first", 4, "child", "Child node" """ : "")}
        """, """
        Private Sub Subject_NodeClick(ByVal Node As MSComctlLib.Node)
            Debug.Print "Node " & Node.Key
        End Sub
        Private Sub Subject_Expand(ByVal Node As MSComctlLib.Node)
            Debug.Print "Expand"
        End Sub
        """);

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "same", "Node first|Up|Click")]
    [InlineData(MouseButton.Left, "two", "Node first|Up|Click")]
    [InlineData(MouseButton.Left, "six", "Node first")]
    [InlineData(MouseButton.Left, "second", "Node second")]
    [InlineData(MouseButton.Left, "empty", "")]
    [InlineData(MouseButton.Left, "form", "FormUp 1 4650 2250")]
    [InlineData(MouseButton.Left, "back", "Node first")]
    [InlineData(MouseButton.Right, "same", "Node first|Up|Click")]
    [InlineData(MouseButton.Right, "two", "Node first|Up|Click")]
    [InlineData(MouseButton.Right, "six", "Node first")]
    [InlineData(MouseButton.Right, "second", "Node second")]
    [InlineData(MouseButton.Right, "empty", "")]
    [InlineData(MouseButton.Right, "form", "FormUp 2 4650 2250")]
    [InlineData(MouseButton.Right, "back", "Node first")]
    public void TreeView_chooses_on_release_and_counts_a_short_move_as_a_click(MouseButton button, string place, string expected)
    {
        using var run = StartTree();
        if (place is "two" or "six")
        {
            run.Window.SetRenderScaling(1.5);
            run.Window.UpdateLayout();
        }
        var tree = Subject<VBTreeView>(run);
        var start = At(run, tree, 10, 10);
        var end = place switch
        {
            "form" => OnForm,
            "second" => At(run, tree, 10, 26),
            "empty" => At(run, tree, 10, 70),
            "two" => start + new Vector(2 / run.Window.RenderScaling, 0),
            "six" => start + new Vector(6 / run.Window.RenderScaling, 0),
            _ => start,
        };
        run.Window.MouseDown(start, button);
        OptionTabStopTests.Pump();
        var whileHeld = run.Printed.ToArray();
        var heldSelection = tree.Nodes.SelectedItem;
        run.Printed.Clear();
        if (place == "back")
            Move(run.Window, OnForm, button);
        Move(run.Window, end, button);
        run.Window.MouseUp(end, button);
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        using var scope = new AwesomeAssertions.Execution.AssertionScope();
        whileHeld.Should().Equal("Down", "LostFocus", "GotFocus");
        heldSelection.Should().BeNull();
        run.Printed.Should().Equal(expected.Length == 0 ? [] : expected.Split('|'));
        tree.Nodes.SelectedItem.Should().BeSameAs(place is "empty" or "form" ? null
            : tree.Nodes.Roots[place == "second" ? 1 : 0]);
    }

    // A box that opens while the button is held takes the release. The node is chosen all the same, once (after MouseDown's box measured, #9108; with GotFocus' reasoned).
    [AvaloniaTheory]
    [InlineData("MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)")]
    [InlineData("GotFocus()")]
    public void TreeView_chooses_once_where_a_box_took_the_release(string handler)
    {
        var boxes = new List<Window>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => { if (window.Content is HexIDE.Runtime.Dialogs.MessageBox) boxes.Add(window); });
        using var run = Start(TreeView, "LabelEdit = 1", """Subject.Nodes.Add , , "first", "First node" """, $"""
            Private Sub Subject_NodeClick(ByVal Node As MSComctlLib.Node)
                Debug.Print "Node " & Node.Key
            End Sub
            """, boxIn: $"Private Sub Subject_{handler}");
        var tree = Subject<VBTreeView>(run);
        run.Window.MouseDown(At(run, tree, 10, 10), MouseButton.Left);
        OptionTabStopTests.Pump();
        if (handler.StartsWith("MouseDown", StringComparison.Ordinal))
            tree.Nodes.SelectedItem.Should().BeNull("the program's MouseDown isn't through yet");

        ((Control)boxes.Single().Content!).GetVisualDescendants().OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Count(line => line == "Node first").Should().Be(1);
        run.Printed.Should().NotContain("Up").And.NotContain("Click");
        tree.Nodes.SelectedItem.Should().BeSameAs(tree.Nodes.Roots[0]);
    }

    [AvaloniaTheory]
    [InlineData("empty", MouseButton.Left, "Down|LostFocus|GotFocus|Up|Click|DblClick|Up")]
    [InlineData("leaf", MouseButton.Left, "Down|LostFocus|GotFocus|Node first|Up|Click|DblClick|Up")]
    [InlineData("leaf", MouseButton.Right, "Down|LostFocus|GotFocus|Node first|Up|Click|DblClick|Up")]
    [InlineData("parent", MouseButton.Left, "Down|LostFocus|GotFocus|Node first|Up|Click|Expand|DblClick|Up")]
    public void TreeView_double_clicks_empty_space_and_leaves_without_expanding_them(string place, MouseButton button, string expected)
    {
        using var run = StartTree(place == "parent");
        var tree = Subject<VBTreeView>(run);
        DoubleClick(run.Window, At(run, tree, 10, place == "empty" ? 70 : 10), button);
        Expect(run, expected);
    }

    private static OptionTabStopTests.Run StartCalendar() => Start(MonthView, "CurrentDate = 37046", """
        Subject.Value = #6/4/2001#
        Subject.StartOfWeek = 1
        """, """
        Private Sub Subject_SelChange(ByVal StartDate As Date, ByVal EndDate As Date, Cancel As Boolean)
            Debug.Print "SelChange " & Day(StartDate)
        End Sub
        Private Sub Subject_DateClick(ByVal DateClicked As Date)
            Debug.Print "Date " & Day(DateClicked)
        End Sub
        Private Sub Subject_DateDblClick(ByVal DateClicked As Date)
            Debug.Print "DateDblClick " & Day(DateClicked)
        End Sub
        """);

    private static Point DayAt(OptionTabStopTests.Run run, VBMonthView calendar, int day)
    {
        // In June 2001 the Sunday-start grid starts on May 27.
        var cell = day + 4;
        return At(run, calendar, (cell % 7 + 0.5) * calendar.Bounds.Width / 7,
            (2 + cell / 7 + 0.5) * calendar.Bounds.Height / 8);
    }

    [AvaloniaTheory]
    [InlineData(MouseButton.Left, "form", "Down|LostFocus|GotFocus|Up", 4)]
    [InlineData(MouseButton.Left, "second", "Down|LostFocus|GotFocus|Up|Click|SelChange 13|Date 13", 13)]
    [InlineData(MouseButton.Left, "empty", "Down|LostFocus|GotFocus|Up|Click", 4)]
    [InlineData(MouseButton.Left, "back", "Down|LostFocus|GotFocus|Up|Click|SelChange 12|Date 12", 12)]
    [InlineData(MouseButton.Left, "selected", "Down|LostFocus|GotFocus|Up|Click|Date 4", 4)]
    [InlineData(MouseButton.Right, "form", "Down|Up", 4)]
    [InlineData(MouseButton.Right, "second", "Down|Up|Click", 4)]
    [InlineData(MouseButton.Right, "empty", "Down|Up|Click", 4)]
    [InlineData(MouseButton.Right, "back", "Down|Up|Click", 4)]
    [InlineData(MouseButton.Middle, "back", "Down 4|Up 4|Click", 4)]
    public void MonthView_uses_the_day_at_release_and_raises_SelChange_for_a_change(MouseButton button, string place, string expected, int day)
    {
        using var run = StartCalendar();
        var calendar = Subject<VBMonthView>(run);
        var start = DayAt(run, calendar, place == "selected" ? 4 : 12);
        var end = place switch
        {
            "form" => OnForm,
            "second" => DayAt(run, calendar, 13),
            "empty" => At(run, calendar, calendar.Bounds.Width / 2, calendar.Bounds.Height / 5),
            _ => start,
        };
        Gesture(run.Window, start, end, button, place == "back" ? OnForm : null);
        Expect(run, expected);
        calendar.TryGetProperty("Value", out var value).Should().BeTrue();
        ((VbDate)value.Value!).Instant.Should().Be(new DateTime(2001, 6, day));
    }

    [AvaloniaFact]
    public void MonthView_keeps_SelChange_on_the_second_release_of_a_double_click()
    {
        using var run = StartCalendar();
        var calendar = Subject<VBMonthView>(run);
        DoubleClick(run.Window, DayAt(run, calendar, 12), MouseButton.Left);
        Expect(run, "Down|LostFocus|GotFocus|Up|Click|SelChange 12|Date 12|DblClick|DateDblClick 12|Up|SelChange 12|Date 12");
    }

    [AvaloniaTheory]
    [InlineData("empty", MouseButton.Left, "Down|LostFocus|GotFocus|Up|Up")]
    [InlineData("item", MouseButton.Right, "Down|Up|Up")]
    [InlineData("item", MouseButton.Left, "Down|LostFocus|GotFocus|Click|Up|DblClick|Up")]
    public void ListBox_double_click_requires_a_left_press_on_an_item(string place, MouseButton button, string expected)
    {
        using var run = Start(ListBox, load: """Subject.AddItem "First item" """);
        var list = Subject<VBListBox>(run);
        DoubleClick(run.Window, At(run, list, 15, place == "empty" ? 70 : 8), button);
        Expect(run, expected);
    }

    [AvaloniaTheory]
    [InlineData(55, 5, false)]
    [InlineData(5, 70, false)]
    [InlineData(195, 70, false)]
    [InlineData(55, 70, true)]
    public void Slider_paging_starts_only_in_the_channel(double x, double y, bool inChannel)
    {
        using var run = Start(Slider, "Min = 0\nMax = 100\nValue = 50\nLargeChange = 10", handlers: """
            Private Sub Subject_Scroll()
                Debug.Print "Scroll"
            End Sub
            Private Sub Subject_Change()
                Debug.Print "Change"
            End Sub
            """);
        var slider = Subject<VBSlider>(run);
        var point = At(run, slider, x, y);
        Gesture(run.Window, point, point, MouseButton.Left);
        Expect(run, inChannel ? "Down|Scroll|LostFocus|GotFocus|Up|Click|Change" : "Down|LostFocus|GotFocus|Up|Click");
        slider.Value.Should().Be(inChannel ? 40 : 50);
    }
}
