using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using HexIDE.Runtime.Running;
using static HexIDE.Runtime.Integration.Tests.Views.MDIChildRuntimeTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class MDIArrangeUnloadTests
{
    // VB6 SP6 (native and p-code), an-mdi-form-and-its-child-at-run-time.md, "Arrange".
    [AvaloniaTheory]
    [InlineData("vbTileHorizontal", false, "0|3960|8940|1980", "0|1980|8940|1980", "0|0|8940|1980", "321")]
    [InlineData("vbTileVertical", false, "5940|0|2970|5940", "2970|0|2970|5940", "0|0|2970|5940", "321")]
    [InlineData("vbCascade", false, "0|0|6990|3990", "390|390|6990|3990", "780|780|6990|3990", "123")]
    [InlineData("vbTileHorizontal", true, "0|5520|2400|420", "0|2760|8940|2760", "0|0|8940|2760", "32")]
    [InlineData("vbTileVertical", true, "0|5520|2400|420", "4470|0|4470|5520", "0|0|4470|5520", "32")]
    [InlineData("vbCascade", true, "0|5520|2400|420", "0|0|7380|3960", "390|390|7380|3960", "23")]
    [InlineData("vbArrangeIcons", true, "0|5520|2400|420", "390|390|6990|3990", "780|780|6990|3990", "")]
    public void Arrange_places_children_and_raises_Resize_inside_the_statement(string mode, bool minimize,
        string form1, string form2, string form3, string resizeOrder)
    {
        // Start cascade from the preceding vertical tile, so resizing is observable.
        var before = mode == "vbCascade" ? minimize ? """
            Form2.Move 4470, 0, 4470, 5520
            Form3.Move 0, 0, 4470, 5520
            """ : """
            Form1.Move 5940, 0, 2970, 5940
            Form2.Move 2970, 0, 2970, 5940
            Form3.Move 0, 0, 2970, 5940
            """ : "";
        var run = Run($"""
            {ShowThree}
            {(minimize ? "Form1.WindowState = vbMinimized" : "")}
            {before}
            DoEvents
            Debug.Print "before Arrange"
            MDIForm1.Arrange {mode}
            Debug.Print "after Arrange"
            DoEvents
            {Bounds("Form1")}
            {Bounds("Form2")}
            {Bounds("Form3")}
            Debug.Print MDIForm1.ActiveForm.Name
            """, thirdChild: true, mdiClientWidth: 9000, mdiClientHeight: 6000);

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "before Arrange").Should().Equal(
            ["before Arrange", .. resizeOrder.Select(child => $"Form{child} Resize"), "after Arrange", form1, form2, form3, "Form3"]);
    }

    [AvaloniaFact]
    public void Vertical_tile_leaves_odd_pixels_at_the_far_edge_and_ignores_hidden_children()
    {
        // The Arrange oracle's vertical tile leaves a two-pixel remainder. This checks one odd pixel and #7850's hidden-child policy.
        // #7839 measured the 8955-twip workspace. Compare the hidden child's readback directly before and after arranging.
        var run = Run($"""
            {ShowThree}
            Form2.Hide
            DoEvents
            {Bounds("Form2")}
            Debug.Print "before Arrange"
            MDIForm1.Arrange vbTileVertical
            Debug.Print "after Arrange"
            {Bounds("Form1")}
            {Bounds("Form2")}
            {Bounds("Form3")}
            Debug.Print MDIForm1.ActiveForm.Name
            """, thirdChild: true, mdiClientWidth: 9010, mdiClientHeight: 6010);

        run.Errors.Should().BeEmpty();
        var hiddenBounds = run.Log.TakeWhile(line => line != "before Arrange").Last();
        run.Log.SkipWhile(line => line != "before Arrange").Should().Equal("before Arrange", "Form3 Resize",
            "Form1 Resize", "after Arrange", "4470|0|4470|5955", hiddenBounds, "0|0|4470|5955", "Form3");
    }

    [AvaloniaFact]
    public void Arrange_rejects_mode_four_without_moving_a_child()
    {
        var run = Run($"""
            {ShowThree}
            DoEvents
            On Error Resume Next
            Debug.Print "before Arrange"
            MDIForm1.Arrange 4
            Debug.Print CStr(Err.Number)
            {Bounds("Form1")}
            {Bounds("Form2")}
            {Bounds("Form3")}
            Debug.Print MDIForm1.ActiveForm.Name
            """, thirdChild: true, mdiClientWidth: 9000, mdiClientHeight: 6000);

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "before Arrange").Should().Equal("before Arrange", "5",
            "0|0|6990|3990", "390|390|6990|3990", "780|780|6990|3990", "Form3");
    }

    // VB6 SP6, native and p-code, 2026-12-31, in the same 8940 by 5940 workspace. Each child as its number and Left, Top, Width and Height, in the order of their Resize.
    [AvaloniaTheory]
    [InlineData(4, "vbTileHorizontal", "4: 0,0,4470,2970 | 3: 0,2970,4470,2970 | 2: 4470,0,4470,2970 | 1: 4470,2970,4470,2970")]
    [InlineData(4, "vbTileVertical", "4: 0,0,4470,2970 | 3: 0,2970,4470,2970 | 2: 4470,0,4470,2970 | 1: 4470,2970,4470,2970")]
    [InlineData(5, "vbTileHorizontal", "5: 0,0,4470,2970 | 4: 0,2970,4470,2970 | 3: 4470,0,4470,1980 | 2: 4470,1980,4470,1980 | 1: 4470,3960,4470,1980")]
    [InlineData(5, "vbTileVertical", "5: 0,0,4470,2970 | 4: 0,2970,4470,2970 | 3: 4470,0,4470,1980 | 2: 4470,1980,4470,1980 | 1: 4470,3960,4470,1980")]
    public void Four_children_and_more_share_columns(int children, string mode, string expected) =>
        Arranged(children, "", "MDIForm1.Arrange " + mode).Should().Equal(expected.Split(" | "));

    // The second of three was chosen last, so it's the first tile and the last of the cascade.
    [AvaloniaTheory]
    [InlineData("vbTileHorizontal", "2: 0,0,8940,1980 | 3: 0,1980,8940,1980 | 1: 0,3960,8940,1980")]
    [InlineData("vbCascade", "1: 0,0,6990,3990 | 3: 390,390,6990,3990 | 2: 780,780,6990,3990")]
    public void Arrange_goes_by_which_child_is_in_front(string mode, string expected) =>
        Arranged(3, "Ch(2).SetFocus: MDIForm1.Arrange vbTileVertical", "MDIForm1.Arrange " + mode).Should().Equal(expected.Split(" | "));

    [AvaloniaTheory]
    [InlineData("vbTileHorizontal", "4: 0,0,4470,1980 | 7: 0,1980,4470,1980 | 6: 0,3960,4470,1980 | 5: 4470,0,4470,1485 | 3: 4470,1485,4470,1485 | 2: 4470,2970,4470,1485 | 1: 4470,4455,4470,1485")]
    [InlineData("vbTileVertical", "4: 0,0,2970,2970 | 7: 0,2970,2970,2970 | 6: 2970,0,2970,2970 | 5: 2970,2970,2970,2970 | 3: 5940,0,2970,1980 | 2: 5940,1980,2970,1980 | 1: 5940,3960,2970,1980")]
    public void Seven_children_take_three_columns_only_as_vertical_tiles(string mode, string expected) =>
        Arranged(7, "Ch(4).SetFocus" + (mode == "vbTileVertical" ? ": MDIForm1.Arrange vbTileHorizontal" : ""), "MDIForm1.Arrange " + mode).Should().Equal(expected.Split(" | "));

    // With the bars the workspace read 6450 by 4095, and the tiles take them away.
    [AvaloniaTheory]
    [InlineData("vbTileHorizontal", "3: 0,0,6705,1440 | 2: 0,1440,6705,1440 | 1: 0,2880,6705,1440")]
    [InlineData("vbTileVertical", "3: 0,0,2235,4350 | 2: 2235,0,2235,4350 | 1: 4470,0,2235,4350")]
    public void Arrange_takes_the_room_of_the_scroll_bars_too(string mode, string expected) =>
        Arranged(3, "MDIForm1.Arrange vbTileHorizontal: MDIForm1.Width = 7000: MDIForm1.Height = 5000", "MDIForm1.Arrange " + mode).Should().Equal(expected.Split(" | "));

    [AvaloniaTheory]
    [InlineData("\"1\"", 0)]
    [InlineData("1.6", 0)]
    [InlineData("\"a\"", 13)]
    [InlineData("Null", 13)]
    [InlineData("True", 5)]
    [InlineData("", 450)]
    [InlineData("1, 2", 450)]
    public void Arrange_takes_its_argument_as_VB6_does(string argument, int error)
    {
        var run = Run($"""
            Dim o As Object
            Form1.Show
            Set o = MDIForm1
            On Error Resume Next
            o.Arrange {argument}
            Debug.Print "error " & Err.Number
            """);

        run.Errors.Should().BeEmpty();
        run.Log.Should().Contain($"error {error}");
    }

    // They lie side by side, and the one that was minimized first is the active one.
    [AvaloniaFact]
    public void Several_minimized_children_lie_side_by_side()
    {
        var run = Run($"""
            {ShowThree}
            DoEvents
            Form1.WindowState = vbMinimized
            Form2.WindowState = vbMinimized
            Form3.WindowState = vbMinimized
            DoEvents
            MDIForm1.Arrange vbArrangeIcons
            MDIForm1.Arrange vbCascade
            {Bounds("Form1")}
            {Bounds("Form2")}
            {Bounds("Form3")}
            Debug.Print MDIForm1.ActiveForm.Name
            """, thirdChild: true, mdiClientWidth: 9000, mdiClientHeight: 6000);

        run.Errors.Should().BeEmpty();
        run.Log.TakeLast(4).Should().Equal("0|5520|2400|420", "2400|5520|2400|420", "4800|5520|2400|420", "Form1");
    }

    // How a program closes all children. TypeOf said False for the MDI form, which went with them.
    [AvaloniaFact]
    public void An_MDI_form_is_an_MDIForm()
    {
        var run = Run("""
            Dim f As Form, o As Object
            Form1.Show
            Form2.Show
            For Each f In Forms
                Debug.Print f.Name & " " & (TypeOf f Is MDIForm) & " " & (TypeOf f Is VB.MDIForm) & " " & (TypeOf f Is Form) & " " & (TypeOf f Is VB.Form) _
                    & " " & (TypeOf f Is Object) & " " & (TypeOf f Is Control) & " " & (TypeOf f Is VB.Control) & " " & (TypeOf f Is MDIForm1) & " " & (TypeOf f Is Form1)
                If Not TypeOf f Is MDIForm Then Unload f
            Next
            Set o = MDIForm1
            Debug.Print Forms.Count & " " & (TypeOf o Is MDIForm) & " " & (TypeOf MDIForm1 Is MDIForm)
            """);

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("MDIForm1 True True True True True False False True False", "Form1 False False True True True False False False True",
            "Form2 False False True True True False False False False", "1 True True");
    }

    private static IEnumerable<string> Arranged(int children, string before, string statement)
    {
        var run = Run($"""
            Dim Ch(7) As Form1, i As Integer
            For i = 1 To {children}
                Set Ch(i) = New Form1: Ch(i).Tag = i: Ch(i).Show
            Next
            DoEvents
            {before}
            DoEvents
            Debug.Print "before Arrange"
            {statement}
            Debug.Print "after Arrange"
            For i = 1 To {children}
                Debug.Print i & ": " & Ch(i).Left & "," & Ch(i).Top & "," & Ch(i).Width & "," & Ch(i).Height
            Next
            """, form1Events: """
            Private Sub Form_Click()
            End Sub
            """, form1Resize: "Debug.Print \"resized \" & Me.Tag", mdiClientWidth: 9000, mdiClientHeight: 6000);

        run.Errors.Should().BeEmpty();
        var places = run.Log.SkipWhile(line => line != "after Arrange").Skip(1).ToDictionary(line => line[0]);
        return run.Log.SkipWhile(line => line != "before Arrange").TakeWhile(line => line != "after Arrange")
            .Where(line => line.StartsWith("resized ", StringComparison.Ordinal)).Select(line => places[line[^1]]);
    }

    // SP6 oracle, "A child that cancels the MDI form's unload". The three-child cases extend the measured Forms order.
    [AvaloniaTheory]
    [InlineData(2, 1, false, false)]
    [InlineData(2, 2, false, false)]
    [InlineData(2, 1, true, false)]
    [InlineData(2, 2, true, false)]
    [InlineData(2, 0, false, false)]
    [InlineData(2, 0, true, false)]
    [InlineData(3, 1, false, true)]
    [InlineData(3, 2, false, true)]
    [InlineData(3, 3, false, true)]
    [InlineData(3, 1, true, true)]
    [InlineData(3, 2, true, true)]
    [InlineData(3, 3, true, true)]
    [InlineData(3, 2, false, false)]
    [InlineData(3, 2, true, false)]
    public void Cancel_stops_the_parent_close_at_the_handler_and_retry_unloads_the_rest(
        int count, int canceller, bool inUnload, bool closeBox)
    {
        const string parent = "MDIForm1";
        var children = Enumerable.Range(1, count).Select(i => $"Form{i}").ToArray();
        var cancellingForm = canceller == 0 ? parent : children[canceller - 1];
        var remainingChildren = inUnload ? (canceller == 0 ? [] : children[(canceller - 1)..]) : children;
        var remaining = new List<string>();
        var main = string.Join(Environment.NewLine, children.Select(name => $"{name}.Show"));
        if (!closeBox)
            main += """

                Unload MDIForm1
                Dim F As Form
                For Each F In Forms
                    Debug.Print "loaded " & F.Name
                Next F
                Unload MDIForm1
                Debug.Print "remaining " & Forms.Count
                """;
        var project = CreateProject(main, thirdChild: count == 3, cancelOnce: (cancellingForm, inUnload ? "Unload" : "QueryUnload"));
        var run = RunProject(project, ordinaryForm: false, input: closeBox ? CloseTwice : null,
            afterInput: program => program.LoadedForms.Should().BeEmpty());

        var parentQuery = $"{parent} QueryUnload|{(closeBox ? 0 : 1)}";
        var expected = new List<string> { parentQuery };
        var queried = inUnload ? children : children[..canceller];
        expected.AddRange(queried.Select(name => $"{name} QueryUnload|4"));
        if (inUnload)
            expected.AddRange((canceller == 0 ? [.. children, parent] : children[..canceller]).Select(name => $"{name} Unload"));
        expected.Add(parentQuery);
        expected.AddRange(remainingChildren.Select(name => $"{name} QueryUnload|4"));
        expected.AddRange(remainingChildren.Select(name => $"{name} Unload"));
        expected.Add($"{parent} Unload");

        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.Contains(" QueryUnload|", StringComparison.Ordinal) ||
            line.EndsWith(" Unload", StringComparison.Ordinal)).Should().Equal(expected);
        if (!closeBox)
        {
            remaining.AddRange(run.Log.Where(line => line.StartsWith("loaded ", StringComparison.Ordinal)).Select(line => line[7..]));
            run.Log.Should().Contain("remaining 0");
        }
        remaining.Should().Equal([parent, .. remainingChildren]);

        void CloseTwice(VBFormRuntime window)
        {
            var closing = typeof(IWindowImpl).GetProperty("Closing", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            var close = (Func<WindowCloseReason, bool>)closing.GetValue(window.PlatformImpl)!;
            close(WindowCloseReason.WindowClosing);
            Dispatcher.UIThread.RunJobs();
            window.IsVisible.Should().BeTrue();
            remaining.AddRange(window.Context.Program!.LoadedForms.Select(form => form.ClassName));
            close(WindowCloseReason.WindowClosing);
            Dispatcher.UIThread.RunJobs();
            window.IsVisible.Should().BeFalse();
        }
    }

    [AvaloniaTheory]
    [InlineData("QueryUnload")]
    [InlineData("Unload")]
    public void A_child_that_cancels_its_own_Unload_stays_loaded_and_active(string cancelEvent)
    {
        var project = CreateProject("""
            Form1.Show
            DoEvents
            Unload Form1
            Debug.Print Forms.Count & "|" & MDIForm1.ActiveForm.Name
            """, cancelOnce: ("Form1", cancelEvent));
        var run = RunProject(project, ordinaryForm: false);

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "Form1 QueryUnload|1").Should().Equal(
            cancelEvent == "Unload" ? ["Form1 QueryUnload|1", "Form1 Unload", "2|Form1"] : ["Form1 QueryUnload|1", "2|Form1"]);
    }

    // One that's hidden stays hidden, and none is activated. One that isn't loaded is loaded for it, and shows by AutoShowChildren.
    [AvaloniaTheory]
    [InlineData("Form1.Hide", "404|MDI child forms cannot be shown modally|False|Form2")]
    [InlineData("", "404|MDI child forms cannot be shown modally|True|Form2")]
    [InlineData("Unload Form1", "404|MDI child forms cannot be shown modally|True|Form1")]
    public void Modal_Show_of_a_child_raises_404_and_does_nothing_else(string before, string expected)
    {
        var run = Run($"""
            Form1.Show
            Form2.Show
            {before}
            DoEvents
            On Error Resume Next
            Form1.Show vbModal
            Debug.Print CStr(Err.Number) & "|" & Err.Description & "|" & Form1.Visible & "|" & MDIForm1.ActiveForm.Name
            Err.Clear
            MDIForm1.Show vbModal
            Debug.Print CStr(Err.Number) & "|" & Err.Description
            """);

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder(expected, "403|MDI forms cannot be shown modally");
    }

    private const string ShowThree = """
        Form1.Show
        Form2.Show
        Form3.Show
        """;

    private static string Bounds(string child) =>
        $"Debug.Print {child}.Left & \"|\" & {child}.Top & \"|\" & {child}.Width & \"|\" & {child}.Height";
}
