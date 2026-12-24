using System;
using System.IO;
using System.Linq;
using System.Reflection;
using AwesomeAssertions.Execution;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Running;
using HexIDE.Runtime.Serialization;
using HexIDE.Runtime.Debugging;
using static HexIDE.Runtime.Integration.Tests.Views.MDIChildRuntimeTests;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class MDIAlignedControlsTests
{
    private const string Menu = """
           Begin VB.Menu mnuFile
              Caption = "&File"
              Begin VB.Menu mnuExit
                 Caption = "E&xit"
              End
           End
        """;

    private const string Timer = """
           Begin VB.Timer Timer1
              Enabled = 0
              Interval = 100
           End
        """;

    private const string CommonDialog = """
           Begin MSComDlg.CommonDialog CommonDialog1
              Tag = ""
           End
        """;

    private const string ImageList = """
           Begin MSComctlLib.ImageList ImageList1
              Tag = ""
           End
        """;

    private static string Picture(string name, int align, int tabIndex, string extra = "") => $"""
           Begin VB.PictureBox {name}
              Align = {align}
              TabIndex = {tabIndex}
              Height = {(align == 2 ? 300 : 600)}
              Width = 900
              {extra}
           End
        """;

    private static string Blocks(params string[] blocks) => string.Join("\r\n", blocks);

    private static string Geometry(string name, bool child = false) =>
        $"{name}.Left & \"|\" & {name}.Top & \"|\" & {name}.Width & \"|\" & {name}.Height"
        + (child ? $" & \"|\" & {name}.ScaleWidth & \"|\" & {name}.ScaleHeight" : "");

    // #7090, steps 1–6 and 9: docs/vb6-fidelity-oracle/an-mdi-form-with-a-menu-and-aligned-pictureboxes.md.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Menu_controls_and_children_share_the_measured_client_area(double scaling)
    {
        var run = Run($"""
            Debug.Print "before MDI Show"
            MDIForm1.Show
            Debug.Print "after MDI Show"
            DoEvents
            With MDIForm1
                Debug.Print .Width & "|" & .Height & "|" & .ScaleWidth & "|" & .ScaleHeight
            End With
            Debug.Print {Geometry("MDIForm1.Picture1")}
            Debug.Print {Geometry("MDIForm1.Picture2")}
            Debug.Print {Geometry("MDIForm1.Picture3")}
            Debug.Print "before Form1 Show"
            Form1.Show
            Debug.Print "after Form1 Show"
            DoEvents
            Debug.Print {Geometry("Form1", child: true)}
            Debug.Print "before Form2 Show"
            Form2.Show
            Debug.Print "after Form2 Show"
            DoEvents
            Debug.Print {Geometry("Form2")}
            Debug.Print "before Height"
            MDIForm1.Picture1.Height = 1200
            Debug.Print "after Height"
            DoEvents
            Debug.Print MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            Debug.Print {Geometry("MDIForm1.Picture3")}
            Debug.Print {Geometry("Form1", child: true)}
            Debug.Print "before Visible"
            MDIForm1.Picture2.Visible = False
            Debug.Print "after Visible"
            DoEvents
            Debug.Print MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            Debug.Print MDIForm1.Picture2.Visible & "|" & {Geometry("MDIForm1.Picture2")}
            Debug.Print MDIForm1.Picture3.Width & "|" & MDIForm1.Picture3.Height
            Debug.Print "before Width"
            MDIForm1.Width = MDIForm1.Width + 1500
            Debug.Print "after Width"
            DoEvents
            With MDIForm1
                Debug.Print .Width & "|" & .Height & "|" & .ScaleWidth & "|" & .ScaleHeight
            End With
            Debug.Print "before Unload"
            Unload MDIForm1
            Debug.Print "after Unload"
            """, scaling: scaling,
            mdiBlocks: Blocks(Picture("Picture3", 3, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "before MDI Show", "MDIForm1 Initialize", "MDIForm1 Load|False",
            "MDIForm1 Resize", "3600|1755", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|1815",
            "after MDI Show", "MDIForm1 Activate", "4800|3600|3600|1755",
            "0|0|4560|600", "0|2415|4560|300", "0|600|900|1815",
            "before Form1 Show", "Form1 Initialize", "Form1 Load", "Form1 Resize", "after Form1 Show",
            "Form1 Activate", "0|0|3210|1365|2970|780",
            "before Form2 Show", "Form2 Initialize", "Form2 Load", "Form2 Resize", "after Form2 Show",
            "Form1 Deactivate", "Form2 Activate", "390|390|3210|1365",
            "before Height", "P3 Resize|900|1215", "P1 Resize|4560|1200", "after Height",
            "3345|900", "0|1200|900|1215", "0|0|3210|1365|2970|780",
            "before Visible", "P3 Resize|900|1515", "after Visible",
            "3345|1200", "False|0|2415|4560|300", "900|1515",
            "before Width", "MDIForm1 Resize", "4845|1200", "P1 Resize|6060|1200", "P2 Resize|6060|300",
            "after Width", "6300|3600|4845|1455",
            "before Unload", "MDIForm1 QueryUnload|1", "Form1 QueryUnload|4", "Form2 QueryUnload|4",
            "Form1 Unload", "Form2 Unload", "MDIForm1 Unload", "after Unload", "MDIForm1 Terminate",
            "Form1 Terminate", "Form2 Terminate");
    }

    private static string PictureResize(int number) => $"""
        Private Sub Picture{number}_Resize()
            Debug.Print "P{number} Resize|" & Picture{number}.Width & "|" & Picture{number}.Height
        End Sub
        """;

    // #7495, ta: VB6 SP6 native and p-code, oracle PR #7659.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void A_right_box_between_top_and_bottom_boxes_follows_the_measured_layout(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            Debug.Print "Show returned"
            DoEvents
            Debug.Print {Geometry("MDIForm1.Picture3")}
            Debug.Print MDIForm1.Picture2.Left & "|" & MDIForm1.Picture2.Top
            Debug.Print MDIForm1.Picture1.Left & "|" & MDIForm1.Picture1.Top
            Form1.Show
            DoEvents
            Debug.Print {Geometry("Form1", child: true)}
            Debug.Print "before Top.Height"
            MDIForm1.Picture1.Height = 1200
            Debug.Print "after Top.Height"
            DoEvents
            Debug.Print {Geometry("MDIForm1.Picture3")}
            Debug.Print MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            """, scaling: scaling,
            mdiBlocks: Blocks(Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False", "MDIForm1 Resize", "3600|1755",
            "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|1815", "Show returned", "MDIForm1 Activate",
            "3660|600|900|1815", "0|2415", "0|0",
            "Form1 Initialize", "Form1 Load", "Form1 Resize", "Form1 Activate", "0|0|3210|1365|2970|780",
            "before Top.Height", "P3 Resize|900|1215", "P1 Resize|4560|1200", "after Top.Height",
            "3660|1200|900|1215", "3345|1155");
    }

    // #7495, tb: VB6 SP6 native and p-code, oracle PR #7659.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void A_right_box_alone_follows_the_measured_layout(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            Debug.Print "Show returned"
            DoEvents
            With MDIForm1
                Debug.Print {Geometry(".Picture3")}
                Form1.Show
                DoEvents
                Debug.Print {Geometry("Form1")}
            End With
            """, scaling: scaling, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""", mdiEvents: PictureResize(3));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False", "MDIForm1 Resize", "3600|2655",
            "P3 Resize|900|2715", "Show returned", "MDIForm1 Activate", "3660|0|900|2715",
            "Form1 Initialize", "Form1 Load", "Form1 Resize", "Form1 Activate", "0|0|2820|1875");
    }

    // #7495, tc: VB6 SP6 native and p-code, oracle PR #7659 and the round 2 measurements.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void A_right_box_saved_last_shows_its_boxes_in_the_measured_order(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            Debug.Print "Show returned"
            DoEvents
            With MDIForm1
                Debug.Print {Geometry(".Picture3")}
                Debug.Print .ScaleWidth & "|" & .ScaleHeight
            End With
            """, scaling: scaling,
            mdiBlocks: Blocks(Picture("Picture1", 1, 0), Picture("Picture2", 2, 1), Picture("Picture3", 4, 2), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False", "MDIForm1 Resize", "3600|1755",
            "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|1815", "Show returned", "MDIForm1 Activate",
            "3660|600|900|1815", "3600|1755");
    }

    // #7090 step 6, with the window system's 301-device-pixel height for 201 DIPs at 150%.
    [AvaloniaFact]
    public void The_platform_report_after_a_width_assignment_does_not_raise_a_second_MDI_Resize()
    {
        var run = Run("""
            MDIForm1.Show
            Form1.Show
            Form2.Show
            MDIForm1.Picture1.Height = 1200
            MDIForm1.Picture2.Visible = False
            DoEvents
            """, scaling: 1.5,
            mdiBlocks: Blocks(Picture("Picture3", 3, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3), """
                Public Sub Widen()
                    Debug.Print "before Width"
                    Me.Width = Me.Width + 1500
                    Debug.Print "after Width"
                    DoEvents
                    Debug.Print Me.Width & "|" & Me.Height & "|" & Me.ScaleWidth & "|" & Me.ScaleHeight
                End Sub
                """),
            input: window =>
            {
                // Deliver the rounded height on the platform path before assigning Width. The width change then
                // arrives through Avalonia's normal layout and dispatcher, as it does on the desktop.
                typeof(IWindowImpl).GetMethod("Resize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                    .Invoke(window.PlatformImpl, [new Size(window.ClientSize.Width, 301 / window.RenderScaling), WindowResizeReason.Unspecified]);
                Dispatcher.UIThread.RunJobs();
                window.Height.Should().Be(301 / window.RenderScaling);
                window.ExecuteSub("Widen");
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "before Width").Should().Equal(
            "before Width", "MDIForm1 Resize", "4845|1200", "P1 Resize|6060|1200", "P2 Resize|6060|300",
            "after Width", "6300|3600|4845|1455");
    }

    // #5313 applies the measured form-width assignment's Resize order to the native resize path as well.
    // #7168 settles the edge order on a form whose file order differs.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Native_resize_dispatches_parent_Resize_before_aligned_Resizes(double scaling)
    {
        var run = Run("MDIForm1.Show\r\nDoEvents", scaling: scaling,
            mdiBlocks: Blocks(Picture("Picture1", 1, 2), Picture("Picture3", 3, 1), Picture("Picture2", 2, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)),
            input: window =>
            {
                // Avalonia 12's Resize is internal. Use a client size that is a whole number of device pixels at both scales.
                typeof(IWindowImpl).GetMethod("Resize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                    .Invoke(window.PlatformImpl, [new Size(404, 200), WindowResizeReason.User]);
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal("MDIForm1 Initialize", "MDIForm1 Load|False",
            "MDIForm1 Resize", "3600|1755", "P1 Resize|4560|600", "P2 Resize|4560|300", "P3 Resize|900|1815",
            "MDIForm1 Activate", "MDIForm1 Resize", "5100|1740", "P1 Resize|6060|600", "P2 Resize|6060|300", "P3 Resize|900|1800");
    }

    [AvaloniaFact]
    public void A_hidden_menu_does_not_take_up_client_space()
    {
        var run = Run("""
            MDIForm1.Show
            Debug.Print MDIForm1.Height & "|" & MDIForm1.ScaleHeight
            """, mdiBlocks: Menu.Replace("Caption = \"&File\"", "Caption = \"&File\"\r\n      Visible = 0"));
        run.Errors.Should().BeEmpty();
        run.Log.Should().Contain("3600|2955");
    }

    // Nonvisual controls use the existing ordinary-form runtime, as specified in #5313.
    [AvaloniaFact]
    public void Timer_CommonDialog_and_ImageList_can_load()
    {
        var run = Run("""
            Load MDIForm1
            Debug.Print MDIForm1.Controls.Count & "|" & MDIForm1.Timer1.Interval
            """, mdiBlocks: Blocks(Timer, CommonDialog, ImageList));
        run.Errors.Should().BeEmpty();
        run.Log.Should().Contain("3|100");
    }

    [AvaloniaTheory]
    [InlineData("VB.Label", "Label")]
    [InlineData("MSComctlLib.Toolbar", "Toolbar Align 0")]
    public void Other_controls_refuse_before_Initialize(string type, string name) =>
        Refuses($"   Begin {type} Control1\r\n      Tag = \"\"\r\n   End", $"MDIForm ({name})");

    [AvaloniaFact]
    public void An_ordinary_form_refuses_a_carried_Winsock_at_Load() =>
        LoadWithCarriedControl("Begin MSWinsockLib.Winsock Winsock1\r\n   Tag = \"\"\r\nEnd", ordinaryForm: true)
            .Should().BeOfType<NotImplementedException>().Which.Message.Should()
            .Be("HexIDE cannot create Winsock1 (MSWinsockLib.Winsock), which isn't implemented yet (#6394).");

    // #7500 records the VB6 rule for an unaligned control saved directly on an MDI form.
    [AvaloniaTheory]
    [InlineData("MSWinsockLib.Winsock", "Winsock1", "")]
    [InlineData("InetCtlsObjects.Inet", "Inet1", "")]
    [InlineData("ThirdParty.Widget", "Widget1", "")]
    [InlineData("ThirdParty.Widget", "Widget1", "\r\n   Align = 0")]
    [InlineData("ComctlLib.ImageList", "ImageList1", "")]
    public void An_unaligned_carried_control_refuses_as_on_an_ordinary_form(string type, string name, string alignLine)
    {
        var block = $"Begin {type} {name}\r\n   Tag = \"\"{alignLine}\r\nEnd";
        var ordinaryRefusal = LoadWithCarriedControl(block, ordinaryForm: true);
        ordinaryRefusal.Should().BeOfType<NotImplementedException>();
        var mdiRefusal = LoadWithCarriedControl(block, ordinaryForm: false);
        mdiRefusal.Message.Should().Be(ordinaryRefusal.Message);
        mdiRefusal.Should().BeOfType<NotImplementedException>();
    }

    private static Exception LoadWithCarriedControl(string block, bool ordinaryForm)
    {
        var form = ordinaryForm ? "Form1" : "MDIForm1";
        var run = Run($"Debug.Print \"before Load\"\r\nLoad {form}\r\nDebug.Print \"after Load\"",
            designerLines: ordinaryForm ? block : "", mdiBlocks: ordinaryForm ? "" : block,
            ordinaryForm: ordinaryForm, errorSink: Substitute.For<IDeserializeErrorSink>());
        run.Log.Should().Equal("before Load");
        return run.Errors.Should().ContainSingle().Which;
    }

    // #7242 names the saved shape in the refusal, including which class holds a nested control.
    [AvaloniaTheory]
    [InlineData("Begin ComctlLib.Toolbar Toolbar1\r\n   Align = 1\r\nEnd", "ComctlLib.Toolbar")]
    [InlineData("Begin VB.Data Data1\r\n   Align = 2\r\nEnd", "VB.Data")]
    [InlineData("Begin ThirdParty.Widget Widget1\r\n   Align = 1\r\nEnd", "ThirdParty.Widget")]
    [InlineData("Begin MSComctlLib.Toolbar Toolbar1\r\n   Index = 0\r\n   Align = 1\r\n   Begin VB.ComboBox Combo1\r\n      Tag = \"\"\r\n   End\r\nEnd", "Toolbar in a control array")]
    [InlineData("Begin MSComctlLib.Toolbar Toolbar1\r\n   Align = 1\r\n   Begin VB.Label Label1\r\n      Tag = \"\"\r\n   End\r\nEnd", "Toolbar hosting controls")]
    public void Refusals_name_the_carried_control_shape(string block, string feature) =>
        Refuses(block, $"MDIForm ({feature})", errorSink: Substitute.For<IDeserializeErrorSink>());

    // #7310, VB6 SP6 native and p-code, se2 in docs/vb6-fidelity-oracle/an-mdi-form-with-a-menu-and-aligned-pictureboxes.md.
    [AvaloniaFact]
    public void Toolbar_array_elements_stack_and_close_up_on_an_MDI_form()
    {
        var run = Run("""
            MDIForm1.Show
            DoEvents
            With MDIForm1
                Debug.Print "shown|" & .Toolbar1(0).Top & "|" & .Toolbar1(1).Top
                Debug.Print "area|" & .ScaleWidth & "|" & .ScaleHeight
                .Toolbar1(0).Visible = False
                Debug.Print "hidden|" & .Toolbar1(0).Top & "|" & .Toolbar1(1).Top
            End With
            """, scaling: 1.5, mdiBlocks: Blocks(ToolbarRuntimeTests.ArrayToolbar(1, 420), ToolbarRuntimeTests.ArrayToolbar(0, 0)),
            errorSink: Substitute.For<IDeserializeErrorSink>());

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("shown|0|420", "area|4500|2115", "hidden|0|0");
    }

    [AvaloniaFact]
    public void Showing_a_hidden_toolbar_array_element_on_a_shared_MDI_edge_still_refuses()
    {
        var run = Run("""
            MDIForm1.Show
            MDIForm1.Toolbar1(0).Visible = False
            Debug.Print "before"
            MDIForm1.Toolbar1(0).Visible = True
            Debug.Print "after"
            """, mdiBlocks: Blocks(ToolbarRuntimeTests.ArrayToolbar(0, 0), ToolbarRuntimeTests.ArrayToolbar(1, 420)),
            errorSink: Substitute.For<IDeserializeErrorSink>());

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<MDIFormRunRefusal>()
            .Which.Feature.Should().Be("MDIForm (Toolbar shown again on a shared edge)");
        run.Log.Should().Contain("before").And.NotContain("after");
    }

    // #7310 uses the existing outside-in bottom edge layout for Toolbar arrays.
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_bottom_toolbar_array_stacks_from_the_outside_in(bool ordinaryForm)
    {
        var form = ordinaryForm ? "Form1" : "MDIForm1";
        var blocks = Blocks(ToolbarRuntimeTests.ArrayToolbar(1, 2175, align: 2), ToolbarRuntimeTests.ArrayToolbar(0, 2595, align: 2));
        var run = Run($$"""
            {{form}}.Show
            DoEvents
            With {{form}}
                Dim outer As Single
                outer = .Toolbar1(0).Top
                Debug.Print "stack|" & (.Toolbar1(1).Top + .Toolbar1(1).Height = outer)
                .Toolbar1(0).Visible = False
                Debug.Print "closed|" & (.Toolbar1(1).Top = outer)
            End With
            """, designerLines: ordinaryForm ? blocks : "", mdiBlocks: ordinaryForm ? "" : blocks,
            ordinaryForm: ordinaryForm, clientWidth: 4560, clientHeight: 3015, errorSink: Substitute.For<IDeserializeErrorSink>());

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("stack|True", "closed|True");
    }

    [AvaloniaTheory]
    [InlineData("Begin VB.PictureBox Picture2\r\n   Align = 2\r\nEnd", "PictureBox")]
    public void Refusals_name_the_container_of_a_nested_control(string block, string feature) =>
        Refuses(Picture("Picture1", 1, 0, block), $"MDIForm ({feature} inside PictureBox)");

    [AvaloniaFact]
    public void A_carried_Toolbar_refuses_with_its_saved_MDI_PictureBox()
    {
        var run = Run("Load MDIForm1", mdiBlocks: Picture("Picture1", 1, 0, "Begin MSComctlLib.Toolbar Toolbar1\r\n   Align = 0\r\nEnd"));

        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>().Which.Message.Should()
            .Be("HexIDE cannot create Toolbar1, inside Picture1 (VB.PictureBox), which isn't implemented yet (#1088).");
        run.Log.Should().BeEmpty();
    }

    [AvaloniaTheory]
    [InlineData(0)]
    public void Unmeasured_Align_values_refuse_before_Initialize(int align) =>
        Refuses(Picture("Picture1", align, 0), $"MDIForm (PictureBox Align {align})");

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Two_right_boxes_with_the_same_saved_left_refuse_before_Initialize(double scaling) =>
        Refuses(Pair(4, 8400, 4, 8400), "MDIForm (aligned controls with the same saved position)", scaling: scaling);

    [AvaloniaTheory]
    [InlineData("third side", 1)]
    [InlineData("third side", 1.5)]
    [InlineData("top", 1)]
    [InlineData("top", 1.5)]
    [InlineData("bottom", 1)]
    [InlineData("bottom", 1.5)]
    [InlineData("menu", 1)]
    [InlineData("menu", 1.5)]
    public void Unmeasured_two_side_box_layouts_refuse_before_Initialize(string extra, double scaling)
    {
        var block = extra switch
        {
            "third side" => Picture("PictureC", 3, 2, "Left = 1500"),
            "top" => Picture("Picture1", 1, 2),
            "bottom" => Picture("Picture2", 2, 2),
            "menu" => Menu,
            _ => throw new ArgumentOutOfRangeException(nameof(extra)),
        };
        Refuses(Blocks(Pair(3, 0, 3, 900), block), "MDIForm (PictureBox.Align)", scaling: scaling);
    }

    // #7495 round 2 leaves right-edge control arrays, positioning and Width before Show unmeasured.
    [AvaloniaFact]
    public void An_indexed_right_box_refuses_before_Initialize() =>
        Refuses(Picture("Picture3", 4, 0, "Index = 0"), "MDIForm (aligned PictureBox array on the right edge)");

    [AvaloniaTheory]
    [InlineData("Left = 120", "Left")]
    [InlineData("Top = 120", "Top")]
    [InlineData("Move 120, 120", "Move")]
    public void Direct_positioning_of_a_right_box_refuses(string statement, string member) =>
        Refuses(Blocks(Picture("Picture3", 4, 0), Menu), $"MDIForm (PictureBox {member} with a box on the right edge)",
            $"MDIForm1.Show\r\nMDIForm1.Picture3.{statement}");

    [AvaloniaFact]
    public void Two_bottom_boxes_with_the_same_saved_outside_position_refuse_before_Initialize() =>
        Refuses(Blocks(Picture("Picture2", 2, 1, "Top = 2565\r\n   Height = 450"), Picture("Picture1", 2, 0, "Top = 2715")),
            "MDIForm (aligned controls with the same saved position)");

    [AvaloniaFact]
    public void A_saved_hidden_status_bar_refuses_before_Initialize() =>
        Refuses("""
               Begin MSComctlLib.StatusBar StatusBar1
                  Align = 2
                  Visible = 0
               End
            """, "MDIForm (control hidden at load)");

    // #7238, steps 1–5 with ScrollBars False: docs/vb6-fidelity-oracle/an-mdi-form-with-a-menu-and-aligned-pictureboxes.md.
    [AvaloniaTheory]
    [InlineData(1, "0")]
    [InlineData(1.5, "0")]
    [InlineData(1, "0 'False")]
    [InlineData(1, "False")]
    public void Saved_disabled_scroll_bars_leave_the_measured_workspace_for_overflowing_children(double scaling, string savedValue)
    {
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Form1.Show
            DoEvents
            Debug.Print {Geometry("Form1")}
            Form2.Show
            DoEvents
            Debug.Print Form2.Width & "|" & Form2.Height
            MDIForm1.Picture3.Height = 1200
            DoEvents
            Debug.Print MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            MDIForm1.Width = MDIForm1.Width + 1500
            DoEvents
            With MDIForm1
                Debug.Print .Width & "|" & .Height & "|" & .ScaleWidth & "|" & .ScaleHeight
            End With
            """, scaling: scaling,
            mdiBlocks: Blocks($"   ScrollBars = {savedValue}",
                Picture("Picture1", 3, 1), Picture("Picture3", 1, 0), Picture("Picture2", 2, 2), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False",
            "MDIForm1 Resize", "3600|1755", "P3 Resize|4560|600", "P2 Resize|4560|300", "P1 Resize|900|1815",
            "MDIForm1 Activate", "Form1 Initialize", "Form1 Load", "Form1 Resize", "Form1 Activate", "0|0|3210|1365",
            "Form2 Initialize", "Form2 Load", "Form2 Resize", "Form1 Deactivate", "Form2 Activate", "3210|1365",
            "P1 Resize|900|1215", "P3 Resize|4560|1200", "3600|1155",
            "MDIForm1 Resize", "5100|1155", "P3 Resize|6060|1200", "P2 Resize|6060|300", "6300|3600|5100|1155");
    }

    // #7168, steps 1 and 4: docs/vb6-fidelity-oracle/an-mdi-form-with-a-menu-and-aligned-pictureboxes.md.
    [AvaloniaFact]
    public void Permuted_boxes_raise_Resize_by_edge_on_Show_and_the_assigned_box_last_on_Height()
    {
        var run = Run("""
            MDIForm1.Show
            Debug.Print "Show returned"
            MDIForm1.Picture3.Height = 1200
            Debug.Print "assignment returned"
            DoEvents
            """, mdiBlocks: Blocks(Picture("Picture1", 3, 1), Picture("Picture3", 1, 0), Picture("Picture2", 2, 2), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight""",
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False", "MDIForm1 Resize", "3600|1755",
            "P3 Resize|4560|600", "P2 Resize|4560|300", "P1 Resize|900|1815", "Show returned",
            "P1 Resize|900|1215", "P3 Resize|4560|1200", "assignment returned", "MDIForm1 Activate");
    }

    [AvaloniaTheory]
    [InlineData("Picture2.Height = 600", "Height")]
    [InlineData("Picture1.Width = 1200", "Width")]
    public void Unmeasured_assignments_refuse_at_the_statement(string assignment, string member)
    {
        Refuses(Blocks(Picture("Picture3", 3, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0)),
            $"MDIForm (PictureBox {member} assignment)", $"MDIForm1.Show\r\nMDIForm1.{assignment}");
    }

    // #7495: none of these was measured in ta, tb or tc (oracle PR #7659).
    [AvaloniaTheory]
    [InlineData("Picture3.AutoSize = True", "AutoSize")]
    [InlineData("Picture3.Height = 1200", "Height")]
    [InlineData("Picture3.Align = 1", "Align")]
    [InlineData("Picture3.ZOrder 1", "ZOrder")]
    [InlineData("Picture2.Visible = False", "Visible")]
    [InlineData("Picture1.Left = 300", "Left")]
    [InlineData("Picture2.Move 120, 120", "Move")]
    public void An_unmeasured_layout_change_with_a_right_box_refuses(string statement, string member) =>
        Refuses(Blocks(Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            $"MDIForm (PictureBox {member} with a box on the right edge)", $"MDIForm1.Show\r\nMDIForm1.{statement}");

    [AvaloniaTheory]
    [InlineData("box")]
    [InlineData("MDIForm1.Picture3")]
    public void A_right_box_refuses_Container_assignment(string receiver) =>
        Refuses(Blocks(Picture("Picture3", 4, 0), Menu), "MDIForm (PictureBox Container with a box on the right edge)", $"""
            MDIForm1.Show
            Dim box As Object
            Set box = MDIForm1.Picture3
            Set {receiver}.Container = MDIForm1
            """);

    [AvaloniaFact]
    public void A_right_box_with_saved_AutoSize_refuses_before_Initialize() =>
        Refuses(Picture("Picture3", 4, 0, "AutoSize = -1"), "MDIForm (PictureBox AutoSize with a box on the right edge)");

    [AvaloniaTheory]
    [InlineData("Visible = 0", "Visible")]
    [InlineData("", "layout")]
    public void An_unmeasured_saved_layout_with_a_right_box_refuses_before_Initialize(string saved, string member) =>
        Refuses(saved.Length == 0 ? Blocks(Picture("Picture3", 4, 1), Picture("Picture1", 1, 0)) : Picture("Picture3", 4, 0, saved),
            $"MDIForm (PictureBox {member} with a box on the right edge)");

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Resizing_a_form_so_its_menu_wraps_refuses(double scaling)
    {
        var secondMenu = Menu.Replace("mnuFile", "mnuOther").Replace("mnuExit", "mnuClose")
            .Replace("&File", new string('W', 18));
        var run = Run("""
            MDIForm1.Show
            MDIForm1.Width = MDIForm1.Width + 600
            Debug.Print "width:" & MDIForm1.Width
            MDIForm1.Width = 1500
            """, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu, secondMenu), scaling: scaling);
        run.Log.Should().Contain("width:5400");
        AssertRefusal(run, "MDIForm (Width with a box on the right edge)");
    }

    // #7725 round 2: PictureBox.Move on a lone left box is outside the measured changes.
    [AvaloniaFact]
    public void Moving_a_left_box_refuses_before_changing_its_coordinates()
    {
        VBPictureBox? picture = null;
        var run = Run("""
            MDIForm1.Show
            Debug.Print "before Move"
            MDIForm1.Picture3.Move 300, 300, 1200
            """, mdiBlocks: ResizeProject("rz2"), onOutput: (window, line) =>
            {
                if (line == "before Move")
                    picture = window.GetVisualDescendants().OfType<VBPictureBox>().Single();
            });
        AssertRefusal(run, "MDIForm (PictureBox.Move)");
        Canvas.GetLeft(picture!).Should().Be(0);
        Canvas.GetTop(picture!).Should().Be(0);
        picture!.Width.Should().Be(60);
    }

    // #7495 round 4: ta, tb and tc (oracle PR #7659) use empty boxes and only two saved orders for the three edges.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void A_right_box_with_an_UpDown_refuses_before_Initialize(double scaling) =>
        Refuses(Blocks(Picture("Picture3", 4, 0, """
            Begin MSComCtl2.UpDown UpDown1
               Left = 120
               Top = 120
               Width = 255
               Height = 480
            End
            """), Menu), "MDIForm (PictureBox contents with a box on the right edge)", scaling: scaling);

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void An_unmeasured_order_of_three_boxes_refuses_before_Initialize(double scaling) =>
        Refuses(Blocks(Picture("Picture1", 1, 0), Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Menu),
            "MDIForm (PictureBox layout with a box on the right edge)", scaling: scaling);

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Two_side_boxes_with_a_saved_WindowState_refuse(double scaling) =>
        Refuses(Blocks("   WindowState = 1", Pair(3, 0, 4, 8400)),
            "MDIForm (WindowState)", scaling: scaling);

    [AvaloniaTheory]
    [InlineData("Width = Width + 1500", "Width", 1)]
    [InlineData("Width = Width + 1500", "Width", 1.5)]
    [InlineData("PictureA.Width = 1200", "PictureBox Width", 1)]
    [InlineData("PictureA.Width = 1200", "PictureBox Width", 1.5)]
    public void A_size_assigned_during_the_first_two_side_box_layout_refuses(string statement, string member, double scaling)
    {
        var layout = Pair(3, 0, 4, 8400);
        var feature = $"MDIForm ({member} with a box on the right edge)";
        Refuses(layout, feature, "MDIForm1.Show", scaling: scaling, mdiLoad: statement);
        Refuses(layout, feature, "MDIForm1.Show", scaling: scaling, mdiResize: statement);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Changing_WindowState_with_two_side_boxes_refuses(double scaling) =>
        Refuses(Pair(3, 0, 4, 8400), "MDIForm (WindowState with a box on the right edge)",
            "MDIForm1.Show\r\nMDIForm1.WindowState = 1", scaling: scaling);

    [AvaloniaTheory]
    [InlineData("Width = Width - 600", "Width", 1)]
    [InlineData("Width = Width - 600", "Width", 1.5)]
    [InlineData("Picture3.Width = 600", "PictureBox Width", 1)]
    [InlineData("Picture3.Width = 600", "PictureBox Width", 1.5)]
    public void Shrinking_in_the_first_Resize_is_outside_the_measured_assignments(string statement, string member, double scaling) =>
        Refuses(ResizeProject("rz1"), $"MDIForm ({member} with a box on the right edge)", "MDIForm1.Show",
            scaling: scaling, mdiResize: statement);

    [AvaloniaTheory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 1.5)]
    [InlineData(2, 1.5)]
    public void Assigning_form_width_while_minimized_or_maximized_refuses(int state, double scaling) =>
        Refuses(Blocks(ResizeProject("rz1"), $"WindowState = {state}"),
            "MDIForm (Width with a box on the right edge)", "MDIForm1.Show\r\nMDIForm1.Width = 6000",
            onOutput: (window, line) => ReportMeasuredMaximizedWindow(window, line), scaling: scaling);

    // #7495 ta, tb and tc (oracle PR #7659) and #7725 measure other assignments. These remain outside those rows.
    [AvaloniaTheory]
    [InlineData("Width = MDIForm1.Width - 1", "Width", "")]
    [InlineData("Picture3.Width = -10", "PictureBox Width", "")]
    [InlineData("Picture1.Height = -10", "PictureBox Height", "")]
    [InlineData("", "Height", "Me.Height = Me.Height + 900")]
    [InlineData("", "PictureBox Width", "Picture3.Width = 1200")]
    public void An_unmeasured_size_assigned_with_a_right_box_refuses(string statement, string member, string load) =>
        Refuses(Blocks(Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            $"MDIForm ({member} with a box on the right edge)",
            "MDIForm1.Show" + (statement.Length == 0 ? "" : $"\r\nMDIForm1.{statement}"), mdiLoad: load);

    // #7725 rf2 also exercises the startup form's posted first Resize, which DoEvents can re-enter.
    [AvaloniaFact]
    public void Assigning_side_width_after_DoEvents_in_the_startup_Resize_runs_the_box_Resizes_once_each()
    {
        var project = CreateProject(null, mdiBlocks: ResizeProject("rz1"),
            mdiResize: "DoEvents\r\nPicture3.Width = 1200", mdiEvents: LogBoxResize("Picture3"));
        var run = RunStartup(project, ide: false, new DebugController(), endsByItself: false);

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("MDIForm1 Resize", "MDIForm1 Activate", "3:3360,0,1200,2715", "3:3360,0,1200,2715");
        run.Log.Count(line => line.StartsWith("3:", StringComparison.Ordinal)).Should().Be(2);
    }

    // #7725: drive the same native client-size and state notifications that carry a person's resize.
    [AvaloniaTheory]
    [InlineData("drag", 1)]
    [InlineData("drag", 1.5)]
    [InlineData("shrink", 1)]
    [InlineData("shrink", 1.5)]
    [InlineData("snap", 1)]
    [InlineData("snap", 1.5)]
    [InlineData("maximize", 1)]
    [InlineData("maximize", 1.5)]
    public void A_person_resizing_a_form_with_a_right_box_changes_its_layout(string route, double scaling)
    {
        Size before = default, after = default;
        var state = WindowState.Maximized;
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Debug.Print "ready"
            DoEvents
            Debug.Print "running on|" & {Geometry("MDIForm1.Picture3")} & "|" & MDIForm1.Width & "|" & MDIForm1.WindowState
            """, scaling: scaling, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu), mdiEvents: PictureResize(3),
            onOutput: (window, line) =>
            {
                ReportMeasuredMaximizedWindow(window, line);
                if (line != "ready") return;
                before = window.ClientSize;
                for (var again = 0; again < 2; again++)
                {
                    if (route == "maximize")
                        window.WindowState = WindowState.Maximized;
                    else
                        Report(window, route == "shrink" ? new Size(before.Width - 40, before.Height)
                            : new Size(before.Width + 100, before.Height + 60),
                            route == "snap" ? WindowResizeReason.Unspecified : WindowResizeReason.User);
                    Dispatcher.UIThread.RunJobs();
                }
                window.UpdateLayout();
                after = window.ClientSize;
                state = window.WindowState;
            });

        run.Errors.Should().BeEmpty();
        // At 150% the platform rounds the size asked for to whole pixels.
        var (size, geometry) = route switch
        {
            "maximize" => (new Size(1024, 705), "14460|0|900|10275|15600|2"),
            "shrink" => (new Size(before.Width - 40, before.Height), "3060|0|900|2715|4200|0"),
            _ => (new Size(before.Width + 100, before.Height + 60), "5160|0|900|3615|6300|0"),
        };
        after.Width.Should().BeApproximately(size.Width, 0.5);
        after.Height.Should().BeApproximately(size.Height, 0.5);
        state.Should().Be(route == "maximize" ? WindowState.Maximized : WindowState.Normal);
        run.Log.Should().Contain($"running on|{geometry}");
        run.Log.Count(line => line == "MDIForm1 Resize").Should().Be(2);
        run.Log.Count(line => line.StartsWith("P3 Resize|", StringComparison.Ordinal)).Should().Be(route == "shrink" ? 1 : 2);
    }

    // A tiling window manager keeps the size it gives. The program reads the resulting size after the native report.
    [AvaloniaTheory]
    [InlineData(1, false)]
    [InlineData(1.5, false)]
    [InlineData(1, true)]
    [InlineData(1.5, true)]
    public void A_size_the_window_system_insists_on_is_read_by_the_program(double scaling, bool shownAgain)
    {
        var reportedSize = new Size(324, 221); // #7725 rz3, 5100 by 3900 twips outside.
        const string sizes = """
            Debug.Print "form|" & MDIForm1.Width & "|" & MDIForm1.Height & "|" & MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            Debug.Print "P1|" & MDIForm1.Picture1.Left & "|" & MDIForm1.Picture1.Top & "|" & MDIForm1.Picture1.Width & "|" & MDIForm1.Picture1.Height
            Debug.Print "P2|" & MDIForm1.Picture2.Left & "|" & MDIForm1.Picture2.Top & "|" & MDIForm1.Picture2.Width & "|" & MDIForm1.Picture2.Height
            Debug.Print "P3|" & MDIForm1.Picture3.Left & "|" & MDIForm1.Picture3.Top & "|" & MDIForm1.Picture3.Width & "|" & MDIForm1.Picture3.Height
            """;
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            {sizes}
            Debug.Print "ready"
            {sizes}
            DoEvents
            {(shownAgain ? "MDIForm1.Hide\r\nMDIForm1.Show\r\nDoEvents" : "")}
            Debug.Print "after"
            {sizes}
            Debug.Print "running on"
            """, scaling: scaling, mdiBlocks: Blocks(Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            mdiEvents: PictureResize(3),
            onOutput: (window, line) =>
            {
                if (line != "ready") return;
                var asked = 0;
                window.Resized += (_, e) =>
                {
                    if (e.ClientSize.Width != reportedSize.Width && ++asked < 50)
                        Report(window, reportedSize, WindowResizeReason.Unspecified);
                };
                Report(window, reportedSize, WindowResizeReason.Unspecified);
                Dispatcher.UIThread.RunJobs();
                asked.Should().BeLessThan(10);
                window.ClientSize.Width.Should().Be(reportedSize.Width);
                window.ClientSize.Height.Should().BeApproximately(reportedSize.Height, 0.5);
            });

        run.Errors.Should().BeEmpty();
        run.Log[^1].Should().Be("running on");
        var ready = run.Log.ToList().IndexOf("ready");
        var resized = new[] { "form|5100|3900|3900|2055", "P1|0|0|4860|600", "P2|0|2715|4860|300", "P3|3960|600|900|2115" };
        run.Log.Skip(ready + 1).Where(line => line.StartsWith("form|", StringComparison.Ordinal)
            || line.StartsWith("P1|", StringComparison.Ordinal) || line.StartsWith("P2|", StringComparison.Ordinal)
            || line.StartsWith("P3|", StringComparison.Ordinal)).Take(4).Should().Equal(resized);
        run.Log.SkipWhile(line => line != "after").Skip(1).Take(4).Should().Equal(resized);
        run.Log.Count(line => line == "MDIForm1 Resize").Should().Be(2);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Minimizing_and_restoring_a_form_with_a_right_box_raises_only_the_form_Resize(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Debug.Print "ready"
            DoEvents
            Debug.Print "minimized|" & MDIForm1.WindowState
            Debug.Print "restore"
            DoEvents
            Debug.Print "restored|" & {Geometry("MDIForm1.Picture3")} & "|" & MDIForm1.WindowState
            """, scaling: scaling, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu), mdiEvents: PictureResize(3),
            onOutput: (window, line) =>
            {
                if (line is not ("ready" or "restore")) return;
                window.WindowState = line == "ready" ? WindowState.Minimized : WindowState.Normal;
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("ready", "MDIForm1 Resize", "minimized|1", "restore", "MDIForm1 Resize",
            "restored|3660|0|900|2715|0");
        run.Log.Count(line => line == "MDIForm1 Resize").Should().Be(3);
        run.Log.Count(line => line == "P3 Resize|900|2715").Should().Be(1);
    }

    // The platform reports the same size again, rounded to another screen's pixels.
    [AvaloniaTheory]
    [InlineData(1, 1.5)]
    [InlineData(1.5, 1)]
    [InlineData(1, 1.75)]
    public void Moving_a_form_with_a_right_box_to_a_screen_with_another_scaling_changes_nothing(double from, double to)
    {
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Debug.Print "ready"
            DoEvents
            Debug.Print "running on|" & {Geometry("MDIForm1.Picture3")}
            """, scaling: from, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu), mdiEvents: PictureResize(3),
            onOutput: (window, line) =>
            {
                if (line != "ready") return;
                window.SetRenderScaling(to);
                var size = new Size(Math.Round(window.Width * to) / to, Math.Round(window.Height * to) / to);
                Report(window, size, WindowResizeReason.DpiChange);
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        run.Log.Should().Contain("running on|3660|0|900|2715");
        run.Log.Count(line => line == "MDIForm1 Resize").Should().Be(1);
        run.Log.Should().NotContain(line => line.StartsWith("HexIDE put", StringComparison.Ordinal));
    }

    // Avalonia 12's Resize is internal. Deliver what the platform reports.
    private static void Report(Window window, Size size, WindowResizeReason reason) =>
        typeof(IWindowImpl).GetMethod("Resize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .Invoke(window.PlatformImpl, [size, reason]);

    // #7725 and #7495 tb: native widening at 150% followed by a height assignment must keep the unchanged axis.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Height_after_a_native_widening_reads_the_measured_twips(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Form1.Show
            DoEvents
            Debug.Print "widen"
            DoEvents
            Debug.Print MDIForm1.Width & "|" & MDIForm1.Height & "|" & {Geometry("MDIForm1.Picture3")}
            MDIForm1.Height = MDIForm1.Height + 900
            Debug.Print "returned"
            DoEvents
            Debug.Print MDIForm1.Width & "|" & MDIForm1.Height & "|" & {Geometry("MDIForm1.Picture3")}
            """, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu), mdiEvents: PictureResize(3), scaling: scaling,
            onOutput: (window, line) =>
            {
                if (line == "widen")
                    Report(window, new Size(404, Math.Floor(201 * scaling) / scaling), WindowResizeReason.User);
            });

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "widen").Should().Equal(
            "widen", "MDIForm1 Resize", "6300|3600|5160|0|900|2715",
            "MDIForm1 Resize", "P3 Resize|900|3615", "returned", "6300|4500|5160|0|900|3615");
    }

    // #7725 rz2 and rz3: the left box takes Width by the same rule when horizontal boxes are present.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Changing_a_left_box_width_with_horizontal_neighbours_only_resizes_the_side_box(double scaling)
    {
        var run = Run($"""
            MDIForm1.Show
            DoEvents
            Debug.Print "assigning"
            MDIForm1.Picture3.Width = 1500
            Debug.Print "returned"
            DoEvents
            Debug.Print {Geometry("MDIForm1.Picture3")}
            Debug.Print MDIForm1.ScaleWidth & "|" & MDIForm1.ScaleHeight
            """, scaling: scaling,
            mdiBlocks: Blocks(Picture("Picture3", 3, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            mdiEvents: Blocks(PictureResize(1), PictureResize(2), PictureResize(3)));

        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "assigning").Should().Equal(
            "assigning", "P3 Resize|1500|1815", "returned", "0|600|1500|1815", "3000|1755");
    }

    [AvaloniaTheory]
    [InlineData(1, "")]
    [InlineData(1.5, ", MDIForm1.Picture3")]
    public void Controls_Add_with_a_right_box_refuses(double scaling, string container) =>
        Refuses(Blocks(Picture("Picture3", 4, 0), Menu), "MDIForm (Controls.Add with a box on the right edge)", $"""
            MDIForm1.Show
            Dim made As Object
            Set made = MDIForm1.Controls.Add("VB.CommandButton", "NewButton"{container})
            """, scaling: scaling);

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void Loading_a_control_array_element_with_a_right_box_refuses(double scaling) =>
        Refuses(Blocks(Picture("Picture3", 4, 0), Menu, """
               Begin VB.Timer Timer1
                  Index = 0
                  Enabled = 0
               End
            """), "MDIForm (Load control array element with a box on the right edge)",
            "MDIForm1.Show", mdiLoad: "Load Timer1(1)", scaling: scaling);

    [AvaloniaFact]
    public void Assigning_a_control_from_another_form_into_a_right_box_refuses()
    {
        var run = Run("""
            Form1.Show
            Set Form1.Text1.Container = MDIForm1.Picture3
            """, mdiBlocks: Blocks(Picture("Picture3", 4, 0), Menu), designerLines: """
               Begin VB.TextBox Text1
                  Width = 900
                  Height = 300
               End
            """);

        AssertRefusal(run, "MDIForm (PictureBox Container with a box on the right edge)");
    }

    [AvaloniaFact]
    public void Top_height_with_a_left_neighbour_later_in_the_file_refuses() =>
        Refuses(Blocks(Picture("Picture1", 1, 1), Picture("Picture3", 3, 0)),
            "MDIForm (PictureBox Height assignment)", "MDIForm1.Show\r\nMDIForm1.Picture1.Height = 1200");

    [AvaloniaFact]
    public void Changing_visibility_when_two_controls_would_resize_refuses()
    {
        var bitmap = Path.Combine(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "SavePicture", "x24.bmp");
        // AutoSize makes the top PictureBox narrower. Hiding the bottom one would then resize the top and left.
        Refuses(Blocks(Picture("Picture3", 3, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0)),
            "MDIForm (PictureBox Visible assignment)", $"""
            MDIForm1.Show
            Dim p As Object
            Set p = MDIForm1.Picture1
            p.AutoSize = True
            Set p.Picture = LoadPicture({LoadPictureFileTests.Literal(bitmap)})
            MDIForm1.Picture2.Visible = False
            """);
    }

    [AvaloniaFact]
    public void A_saved_WindowList_below_the_top_level_refuses_before_Initialize() =>
        Refuses(Menu.Replace("Caption = \"E&xit\"", "Caption = \"E&xit\"\r\n         WindowList = -1"), "Menu.WindowList (MDI form)");

    [AvaloniaFact]
    public void A_second_saved_WindowList_refuses_before_Initialize() =>
        Refuses(Blocks(Menu.Replace("Caption = \"&File\"", "Caption = \"&File\"\r\n      WindowList = -1"), """
               Begin VB.Menu mnuWindow
                  Caption = "&Window"
                  WindowList = -1
               End
            """), "Menu.WindowList (MDI form)");

    [AvaloniaTheory]
    [InlineData("Debug.Print MDIForm1.mnuFile.WindowList")]
    [InlineData("MDIForm1.mnuFile.WindowList = True")]
    public void WindowList_access_on_the_MDI_form_refuses_at_the_statement(string statement) =>
        Refuses(Menu, "Menu.WindowList (MDI form)", $"MDIForm1.Show\r\n{statement}");

    [AvaloniaFact]
    public void On_an_ordinary_form_the_resized_client_resizes_an_aligned_PictureBox()
    {
        // #7126 and oracle PR #7166 measure top-aligned PictureBoxes spanning the client.
        var run = Run("""
            Form1.Show
            Debug.Print Form1.ScaleWidth & "|" & Form1.Picture1.Width
            Form1.Width = Form1.Width + 1500
            Debug.Print Form1.ScaleWidth & "|" & Form1.Picture1.Width
            """, designerLines: Picture("Picture1", 1, 0), ordinaryForm: true);
        run.Errors.Should().BeEmpty();
        run.Log.Should().ContainInOrder("3000|3000", "4500|4500");
    }

    // Overflow is inferred to be scroll bars in #7090. Exercise caption drag and scroll input in the real viewport.
    [AvaloniaTheory]
    [InlineData(1, 100)]
    [InlineData(1.5, 100)]
    [InlineData(1, -50)]
    [InlineData(1.5, -50)]
    public void A_child_dragged_past_the_workspace_can_be_scrolled_into_view(double scaling, int distance)
    {
        var run = Run("Form1.Show\r\nDoEvents", scaling: scaling, input: window =>
        {
            var title = window.GetVisualDescendants().OfType<Control>().Single(control => control.Name == "Title");
            var start = title.TranslatePoint(new Point(8, 8), window)!.Value;
            var end = start + new Vector(distance, distance);
            window.MouseDown(start, MouseButton.Left);
            window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            window.MouseUp(end, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var view = window.GetVisualDescendants().OfType<ScrollViewer>().Single();
            view.HorizontalScrollBarVisibility.Should().Be(ScrollBarVisibility.Visible);
            view.VerticalScrollBarVisibility.Should().Be(ScrollBarVisibility.Visible);
            view.Viewport.Should().Be(new Size(view.Width - 17, view.Height - 17));
            window.MouseWheel(start + new Vector(20, 20), new Vector(0, -3), RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
            view.Offset.Y.Should().BeGreaterThan(0);
        });
        run.Errors.Should().BeEmpty();
    }

    // #7495: a form with no right-edge box keeps the events it had, by code and by a person's hand.
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(1.5)]
    public void A_form_with_a_left_box_uses_the_measured_minimized_workspace(double scaling)
    {
        var run = Run("""
            MDIForm1.Show
            DoEvents
            MDIForm1.Width = MDIForm1.Width + 1500
            MDIForm1.Height = MDIForm1.Height + 900
            Debug.Print "drag"
            DoEvents
            Debug.Print "maximize"
            DoEvents
            Debug.Print "minimize"
            DoEvents
            Debug.Print "restore"
            DoEvents
            Debug.Print "end|" & MDIForm1.WindowState
            """, scaling: scaling, mdiBlocks: Blocks(Picture("Picture3", 3, 0), Menu),
            mdiResize: """Debug.Print ScaleWidth & "|" & ScaleHeight & "|" & WindowState""", mdiEvents: PictureResize(3),
            onOutput: (window, line) =>
            {
                if (line == "drag")
                    typeof(IWindowImpl).GetMethod("Resize", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                        .Invoke(window.PlatformImpl, [new Size(500, 400), WindowResizeReason.User]);
                else if (line is "maximize" or "minimize" or "restore")
                    window.WindowState = line == "maximize" ? WindowState.Maximized
                        : line == "minimize" ? WindowState.Minimized : WindowState.Normal;
                else
                    return;
                Dispatcher.UIThread.RunJobs();
            });

        run.Errors.Should().BeEmpty();
        // Non-minimized rows recorded from main at ec1a6781f, before right-edge boxes. #7725 rz2 measures the minimized workspace.
        run.Log.Should().Equal(
            "MDIForm1 Initialize", "MDIForm1 Load|False", "MDIForm1 Resize", "3600|2655|0", "P3 Resize|900|2715",
            "MDIForm1 Activate", "MDIForm1 Resize", "5100|2655|0", "MDIForm1 Resize", "5100|3555|0",
            "P3 Resize|900|3615", "drag", "MDIForm1 Resize", "6540|5640|0", "P3 Resize|900|5700", "maximize",
            "MDIForm1 Resize", "6540|5640|2", "minimize", "MDIForm1 Resize", "0|0|1", "restore",
            "MDIForm1 Resize", "6540|5640|0", "end|0");
    }

    // #7725, oracle PR #7780: each step logs the events inside the statement and at DoEvents,
    // then WindowState, outer geometry, workspace and every box's geometry in name order.
    [AvaloniaTheory]
    [InlineData("rz1", 1)]
    [InlineData("rz1", 1.5)]
    [InlineData("rz2", 1)]
    [InlineData("rz2", 1.5)]
    [InlineData("rz3", 1)]
    [InlineData("rz3", 1.5)]
    [InlineData("l2a", 1)]
    [InlineData("l2a", 1.5)]
    [InlineData("l2b", 1)]
    [InlineData("l2b", 1.5)]
    [InlineData("l2t", 1)]
    [InlineData("l2t", 1.5)]
    [InlineData("r2a", 1)]
    [InlineData("r2a", 1.5)]
    [InlineData("r2b", 1)]
    [InlineData("r2b", 1.5)]
    [InlineData("lr", 1)]
    [InlineData("lr", 1.5)]
    public void Side_picture_boxes_match_the_measured_resize_sequence(string probe, double scaling) =>
        AssertResizeSequence(probe, scaling);

    [AvaloniaTheory]
    [InlineData("rz1", 1)]
    [InlineData("rz1", 1.5)]
    [InlineData("rz2", 1)]
    [InlineData("rz2", 1.5)]
    [InlineData("rz3", 1)]
    [InlineData("rz3", 1.5)]
    public void Side_picture_boxes_match_the_measured_sizes_with_late_window_state_reports(string probe, double scaling) =>
        AssertResizeSequence(probe, scaling, late: true);

    // #7725 round 2: the three nonvisual controls, together or alone, give the same rows as rz1.
    [AvaloniaTheory]
    [InlineData("all", 1)]
    [InlineData("all", 1.5)]
    [InlineData("Timer", 1)]
    [InlineData("CommonDialog", 1)]
    [InlineData("ImageList", 1)]
    public void Nonvisual_controls_leave_the_measured_right_box_layout_alone(string controls, double scaling)
    {
        var (blocks, lastStep) = controls switch
        {
            "all" => (Blocks(Timer, CommonDialog, ImageList), OneSideBoxStatements.Length),
            "Timer" => (Timer, 3),
            "CommonDialog" => (CommonDialog, 11),
            "ImageList" => (ImageList, 8),
            _ => throw new ArgumentOutOfRangeException(nameof(controls)),
        };
        AssertResizeSequence("rz1", scaling, extraBlocks: blocks, lastStep: lastStep);
    }

    [AvaloniaFact]
    public void Two_side_boxes_with_a_Timer_refuse_before_Initialize() =>
        Refuses(Blocks(Pair(3, 0, 4, 8400), Timer), "MDIForm (PictureBox.Align)");

    private static void AssertResizeSequence(string probe, double scaling, bool late = false, string extraBlocks = "", int? lastStep = null)
    {
        var twoBoxes = probe is not ("rz1" or "rz2" or "rz3");
        var names = twoBoxes ? new[] { "PictureA", "PictureB" }
            : probe == "rz3" ? new[] { "Picture1", "Picture2", "Picture3" } : ["Picture3"];
        var statements = twoBoxes ? TwoSideBoxStatements : OneSideBoxStatements;
        if (lastStep is { } endStep)
            statements = statements[..endStep];
        var expected = ResizeLog(probe).ReplaceLineEndings("\n").Split('\n');
        var main = statements.Select((statement, index) => $"""
            Debug.Print "step {index + 1}"
            {statement}
            Debug.Print "returned"
            DoEvents
            DoEvents
            {OuterGeometry}
            {string.Join("\n", names.Select(BoxSnapshot))}
            """);
        var run = Run(Blocks(main.ToArray()), scaling: scaling,
            mdiBlocks: Blocks(ResizeProject(probe), extraBlocks), mdiEvents: Blocks(names.Select(LogBoxResize).ToArray()),
            mdiResize: LogResizeExtent,
            mdiClientWidth: twoBoxes ? 9000 : 4560, mdiClientHeight: twoBoxes ? 6000 : 3015,
            clientWidth: probe == "rz3" ? 2970 : 2580,
            clientHeight: probe == "rz3" ? 780 : 1290,
            onOutput: (window, line) => ReportMeasuredMaximizedWindow(window, line, late),
            form1Events: """
                Private Sub Form_GotFocus()
                    Debug.Print "Form1 GotFocus"
                End Sub
                """);

        run.Errors.Should().BeEmpty();
        using var assertions = new AssertionScope();
        for (var index = 0; index < statements.Length; index++)
        {
            var begin = run.Log.IndexOf($"step {index + 1}");
            var end = index == statements.Length - 1 ? run.Log.Count : run.Log.IndexOf($"step {index + 2}");
            begin.Should().BeGreaterThanOrEqualTo(0, statements[index]);
            var lines = run.Log.Skip(begin + 1).Take(end - begin - 1)
                .Where(line => line is not ("MDIForm1 Initialize" or "Form1 Initialize" or "MDIForm1 Deactivate"))
                .Select(line => line == "MDIForm1 Load|False" ? "MDIForm1 Load" : line).ToList();
            var expectedStep = expected[index];
            if (statements[index].StartsWith("MDIForm1.WindowState", StringComparison.Ordinal))
            {
                var parts = expectedStep.Split(" / ", 3);
                var geometry = parts[2].Split(',');
                lines.Where(line => line.StartsWith("extent:", StringComparison.Ordinal)).Should()
                    .Equal($"extent:{geometry[0]},{geometry[3]},{geometry[4]}");
                if (late && (geometry[0] == "2" || expected[index - 1].Contains(" / 2,", StringComparison.Ordinal)))
                    expectedStep = $" / {parts[0]} / {parts[2]}";
            }
            lines.RemoveAll(line => line.StartsWith("extent:", StringComparison.Ordinal));
            var returned = lines.IndexOf("returned");
            returned.Should().BeGreaterThanOrEqualTo(0, statements[index]);
            var during = string.Join(",", lines.Take(returned));
            var after = string.Join(",", lines.Skip(returned + 1).Take(lines.Count - returned - names.Length - 2));
            var reads = string.Join(" / ", lines.TakeLast(names.Length + 1));
            $"{during} / {after} / {reads}".Should().Be(expectedStep, "{0}, step {1}: {2}", probe, index + 1, statements[index]);
        }
    }

    private static string ResizeProject(string probe) => Blocks(
        "   ClientLeft = 60", "   ClientTop = 345", "   StartUpPosition = 0", probe switch
        {
            "rz1" => Blocks(Picture("Picture3", 4, 0), Menu),
            "rz2" => Blocks(Picture("Picture3", 3, 0), Menu),
            "rz3" => Blocks(Picture("Picture3", 4, 2), Picture("Picture2", 2, 1), Picture("Picture1", 1, 0), Menu),
            "l2a" => Pair(3, 0, 3, 900),
            "l2b" => Pair(3, 900, 3, 0),
            "l2t" => Pair(3, 0, 3, 0),
            "r2a" => Pair(4, 7800, 4, 8400),
            "r2b" => Pair(4, 8400, 4, 7800),
            "lr" => Pair(3, 0, 4, 8400),
            _ => throw new ArgumentOutOfRangeException(nameof(probe)),
        });

    private static string Pair(int edgeA, int leftA, int edgeB, int leftB) =>
        Blocks(Picture("PictureA", edgeA, 0, $"Left = {leftA}"),
            Picture("PictureB", edgeB, 1, $"Left = {leftB}\r\n   Width = 600"));

    private static readonly string OuterGeometry = $"""
        Debug.Print MDIForm1.WindowState & "," & {Geometry("MDIForm1").Replace("|", ",")} & "," & MDIForm1.ScaleWidth & "," & MDIForm1.ScaleHeight
        """;

    private static string BoxSnapshot(string name) => $"""
        If Not MDIForm1.{name}.Visible Then
            Debug.Print "hidden,";
        End If
        Debug.Print {Geometry($"MDIForm1.{name}").Replace("|", ",")}
        """;

    private static string LogBoxResize(string name) => $"""
        Private Sub {name}_Resize()
            Debug.Print "{name[^1]}:" & {Geometry(name).Replace("|", ",")}
        End Sub
        """;

    private const string LogResizeExtent = """
        Debug.Print "extent:" & Me.WindowState & "," & Me.Width & "," & Me.Height
        """;

    private static void ReportMeasuredMaximizedWindow(VBFormRuntime window, string line, bool late = false)
    {
        if (line != "MDIForm1 Initialize")
            return;
        var normalSize = default(Size);
        var normalPosition = default(PixelPoint);
        var maximized = false;
        void Deliver(Action report)
        {
            if (late)
                Dispatcher.UIThread.Post(report, DispatcherPriority.Background);
            else
                report();
        }
        void ReportMaximized()
        {
            if (!maximized)
            {
                normalSize = window.ClientSize;
                normalPosition = window.Position;
            }
            // Headless has no window manager. Deliver the VB6 probe desktop's maximized client as a platform report.
            window.Position = new PixelPoint((int)(-8 * window.DesktopScaling), (int)(-8 * window.DesktopScaling));
            ReportStateSize(window, new Size(1024, 705));
            maximized = true;
        }
        window.Opened += (_, _) =>
        {
            if (window.WindowState == WindowState.Maximized)
                Deliver(ReportMaximized);
        };
        window.PropertyChanged += (_, change) =>
        {
            if (change.Property != Window.WindowStateProperty)
                return;
            if (window.WindowState == WindowState.Maximized)
                Deliver(ReportMaximized);
            else if (window.WindowState == WindowState.Normal && maximized)
            {
                Deliver(() =>
                {
                    window.Position = normalPosition;
                    ReportStateSize(window, normalSize);
                    maximized = false;
                });
            }
            else if (window.WindowState is WindowState.Minimized or WindowState.Normal)
            {
                // The measured minimize/restore keeps the client size. A duplicate platform report adds no event.
                var size = window.ClientSize;
                Deliver(() => ReportStateSize(window, size));
            }
        };
    }

    // #7725 round 2: VB6 has not been measured when maximizing returns no new client size.
    [AvaloniaFact]
    public void Maximizing_without_a_platform_size_report_raises_no_Resize()
    {
        var run = Run("""
            MDIForm1.Show
            DoEvents
            Debug.Print "maximizing"
            MDIForm1.WindowState = 2
            Debug.Print "returned"
            DoEvents
            DoEvents
            Debug.Print "state:" & MDIForm1.WindowState
            """, mdiBlocks: ResizeProject("rz1"), mdiEvents: LogBoxResize("Picture3"),
            mdiClientWidth: 15360, mdiClientHeight: 10575);
        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != "maximizing").Should().Equal("maximizing", "returned", "state:2");
    }

    private static void ReportStateSize(VBFormRuntime window, Size size)
    {
        Report(window, size, WindowResizeReason.Unspecified);
        // Deliver the platform notification while the WindowState setter is on the stack. The headless
        // resize also sends a later notification, which must not raise a second VB Resize.
        var resized = (Action<Size, WindowResizeReason>)typeof(ITopLevelImpl)
            .GetProperty("Resized", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .GetValue(window.PlatformImpl)!;
        resized(size, WindowResizeReason.Unspecified);
    }

    private static readonly string[] OneSideBoxStatements =
    [
        "MDIForm1.Show",
        "Form1.Show",
        "MDIForm1.Width = MDIForm1.Width - 600",
        "MDIForm1.Height = MDIForm1.Height - 450",
        "MDIForm1.Move 300, 300, MDIForm1.Width + 900, MDIForm1.Height + 750",
        "MDIForm1.Move 300, 300, MDIForm1.Width - 750, MDIForm1.Height - 600",
        "MDIForm1.Move 300, 300, MDIForm1.Width + 600, MDIForm1.Height - 300",
        "MDIForm1.Picture3.Width = 1500",
        "MDIForm1.Picture3.Width = 0",
        "MDIForm1.Picture3.Width = 900",
        "MDIForm1.WindowState = 2",
        "MDIForm1.WindowState = 0",
        "MDIForm1.WindowState = 1",
        "MDIForm1.WindowState = 0",
        "MDIForm1.WindowState = 1",
        "MDIForm1.WindowState = 2",
        "MDIForm1.WindowState = 0",
        "MDIForm1.Picture3.Visible = False",
        "MDIForm1.Picture3.Visible = True",
        "MDIForm1.mnuFile.Visible = False",
        "MDIForm1.mnuFile.Visible = True",
    ];

    private static readonly string[] TwoSideBoxStatements =
    [
        "MDIForm1.Show",
        "Form1.Show",
        "MDIForm1.Width = MDIForm1.Width + 1500",
        "MDIForm1.Height = MDIForm1.Height + 900",
        "MDIForm1.PictureA.Width = 1200",
        "MDIForm1.PictureB.Width = 900",
        "MDIForm1.PictureA.Visible = False",
        "MDIForm1.PictureA.Visible = True",
        "MDIForm1.PictureB.Visible = False",
        "MDIForm1.PictureB.Visible = True",
    ];

    private static string ResizeLog(string probe) => probe switch
    {
        "rz1" => """
            MDIForm1 Load,MDIForm1 Resize,3:3660,0,900,2715 / MDIForm1 Activate / 0,-60,-120,4800,3600,3600,2655 / 3660,0,900,2715
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,4800,3600,3600,2655 / 3660,0,900,2715
            MDIForm1 Resize /  / 0,-60,-120,4200,3600,3000,2655 / 3060,0,900,2715
            MDIForm1 Resize,3:3060,0,900,2265 /  / 0,-60,-120,4200,3150,3000,2205 / 3060,0,900,2265
            MDIForm1 Resize,3:3960,0,900,3015 /  / 0,300,300,5100,3900,3900,2955 / 3960,0,900,3015
            MDIForm1 Resize,3:3210,0,900,2415 /  / 0,300,300,4350,3300,3150,2355 / 3210,0,900,2415
            MDIForm1 Resize,3:3810,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
            3:3210,0,1500,2115 /  / 0,300,300,4950,3000,3150,2055 / 3210,0,1500,2115
            3:4695,0,15,2115 /  / 0,300,300,4950,3000,4635,2055 / 4695,0,15,2115
            3:3810,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
            MDIForm1 Resize,3:14460,0,900,10275 /  / 2,-120,-120,15600,11160,14400,10215 / 14460,0,900,10275
            MDIForm1 Resize,3:3810,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 3810,0,900,2115
            MDIForm1 Resize /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 3810,0,900,2115
            MDIForm1 Resize,3:14460,0,900,10275 /  / 2,-120,-120,15600,11160,14400,10215 / 14460,0,900,10275
            MDIForm1 Resize,3:3810,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
             /  / 0,300,300,4950,3000,4650,2055 / hidden,3810,0,900,2115
             /  / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
             / MDIForm1 Resize,3:3810,0,900,2415 / 0,300,300,4950,3000,3750,2355 / 3810,0,900,2415
             / MDIForm1 Resize,3:3810,0,900,2115 / 0,300,300,4950,3000,3750,2055 / 3810,0,900,2115
            """,
        "rz2" => """
            MDIForm1 Load,MDIForm1 Resize,3:0,0,900,2715 / MDIForm1 Activate / 0,-60,-120,4800,3600,3600,2655 / 0,0,900,2715
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,4800,3600,3600,2655 / 0,0,900,2715
            MDIForm1 Resize /  / 0,-60,-120,4200,3600,3000,2655 / 0,0,900,2715
            MDIForm1 Resize,3:0,0,900,2265 /  / 0,-60,-120,4200,3150,3000,2205 / 0,0,900,2265
            MDIForm1 Resize,3:0,0,900,3015 /  / 0,300,300,5100,3900,3900,2955 / 0,0,900,3015
            MDIForm1 Resize,3:0,0,900,2415 /  / 0,300,300,4350,3300,3150,2355 / 0,0,900,2415
            MDIForm1 Resize,3:0,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
            3:0,0,1500,2115 /  / 0,300,300,4950,3000,3150,2055 / 0,0,1500,2115
            3:0,0,15,2115 /  / 0,300,300,4950,3000,4635,2055 / 0,0,15,2115
            3:0,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
            MDIForm1 Resize,3:0,0,900,10275 /  / 2,-120,-120,15600,11160,14400,10215 / 0,0,900,10275
            MDIForm1 Resize,3:0,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 0,0,900,2115
            MDIForm1 Resize /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 0,0,900,2115
            MDIForm1 Resize,3:0,0,900,10275 /  / 2,-120,-120,15600,11160,14400,10215 / 0,0,900,10275
            MDIForm1 Resize,3:0,0,900,2115 /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
             /  / 0,300,300,4950,3000,4650,2055 / hidden,0,0,900,2115
             /  / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
             / MDIForm1 Resize,3:0,0,900,2415 / 0,300,300,4950,3000,3750,2355 / 0,0,900,2415
             / MDIForm1 Resize,3:0,0,900,2115 / 0,300,300,4950,3000,3750,2055 / 0,0,900,2115
            """,
        "rz3" => """
            MDIForm1 Load,MDIForm1 Resize,1:0,0,4560,600,2:0,2415,4560,300,3:3660,600,900,1815 / MDIForm1 Activate / 0,-60,-120,4800,3600,3600,1755 / 0,0,4560,600 / 0,2415,4560,300 / 3660,600,900,1815
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,4800,3600,3600,1755 / 0,0,4560,600 / 0,2415,4560,300 / 3660,600,900,1815
            MDIForm1 Resize,1:0,0,3960,600,2:0,2415,3960,300 /  / 0,-60,-120,4200,3600,3000,1500 / 0,0,3960,600 / 0,2415,3960,300 / 3060,600,900,1815
            MDIForm1 Resize,3:3060,600,900,1365 /  / 0,-60,-120,4200,3150,2745,1050 / 0,0,3960,600 / 0,1965,3960,300 / 3060,600,900,1365
            MDIForm1 Resize,1:0,0,4860,600,2:0,2715,4860,300,3:3960,600,900,2115 /  / 0,300,300,5100,3900,3900,2055 / 0,0,4860,600 / 0,2715,4860,300 / 3960,600,900,2115
            MDIForm1 Resize,1:0,0,4110,600,2:0,2115,4110,300,3:3210,600,900,1515 /  / 0,300,300,4350,3300,2895,1200 / 0,0,4110,600 / 0,2115,4110,300 / 3210,600,900,1515
            MDIForm1 Resize,1:0,0,4710,600,2:0,1815,4710,300,3:3810,600,900,1215 /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            3:3210,600,1500,1215 /  / 0,300,300,4950,3000,2895,900 / 0,0,4710,600 / 0,1815,4710,300 / 3210,600,1500,1215
            3:4695,600,15,1215 /  / 0,300,300,4950,3000,4380,1155 / 0,0,4710,600 / 0,1815,4710,300 / 4695,600,15,1215
            3:3810,600,900,1215 /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            MDIForm1 Resize,1:0,0,15360,600,2:0,9975,15360,300,3:14460,600,900,9375 /  / 2,-120,-120,15600,11160,14400,9315 / 0,0,15360,600 / 0,9975,15360,300 / 14460,600,900,9375
            MDIForm1 Resize,1:0,0,4710,600,2:0,1815,4710,300,3:3810,600,900,1215 /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            MDIForm1 Resize /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            MDIForm1 Resize /  / 1,-480000,-480000,2400,420,0,0 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            MDIForm1 Resize,1:0,0,15360,600,2:0,9975,15360,300,3:14460,600,900,9375 /  / 2,-120,-120,15600,11160,14400,9315 / 0,0,15360,600 / 0,9975,15360,300 / 14460,600,900,9375
            MDIForm1 Resize,1:0,0,4710,600,2:0,1815,4710,300,3:3810,600,900,1215 /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
             /  / 0,300,300,4950,3000,4395,1155 / 0,0,4710,600 / 0,1815,4710,300 / hidden,3810,600,900,1215
             /  / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
             / MDIForm1 Resize,3:3810,600,900,1515 / 0,300,300,4950,3000,3750,1455 / 0,0,4710,600 / 0,2115,4710,300 / 3810,600,900,1515
             / MDIForm1 Resize,3:3810,600,900,1215 / 0,300,300,4950,3000,3495,1155 / 0,0,4710,600 / 0,1815,4710,300 / 3810,600,900,1215
            """,
        "l2a" => """
            MDIForm1 Load,MDIForm1 Resize,A:0,0,900,6000,B:900,0,600,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 0,0,900,6000 / 900,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 0,0,900,6000 / 900,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 0,0,900,6000 / 900,0,600,6000
            MDIForm1 Resize,A:0,0,900,6900,B:900,0,600,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 0,0,900,6900 / 900,0,600,6900
            A:0,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 0,0,1200,6900 / 1200,0,600,6900
            B:1200,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 1200,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,0,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 1200,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 0,0,1200,6900 / hidden,1200,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 1200,0,900,6900
            """,
        "l2b" => """
            MDIForm1 Load,MDIForm1 Resize,B:0,0,600,6000,A:600,0,900,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 600,0,900,6000 / 0,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 600,0,900,6000 / 0,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 600,0,900,6000 / 0,0,600,6000
            MDIForm1 Resize,B:0,0,600,6900,A:600,0,900,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 600,0,900,6900 / 0,0,600,6900
            A:600,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 600,0,1200,6900 / 0,0,600,6900
            B:0,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 0,0,1200,6900 / hidden,0,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
            """,
        "l2t" => """
            MDIForm1 Load,MDIForm1 Resize,B:0,0,600,6000,A:600,0,900,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 600,0,900,6000 / 0,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 600,0,900,6000 / 0,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 600,0,900,6000 / 0,0,600,6000
            MDIForm1 Resize,B:0,0,600,6900,A:600,0,900,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 600,0,900,6900 / 0,0,600,6900
            A:600,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 600,0,1200,6900 / 0,0,600,6900
            B:0,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 0,0,1200,6900 / hidden,0,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 900,0,1200,6900 / 0,0,900,6900
            """,
        "r2a" => """
            MDIForm1 Load,MDIForm1 Resize,B:8400,0,600,6000,A:7500,0,900,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 7500,0,900,6000 / 8400,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 7500,0,900,6000 / 8400,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 9000,0,900,6000 / 9900,0,600,6000
            MDIForm1 Resize,B:9900,0,600,6900,A:9000,0,900,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 9000,0,900,6900 / 9900,0,600,6900
            A:8700,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 8700,0,1200,6900 / 9900,0,600,6900
            B:9600,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 8400,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,8400,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 8400,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 9300,0,1200,6900 / hidden,9600,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 8400,0,1200,6900 / 9600,0,900,6900
            """,
        "r2b" => """
            MDIForm1 Load,MDIForm1 Resize,A:8100,0,900,6000,B:7500,0,600,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 8100,0,900,6000 / 7500,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 8100,0,900,6000 / 7500,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 9600,0,900,6000 / 9000,0,600,6000
            MDIForm1 Resize,A:9600,0,900,6900,B:9000,0,600,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 9600,0,900,6900 / 9000,0,600,6900
            A:9300,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 9300,0,1200,6900 / 8700,0,600,6900
            B:8400,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 9300,0,1200,6900 / 8400,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,9300,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 9300,0,1200,6900 / 8400,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 9300,0,1200,6900 / hidden,8400,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 9300,0,1200,6900 / 8400,0,900,6900
            """,
        "lr" => """
            MDIForm1 Load,MDIForm1 Resize,A:0,0,900,6000,B:8400,0,600,6000 / MDIForm1 Activate / 0,-60,-120,9240,6585,7440,5940 / 0,0,900,6000 / 8400,0,600,6000
            Form1 Load,Form1 Resize / Form1 Activate,Form1 GotFocus / 0,-60,-120,9240,6585,7440,5940 / 0,0,900,6000 / 8400,0,600,6000
            MDIForm1 Resize /  / 0,-60,-120,10740,6585,8940,5940 / 0,0,900,6000 / 9900,0,600,6000
            MDIForm1 Resize,A:0,0,900,6900,B:9900,0,600,6900 /  / 0,-60,-120,10740,7485,8940,6840 / 0,0,900,6900 / 9900,0,600,6900
            A:0,0,1200,6900 /  / 0,-60,-120,10740,7485,8640,6840 / 0,0,1200,6900 / 9900,0,600,6900
            B:9600,0,900,6900 /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,9540,6840 / hidden,0,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 9600,0,900,6900
             /  / 0,-60,-120,10740,7485,9240,6840 / 0,0,1200,6900 / hidden,9600,0,900,6900
             /  / 0,-60,-120,10740,7485,8340,6840 / 0,0,1200,6900 / 9600,0,900,6900
            """,
        _ => throw new ArgumentOutOfRangeException(nameof(probe)),
    };

    // #7725 rf1–rf4, rf1t–rf4t and rl1–rl4. The first picture Resizes run inside the assignment.
    [AvaloniaTheory]
    [InlineData("right", "Resize", "width", 1)]
    [InlineData("right", "Resize", "width", 1.5)]
    [InlineData("right", "Resize", "pump", 1)]
    [InlineData("right", "Resize", "pump", 1.5)]
    [InlineData("right", "Resize", "wider", 1)]
    [InlineData("right", "Resize", "wider", 1.5)]
    [InlineData("right", "Resize", "taller", 1)]
    [InlineData("right", "Resize", "taller", 1.5)]
    [InlineData("three", "Resize", "width", 1)]
    [InlineData("three", "Resize", "width", 1.5)]
    [InlineData("three", "Resize", "pump", 1)]
    [InlineData("three", "Resize", "pump", 1.5)]
    [InlineData("three", "Resize", "wider", 1)]
    [InlineData("three", "Resize", "wider", 1.5)]
    [InlineData("three", "Resize", "taller", 1)]
    [InlineData("three", "Resize", "taller", 1.5)]
    [InlineData("right", "Load", "width", 1)]
    [InlineData("right", "Load", "width", 1.5)]
    [InlineData("right", "Load", "pump", 1)]
    [InlineData("right", "Load", "pump", 1.5)]
    [InlineData("right", "Load", "wider", 1)]
    [InlineData("right", "Load", "wider", 1.5)]
    [InlineData("right", "Load", "taller", 1)]
    [InlineData("right", "Load", "taller", 1.5)]
    public void Initial_assignment_dispatches_the_first_picture_resizes(string layout, string handler, string change, double scaling)
    {
        var statement = change switch
        {
            "width" => "Picture3.Width = 1200",
            "pump" => "DoEvents\r\nPicture3.Width = 1200",
            "wider" => "Width = Width + 600",
            "taller" => "Height = Height + 600",
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        var code = $"""
            Static assigned As Boolean
            If Not assigned Then
                assigned = True
                Debug.Print "starting"
                {statement}
                Debug.Print "finished"
            End If
            """;
        var three = layout == "three";
        var names = three ? new[] { "Picture1", "Picture2", "Picture3" } : ["Picture3"];
        var followUp = !three && handler == "Resize" ? $"""
            MDIForm1.Picture3.Width = 1500
            Debug.Print "assigned"
            DoEvents
            DoEvents
            {OuterGeometry}
            {BoxSnapshot("Picture3")}
            """ : "";
        var run = Run($"""
            MDIForm1.Show
            Debug.Print "shown"
            DoEvents
            DoEvents
            {OuterGeometry}
            {string.Join("\n", names.Select(BoxSnapshot))}
            {followUp}
            """, scaling: scaling, mdiBlocks: ResizeProject(three ? "rz3" : "rz1"),
            mdiLoad: handler == "Load" ? code : "", mdiResize: handler == "Resize" ? code : "",
            mdiEvents: Blocks(names.Select(LogBoxResize).ToArray()));

        run.Errors.Should().BeEmpty();
        var (position, outer, scale) = (three, change) switch
        {
            (false, "wider") => ("4260,0,900,2715", "5400,3600", "4200,2655"),
            (false, "taller") => ("3660,0,900,3315", "4800,4200", "3600,3255"),
            (false, _) => ("3360,0,1200,2715", "4800,3600", "3300,2655"),
            (true, "wider") => ("4260,600,900,1815", "5400,3600", "4200,1755"),
            (true, "taller") => ("3660,600,900,2415", "4800,4200", "3600,2355"),
            (true, _) => ("3360,600,1200,1815", "4800,3600", "3300,1755"),
        };
        var horizontal = change switch
        {
            "wider" => new[] { "0,0,5160,600", "0,2415,5160,300" },
            "taller" => ["0,0,4560,600", "0,3015,4560,300"],
            _ => ["0,0,4560,600", "0,2415,4560,300"],
        };
        var expected = new System.Collections.Generic.List<string> { "MDIForm1 Initialize", "MDIForm1 Load|False" };
        if (handler == "Resize")
            expected.Add("MDIForm1 Resize");
        expected.Add("starting");
        if (change == "pump" && handler == "Resize")
            expected.Add("MDIForm1 Activate");
        if (change is "wider" or "taller")
            expected.Add("MDIForm1 Resize");
        if (three)
            expected.AddRange([$"1:{horizontal[0]}", $"2:{horizontal[1]}"]);
        expected.Add($"3:{position}");
        if (change is "width" or "pump")
            expected.Add($"3:{position}");
        expected.Add("finished");
        if (handler == "Load")
            expected.Add("MDIForm1 Resize");
        expected.Add("shown");
        if (change != "pump" || handler == "Load")
            expected.Add("MDIForm1 Activate");
        expected.Add($"0,-60,-120,{outer},{scale}");
        if (three)
            expected.AddRange(horizontal);
        expected.Add(position);
        if (followUp.Length != 0)
        {
            var (box, workspace) = change switch
            {
                "wider" => ("3660,0,1500,2715", "3600,2655"),
                "taller" => ("3060,0,1500,3315", "3000,3255"),
                _ => ("3060,0,1500,2715", "3000,2655"),
            };
            expected.AddRange([$"3:{box}", "assigned", $"0,-60,-120,{outer},{workspace}", box]);
        }
        run.Log.Should().Equal(expected);
    }

    // #7725 rw1 and rw2. A saved minimized window first activates when it is restored.
    [AvaloniaTheory]
    [InlineData(1, 1, false)]
    [InlineData(2, 1, false)]
    [InlineData(1, 1.5, false)]
    [InlineData(2, 1.5, false)]
    [InlineData(1, 1, true)]
    [InlineData(2, 1, true)]
    [InlineData(1, 1.5, true)]
    [InlineData(2, 1.5, true)]
    public void A_saved_window_state_raises_the_measured_show_and_restore_events(int state, double scaling, bool late)
    {
        var run = Run($"""
            MDIForm1.Show
            Debug.Print "shown"
            DoEvents
            DoEvents
            {OuterGeometry}
            {BoxSnapshot("Picture3")}
            MDIForm1.WindowState = 0
            Debug.Print "restored"
            DoEvents
            DoEvents
            {OuterGeometry}
            {BoxSnapshot("Picture3")}
            """, scaling: scaling, mdiBlocks: Blocks(ResizeProject("rz1"), $"WindowState = {state}"),
            mdiEvents: LogBoxResize("Picture3"), mdiResize: LogResizeExtent,
            onOutput: (window, line) => ReportMeasuredMaximizedWindow(window, line, late));

        run.Errors.Should().BeEmpty();
        string[] showResize = state == 1 ? ["MDIForm1 Resize", "extent:1,2400,420"]
            : ["MDIForm1 Resize", "extent:2,15600,11160", "3:14460,0,900,10275"];
        string[] restoreResize = ["MDIForm1 Resize", "extent:0,4800,3600", "3:3660,0,900,2715"];
        var lateSize = late && state == 2;
        var shown = state == 1 ? new[] { "1,-480000,-480000,2400,420,0,0", "3660,0,900,2730" }
            : ["MDIForm1 Activate", "2,-120,-120,15600,11160,14400,10215", "14460,0,900,10275"];
        var activation = state == 1 ? new[] { "MDIForm1 Activate" } : [];
        string[] showEvents = lateSize ? ["shown", .. showResize] : [.. showResize, "shown"];
        string[] restoreEvents = lateSize ? ["restored", .. restoreResize] : [.. restoreResize, "restored"];
        string[] expected = ["MDIForm1 Initialize", "MDIForm1 Load|False",
            .. showEvents, .. shown, .. restoreEvents, .. activation,
            "0,-60,-120,4800,3600,3600,2655", "3660,0,900,2715"];
        run.Log.Should().Equal(expected);
    }

    private static void Refuses(string blocks, string feature, string? statement = null, IDeserializeErrorSink? errorSink = null,
        string mdiLoad = "", Action<VBFormRuntime, string>? onOutput = null, double scaling = 1, string mdiResize = "")
    {
        var run = Run(statement ?? "Load MDIForm1", mdiBlocks: blocks, errorSink: errorSink, mdiLoad: mdiLoad,
            onOutput: onOutput, scaling: scaling, mdiResize: mdiResize);
        AssertRefusal(run, feature);
        if (statement is null)
            run.Log.Should().BeEmpty();
    }

    private static void AssertRefusal(Result run, string feature)
    {
        var refusal = run.Errors.Should().ContainSingle().Which;
        var named = refusal.Should().BeOfType<MDIFormRunRefusal>("the statement should refuse the MDI feature: {0}", refusal.Message).Which;
        named.Feature.Should().Be(feature);
        named.Message.Should().Contain(feature).And.Contain("#5313");
    }
}
