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

    [AvaloniaTheory]
    [InlineData("Form1.Move -15, 0")]
    [InlineData("Form1.Move 0, -15")]
    public void Arrange_with_a_workspace_scroll_bar_refuses_by_name(string move)
    {
        var run = Run($"""
            Form1.Show
            {move}
            MDIForm1.Arrange vbTileVertical
            """);

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<MDIFormRunRefusal>()
            .Which.Message.Should().Contain("MDIForm.Arrange (workspace scroll bars)").And.Contain("#7850");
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

    // SP6 oracle, "A child's place, size and state": the child is shown even though Show raises 404.
    [AvaloniaFact]
    public void Modal_Show_of_a_child_raises_404_after_showing_it()
    {
        var run = Run("""
            Load MDIForm1
            Load Form1
            Debug.Print Form1.Visible
            On Error Resume Next
            Form1.Show vbModal
            Debug.Print CStr(Err.Number) & "|" & Err.Description & "|" & Form1.Visible
            """, mdiBlocks: "   AutoShowChildren = 0");

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("False", "404|MDI child forms cannot be shown modally|True");
    }

    private const string ShowThree = """
        Form1.Show
        Form2.Show
        Form3.Show
        """;

    private static string Bounds(string child) =>
        $"Debug.Print {child}.Left & \"|\" & {child}.Top & \"|\" & {child}.Width & \"|\" & {child}.Height";
}
