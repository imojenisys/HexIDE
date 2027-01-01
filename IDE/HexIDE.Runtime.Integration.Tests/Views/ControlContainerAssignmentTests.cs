using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code: docs/vb6-fidelity-oracle/a-controls-container-set-at-run-time.md.
public class ControlContainerAssignmentTests
{
    private const string Boxes = """
        Begin VB.PictureBox P1
           Height = 2300
           Width = 3000
           Begin VB.CommandButton In1
              Height = 377
              Width = 903
           End
           Begin VB.PictureBox P3
              Height = 300
              Width = 300
           End
        """ + "\n" + WindowlessResidents + "\n" + """
        End
        Begin VB.PictureBox P2
           ScaleMode = 3
           Left = 3000
           Height = 2300
           Width = 3000
        End
        Begin VB.Frame Fr
           Left = 100
           Top = 2600
           Height = 1300
           Width = 2700
        End
        """;

    private const string WindowlessResidents = """
           Begin VB.Label InLabel
              Height = 307
              Width = 911
           End
           Begin VB.Shape InShape
              Height = 300
              Width = 300
           End
        """;

    private const string Controls = """
        Begin VB.CommandButton Cm
           Left = 601
           Top = 707
           Width = 903
           Height = 377
           TabIndex = 5
        End
        Begin VB.Label Lb
           Left = 301
           Top = 457
           Width = 911
           Height = 307
        End
        Begin VB.TextBox Tx
           Left = 100
           Top = 1200
           Width = 900
           Height = 300
        End
        Begin VB.Shape Sh
           Left = 2200
           Top = 1200
           Width = 300
           Height = 300
        End
        Begin VB.Line Ln
           X1 = 100
           Y1 = 1700
           X2 = 700
           Y2 = 1900
        End
        """;

    private const string ImageBlock = """
        Begin VB.Image Im
           Left = 1800
           Top = 1200
           Width = 300
           Height = 300
        End
        """;

    private const string FormControls = Controls + "\n" + ImageBlock;

    [AvaloniaTheory]
    [InlineData("Cm", "601,707,903,377", "40.06667,47.13334,60.2,25.13333")]
    [InlineData("Lb", "301,457,911,307", "20.06667,30.46667,60.73333,20.46667")]
    [InlineData("Tx", "100,1200,900,300", "6.666667,80,60,20")]
    [InlineData("Im", "1800,1200,300,300", "120,80,20,20")]
    [InlineData("Sh", "2200,1200,300,300", "146.6667,80,20,20")]
    [InlineData("Ln", "100,1700,700,1900", "6.666667,113.3333,46.66667,126.6667")]
    [InlineData("Fr", "100,2600,2700,1300", "6.666667,173.3333,180,86.66666")]
    public void Place_and_size_stay_in_twips(string name, string twips, string pixels) =>
        CheckGeometry(name, "", twips, twips, pixels, name == "Fr" ? null : twips);

    [AvaloniaTheory]
    [InlineData("Cm", "601,707,903,377", "40.06667,47.13334,60.2,25.13333")]
    [InlineData("Lb", "301,457,911,307", "20.06667,30.46667,60.73333,20.46667")]
    [InlineData("Sh", "2200,1200,300,300", "146.6667,80,20,20")]
    [InlineData("Ln", "100,1700,700,1900", "6.666667,113.3333,46.66667,126.6667")]
    public void A_pixel_form_reads_its_own_units_again(string name, string twips, string pixels) =>
        CheckGeometry(name, "ScaleMode = 3", pixels, twips, pixels, twips);

    [AvaloniaFact]
    public void A_user_scale_reads_its_own_units_again() =>
        CheckGeometry("Cm", "", "10.01667,17.65294,15.05,9.413234", "601,707,903,377",
            "40.06667,47.13334,60.2,25.13333", null, "Me.Scale (0, 0)-(100, 100)");

    private static void CheckGeometry(string name, string settings, string onForm, string inTwips, string inPixels,
        string? inFrame, string setup = "")
    {
        var members = name == "Ln" ? new[] { "X1", "Y1", "X2", "Y2" } : ["Left", "Top", "Width", "Height"];
        var values = string.Join(" & \",\" & ", members.Select(member => $"{name}.{member}"));
        var read = $"Debug.Print \">\" & {name}.Container.Name & \":\" & {values}";
        var change = setup.Length == 0 ? "" : "P1.ScaleMode = 3\n" + read + "\n";
        var boxes = name == "Im" ? Boxes.Replace(WindowlessResidents, "", StringComparison.Ordinal) : Boxes;
        var run = Run($"""
            {settings}
            {setup}
            {read}
            Set {name}.Container = P1
            {read}
            {change}
            Set {name}.Container = P2
            {read}
            {(inFrame is null ? "" : $"Set {name}.Container = Fr\n{read}\n")}
            Set {name}.Container = Me
            {read}
            """, controls: (name == "Im" ? ImageBlock : Controls) + "\n" + boxes);
        var expected = new List<string> { $">Form1:{onForm}", $">P1:{inTwips}" };
        if (setup.Length > 0) expected.Add($">P1:{inPixels}");
        expected.Add($">P2:{inPixels}");
        if (inFrame is not null) expected.Add($">Fr:{inFrame}");
        expected.Add($">Form1:{onForm}");
        Check(run, expected.ToArray());
    }

    [AvaloniaTheory]
    [InlineData("Set Cm.Container = P1")]
    [InlineData("Set Me.Cm.Container = P1")]
    [InlineData("Set Form1.Cm.Container = P1")]
    [InlineData("Set f.Cm.Container = P1")]
    [InlineData("Set Forms(0).Cm.Container = P1")]
    [InlineData("Set f!Cm.Container = P1")]
    [InlineData("Set o.Container = P1")]
    [InlineData("CallByName Cm, \"Container\", VbSet, P1")]
    public void Each_spelling_moves_the_same_control(string statement) => Check(Run($"""
        Dim f As Form, o As Object, i As Long, oldIndex As Long, oldTab As Integer
        Set f = Me
        Set o = Cm
        For i = 0 To Controls.Count - 1
            If Controls(i) Is Cm Then oldIndex = i
        Next
        Cm.Visible = False
        oldTab = Cm.TabIndex
        {statement}
        Debug.Print ">" & (Cm.Container Is P1) & "|" & (Cm.Parent Is Me)
        Debug.Print ">" & (Cm.TabIndex = oldTab) & "|" & (Controls(oldIndex) Is Cm) & "|" & Cm.Visible
        """), ">True|True", ">True|True|False");

    [AvaloniaTheory]
    [InlineData("Lb", 425)]
    [InlineData("Tx", 425)]
    [InlineData("Im", 425)]
    [InlineData("Timer1", 425)]
    [InlineData("Menu1", 425)]
    [InlineData("Status1", 425)]
    [InlineData("Cm", 425)]
    [InlineData("Nothing", 425)]
    [InlineData("Form2", 425)]
    [InlineData("Form2.OtherBox", 425)]
    [InlineData("New Collection", 425)]
    [InlineData("Arr", 425)]
    public void An_invalid_destination_leaves_the_control_where_it_was(string target, int error)
    {
        var run = Run($"""
            Dim o As Object
            Set o = Cm
            On Error Resume Next
            Set o.Container = {target}
            Debug.Print ">" & Err.Number
            Debug.Print ">" & o.Container.Name & "|" & o.Left & "|" & o.Top
            """, controls: FormControls + "\n" + Boxes + "\n" + """
            Begin VB.Timer Timer1
            End
            Begin VB.Menu Menu1
               Caption = "File"
            End
            Begin MSComctlLib.StatusBar Status1
               Align = 0
               Height = 300
               Width = 1500
            End
            Begin VB.CommandButton Arr
               Index = 0
            End
            """, other: "Begin VB.PictureBox OtherBox\nWidth = 1000\nHeight = 1000\nEnd");
        Check(run, $">{error}", ">Form1|601|707");
    }

    [AvaloniaTheory]
    [InlineData("Timer1", 438)]
    [InlineData("Menu1", 438)]
    public void Some_controls_have_no_Container(string name, int error) => Check(Run($"""
        Dim o As Object
        Set o = {name}
        On Error Resume Next
        Set o.Container = P1
        Debug.Print ">" & Err.Number
        """, controls: Boxes + "\nBegin VB.Timer Timer1\nEnd\nBegin VB.Menu Menu1\nCaption = \"File\"\nEnd"), $">{error}");

    // To read, to Set and to assign: in-box-controls-the-commondialog.md, "It has no Container, Left or Top" (#9011).
    [AvaloniaTheory]
    [InlineData("VB.Timer")]
    [InlineData("MSComDlg.CommonDialog")]
    [InlineData("MSComctlLib.ImageList")]
    public void A_control_that_never_shows_has_no_Container_in_any_statement(string type) => Check(Run("""
        Dim o As Object, v
        Set o = Hidden1
        On Error Resume Next
        v = o.Container.Name: Debug.Print ">read " & Err.Number: Err.Clear
        Set o.Container = P1: Debug.Print ">set " & Err.Number: Err.Clear
        o.Container = 1: Debug.Print ">number " & Err.Number
        """, controls: Boxes + $"\nBegin {type} Hidden1\nEnd"), ">read 438", ">set 438", ">number 438");

    [AvaloniaFact]
    public void A_box_cannot_move_into_its_own_child() => Check(Run("""
        On Error Resume Next
        Set P1.Container = P3
        Debug.Print ">" & Err.Number & "|" & P1.Container.Name
        """), ">425|Form1");

    [AvaloniaTheory]
    [InlineData("Form1", 481)]
    [InlineData("5", 13)]
    public void Late_bound_Let_has_its_own_errors(string value, int error) => Check(Run($"""
        Dim o As Object
        Set o = Cm
        On Error Resume Next
        o.Container = {value}
        Debug.Print ">" & Err.Number & "|" & o.Container.Name
        """), $">{error}|Form1");

    [AvaloniaFact]
    public void Windowed_controls_go_to_the_front_even_on_the_same_canvas()
    {
        void Order(VBFormRuntime window, string line)
        {
            if (line == ">first") InFront(window).Should().Equal("Tx", "Cm", "In1", "P3");
            if (line == ">again") InFront(window).Should().Equal("Cm", "Tx", "In1", "P3");
        }
        Check(Run("""
            Set Cm.Container = P1
            Set Tx.Container = P1
            Debug.Print ">first"
            Set Cm.Container = P1
            Debug.Print ">again"
            """, onOutput: Order), ">first", ">again");
    }

    [AvaloniaTheory]
    [InlineData("Lb")]
    [InlineData("Sh")]
    [InlineData("Ln")]
    public void Windowless_controls_go_to_the_back_even_on_the_same_canvas(string name)
    {
        void Order(VBFormRuntime window, string line)
        {
            if (line is ">in" or ">again") InFront(window, windowless: true).Should().Equal("InLabel", "InShape", name);
            if (line == ">z") InFront(window, windowless: true).Should().Equal(name, "InLabel", "InShape");
        }
        Check(Run($"""
            Set {name}.Container = P1
            Debug.Print ">in"
            {name}.ZOrder
            Debug.Print ">z"
            Set {name}.Container = P1
            Debug.Print ">again"
            """, onOutput: Order), ">in", ">z", ">again");
    }

    [AvaloniaTheory]
    [InlineData("P1", "Form1", "P1", ">lost|>box")]
    [InlineData("P1", "P2", "P1", ">lost|>box")]
    [InlineData("Fr", "Form1", "Fr", ">lost")]
    [InlineData("Fr", "P2", "Fr", ">lost")]
    [InlineData("Form1", "P1", "Cm", "")]
    [InlineData("Form1", "Fr", "Cm", "")]
    public void Focus_moves_through_the_running_forms_dispatcher(string start, string destination, string active, string events)
    {
        var run = Run($"Set Cm.Container = {start}", show: true, formCode: $"""
            Public Sub MoveIt()
                Set Cm.Container = {destination}
            End Sub
            Private Sub Cm_GotFocus()
                Debug.Print ">got"
            End Sub
            Private Sub Cm_LostFocus()
                Debug.Print ">lost"
            End Sub
            Private Sub P1_GotFocus()
                Debug.Print ">box"
            End Sub
            """, input: window =>
        {
            var cm = Named(window, "Cm");
            var point = cm.TranslatePoint(new Point(20, 10), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            window.FocusManager!.GetFocusedElement().Should().BeSameAs(cm);
            VBDebugConsole.Emit(new Vb6Value(">move"));
            window.Context.ExecuteSub("MoveIt");
            Dispatcher.UIThread.RunJobs();
            window.ActiveControl.Should().BeSameAs(Named(window, active));
            window.FocusManager.GetFocusedElement().Should().BeSameAs(Named(window, active));
            VBDebugConsole.Emit(new Vb6Value(">done"));
        });
        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != ">move").Skip(1).TakeWhile(line => line != ">done").Where(line => line.StartsWith('>'))
            .Should().Equal(events.Split('|', StringSplitOptions.RemoveEmptyEntries));
    }

    [AvaloniaTheory]
    [InlineData("VB.TextBox", "Text", "\"changed\"", "Change")]
    [InlineData("VB.CommandButton", "Value", "True", "Click")]
    [InlineData("VB.CheckBox", "Value", "1", "Click")]
    [InlineData("VB.OptionButton", "Value", "True", "Click")]
    [InlineData("VB.HScrollBar", "Value", "32", "Change")]
    [InlineData("VB.ListBox", "ListIndex", "0", "Click")]
    [InlineData("VB.ComboBox", "ListIndex", "0", "Click")]
    [InlineData("VB.Label", "Caption", "\"changed\"", "Change")]
    [InlineData("VB.PictureBox", "Width", "1500", "Resize")]
    public void An_array_loads_in_its_templates_container_and_raises_its_forms_event(
        string type, string member, string value, string handler)
    {
        var setup = member == "ListIndex" ? "Arr(1).AddItem \"one\"\nArr(2).AddItem \"one\"" : "";
        var run = RunWithUserControl($"""
            Load Arr(1)
            Set Arr(0).Container = uc1
            Set Arr(1).Container = uc1
            Load Arr(2)
            Arr(1).Visible = True
            Arr(2).Visible = True
            Debug.Print ">" & Arr(2).Container.Name & "|" & Arr(2).Parent.Name & "|" & uc1.Held
            {setup}
            checking = True
            {(type == "VB.OptionButton" ? "Arr(1).Value = False\nArr(2).Value = False" : "")}
            Arr(1).{member} = {value}
            Arr(2).{member} = {value}
            checking = False
            Unload Arr(1)
            Debug.Print ">" & uc1.Held
            Set Arr(2).Container = P1
            Set Arr(2).Container = Me
            Debug.Print ">" & Arr(2).Container.Name & "|" & uc1.Held
            """, Boxes + "\n" + UserControlKeyTests.Block(type, "Arr", 0, extra: "Index = 0"), formDeclarations: "Private checking As Boolean", formCode: $"""
            Private Sub Arr_{handler}(Index As Integer)
                If checking And Index > 0 Then Debug.Print ">event" & Index
            End Sub
            """, controlCode: """
            Public Function Held() As Long
                Held = ContainedControls.Count
            End Function
            """);
        Check(run, ">uc1|Form1|3", ">event1", ">event2", ">2", ">Form1|1");
    }

    [AvaloniaFact]
    public void A_moved_option_button_joins_the_new_group()
    {
        const string options = """
            Begin VB.OptionButton Moving
               Left = 450
               Top = 600
               Height = 315
               Width = 1200
            End
            Begin VB.OptionButton LeftBehind
               Height = 315
               Width = 1200
            End
            Begin VB.Frame GroupBox
               Height = 1500
               Width = 2400
               Begin VB.OptionButton InGroup
                  Height = 315
                  Width = 1200
               End
            End
            """;
        Check(Run("""
            LeftBehind.Value = True
            InGroup.Value = True
            Set Moving.Container = GroupBox
            Moving.Value = True
            Debug.Print ">" & LeftBehind.Value & "|" & InGroup.Value & "|" & Moving.Value
            """, controls: options), ">True|False|True");
    }

    [AvaloniaTheory]
    [InlineData("Lb", "Left", 301)]
    [InlineData("Sh", "Left", 2200)]
    [InlineData("Ln", "X1", 100)]
    public void Windowless_controls_move_into_a_Frame_UserControl_and_SSTab(string name, string coordinate, int position)
    {
        Check(RunWithUserControl($"""
            Set {name}.Container = Fr
            Debug.Print ">" & {name}.Container.Name & "|" & {name}.{coordinate}
            Set {name}.Container = uc1
            Debug.Print ">" & {name}.Container.Name & "|" & {name}.{coordinate}
            Set {name}.Container = Tab1
            Debug.Print ">" & {name}.Container.Name & "|" & {name}.{coordinate}
            Set {name}.Container = Me
            Debug.Print ">" & {name}.Container.Name & "|" & {name}.{coordinate}
            """, Controls + "\n" + Boxes + "\n" + Tab), $">Fr|{position}", $">uc1|{position}", $">Tab1|{position}", $">Form1|{position}");
    }

    // VB6 wasn't asked about a StatusBar. HexIDE has moved one into a UserControl since #1631, and into nothing else.
    [AvaloniaFact]
    public void An_unaligned_StatusBar_moves_into_a_UserControl()
    {
        const string bar = """
            Begin MSComctlLib.StatusBar Status1
               Align = 0
               Height = 375
               Left = 300
               Top = 450
               Width = 1800
            End
            """;
        Check(RunWithUserControl("""
            Set Status1.Container = uc1
            Debug.Print ">" & Status1.Container.Name & "|" & Status1.Left & "|" & Status1.Top & "|" & Status1.Width & "|" & Status1.Align
            """, Controls + "\n" + Boxes + "\n" + bar), ">uc1|300|450|1800|0");
        RunWithUserControl("Set Status1.Container = Fr", Controls + "\n" + Boxes + "\n" + bar).Errors.Should().ContainSingle().Which.Message.Should().Contain("unaligned StatusBar");
    }

    private const string Tab = """
        Begin TabDlg.SSTab Tab1
           Width = 4800
           Height = 3200
           Tabs = 3
           Tab = 0
        End
        """;

    [AvaloniaTheory]
    [InlineData(false, 120)]
    [InlineData(true, -74880)]
    public void Leaving_an_SSTab_keeps_its_page_offset(bool hidden, int left) => Check(Run($"""
        Tab1.Tab = 1
        Tx.Left = 120
        Tx.Top = 480
        Set Tx.Container = Tab1
        {(hidden ? "Tab1.Tab = 0" : "")}
        Set Tx.Container = Me
        Debug.Print ">" & Tx.Container.Name & "|" & Tx.Left & "|" & Tx.Top & "|" & Tx.Visible
        """, controls: Controls + "\n" + Tab, show: true), $">Form1|{left}|480|True");

    [AvaloniaTheory]
    [InlineData("", "Cm", "", "601,707,903,377", "601,707,903,377")]
    [InlineData("ScaleMode = 3", "Cm", "", "40.06667,47.13334,60.2,25.13333", "601,707,903,377")]
    [InlineData("", "Lb", "", "301,457,911,307", "301,457,911,307")]
    [InlineData("", "Arr(1)", "Load Arr(1)", "120,480,900,315", "120,480,900,315")]
    public void A_Toolbar_is_a_container_in_twips(string settings, string name, string setup, string onForm, string inBar) => Check(Run($"""
        {setup}
        Dim barWidth As Single, barHeight As Single
        barWidth = Bar1.Width
        barHeight = Bar1.Height
        Debug.Print ">" & {name}.Left & "," & {name}.Top & "," & {name}.Width & "," & {name}.Height
        Set {name}.Container = Bar1
        Debug.Print ">" & {name}.Container.Name & "|" & {name}.Left & "," & {name}.Top & "," & {name}.Width & "," & {name}.Height
        Debug.Print ">" & (Bar1.Width = barWidth) & "|" & (Bar1.Height = barHeight)
        """, settings: settings, controls: Controls + "\n" + """
        Begin MSComctlLib.Toolbar Bar1
           Align = 0
           Height = 600
           Width = 2000
        End
        Begin VB.TextBox Arr
           Index = 0
           Left = 120
           Top = 480
           Height = 315
           Width = 900
        End
        """), $">{onForm}", $">Bar1|{inBar}", ">True|True");

    [AvaloniaFact]
    public void An_aligned_PictureBox_keeps_its_bounds_and_Align_without_a_Resize()
    {
        const string aligned = """
            Begin VB.PictureBox BottomBox
               Align = 2
               Left = 0
               Top = 3705
               Height = 300
               Width = 6000
            End
            """;
        var run = Run("""
            Debug.Print ">move"
            Set BottomBox.Container = P1
            Debug.Print ">" & BottomBox.Align & "|" & BottomBox.Left & "," & BottomBox.Top & "," & BottomBox.Width & "," & BottomBox.Height
            Set BottomBox.Container = Me
            Debug.Print ">" & BottomBox.Align & "|" & BottomBox.Left & "," & BottomBox.Top & "," & BottomBox.Width & "," & BottomBox.Height
            """, controls: Boxes + "\n" + aligned, formCode: """
            Private Sub P1_Resize()
                Debug.Print ">resize P1"
            End Sub
            Private Sub BottomBox_Resize()
                Debug.Print ">resize BottomBox"
            End Sub
            """, show: true);
        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != ">move").Where(line => line.StartsWith('>'))
            .Should().Equal(">move", ">2|0,3705,6000,300", ">2|0,3705,6000,300");
    }

    [AvaloniaTheory]
    [InlineData("MSComctlLib.StatusBar")]
    [InlineData("MSComctlLib.Toolbar")]
    public void An_aligned_bar_is_refused_before_it_moves(string kind)
    {
        var run = Run("Set Bar1.Container = P1", controls: Boxes + "\n" + $"""
            Begin {kind} Bar1
               Align = 2
               Height = 600
               Width = 6000
            End
            """);
        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Contain("aligned Toolbar or StatusBar");
    }

    [AvaloniaFact]
    public void A_move_on_an_MDI_child_is_refused_by_name()
    {
        var run = MDIChildRuntimeTests.Run("Load Form1\nSet Form1.Cm.Container = Form1.P1", Controls + "\n" + Boxes);
        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Contain("on an MDI form");
    }

    // callbyname.md, "A control array's element, moved."
    [AvaloniaTheory]
    [InlineData("Set Arr(1).Container = Fr", false)]
    [InlineData("Set Form1.Arr(1).Container = Form1.Fr", true)]
    [InlineData("CallByName Arr(1), \"Container\", VbSet, Fr", false)]
    [InlineData("CallByName Arr(1), \"Container\", VbSet, Fr", true)]
    public void A_loaded_element_moves_to_a_Frame_and_unloads(string statement, bool shown)
    {
        var run = Run($"""
            Dim oldCount As Long
            oldCount = Controls.Count
            Load Arr(1)
            Arr(1).Visible = {shown}
            {statement}
            Debug.Print ">" & Arr(1).Container.Name & "|" & Arr(1).Visible
            Unload Arr(1)
            Debug.Print ">" & (Controls.Count = oldCount) & "|" & Arr.UBound
            """, controls: Boxes + "\n" + UserControlKeyTests.Block("VB.CommandButton", "Arr", 7, extra: "Index = 0"),
            show: true, onOutput: (window, line) =>
            {
                if (line.StartsWith(">Fr|", StringComparison.Ordinal))
                {
                    var frame = (VBFrame)Named(window, "Fr");
                    frame.ChildHost!.Children.Should().ContainSingle()
                        .Which.Should().BeOfType<VBCommandButton>().Which.IsVisible.Should().Be(shown);
                }
            });
        Check(run, $">Fr|{shown}", ">True|0");
    }

    [AvaloniaFact]
    public void A_UserControl_without_ControlContainer_refuses_the_move() => Check(RunWithUserControl("""
        On Error Resume Next
        Set Cm.Container = uc1
        Debug.Print ">" & Err.Number & "|" & Cm.Container.Name & "|" & Cm.Left
        """, Controls, takesControls: false), ">425|Form1|601");

    [AvaloniaFact]
    public void Controls_Add_and_WithEvents_keep_the_forms_handlers_after_a_move()
    {
        var run = RunWithUserControl("""
            Set Tb = Controls.Add("VB.TextBox", "Tb1", uc1)
            Debug.Print ">" & Tb.Container.Name
            Tb.Text = "held"
            Set Tb.Container = P1
            Tb.Text = "box"
            Set Tb.Container = Me
            Tb.Text = "form"
            Set Btn = Controls.Add("VB.CommandButton", "Btn1")
            Btn.Value = True
            Set Btn.Container = uc1
            Btn.Value = True
            Set Btn.Container = P1
            Btn.Value = True
            Set Btn.Container = Me
            Btn.Value = True
            """, Boxes, formDeclarations: "Private WithEvents Tb As TextBox\nPrivate WithEvents Btn As CommandButton",
            formCode: """
            Private Sub Tb_Change()
                Debug.Print ">text " & Tb.Text
            End Sub
            Private Sub Btn_Click()
                Debug.Print ">click " & Btn.Container.Name
            End Sub
            """);
        Check(run, ">uc1", ">text held", ">text box", ">text form", ">click Form1", ">click uc1", ">click P1", ">click Form1");
    }

    [AvaloniaFact]
    public void Moving_an_array_element_into_a_UserControl_does_not_bind_to_its_namesake()
    {
        var run = RunWithUserControl("""
            Load Arr(1)
            Set Arr(0).Container = uc1
            Set Arr(1).Container = uc1
            Arr(0).Text = "form zero"
            Arr(1).Text = "form one"
            uc1.ChangeOwn
            """, UserControlKeyTests.Block("VB.TextBox", "Arr", 1, extra: "Index = 0"),
            formCode: """
            Private Sub Arr_Change(Index As Integer)
                Debug.Print ">" & Arr(Index).Text
            End Sub
            """, controlCode: """
            Public Sub ChangeOwn()
                Arr(0).Text = "own zero"
            End Sub
            Private Sub Arr_Change(Index As Integer)
                Debug.Print ">" & Arr(Index).Text
            End Sub
            """, inside: UserControlKeyTests.Block("VB.TextBox", "Arr", 1, extra: "Index = 0"));
        Check(run, ">form zero", ">form one", ">own zero");
    }

    [AvaloniaFact]
    public void A_UserControls_own_controls_can_move_into_its_holder_and_back_to_Me()
    {
        using var run = new UserControlKeyTests.Run("ControlContainer = -1", blocks: UserControlKeyTests.Block("P.Outer", "Outer1", 0),
            outerSettings: UserControlKeyTests.Block("P.Dial", "Inner1", 1, UserControlKeyTests.Block("VB.TextBox", "Ti", 2))
                + UserControlKeyTests.Block("VB.TextBox", "Ts", 0), outerCode: """
            Public Sub Probe()
                Debug.Print Ts.Container Is Me
                Set Ts.Container = Inner1
                Debug.Print Ts.Container Is Inner1
                Ts.Text = "moved in"
                Set Ti.Container = Me
                Debug.Print Ti.Container Is Me
                Ti.Text = "moved out"
            End Sub
            Private Sub Ts_Change()
                Debug.Print Ts.Text
            End Sub
            Private Sub Ti_Change()
                Debug.Print Ti.Text
            End Sub
            """, formCode: "Public Sub Probe()\nOuter1.Probe\nEnd Sub");
        run.Context.ExecuteSub("Probe");
        Dispatcher.UIThread.RunJobs();
        run.CompileErrors.Should().BeEmpty();
        run.RunTimeErrors.Should().BeEmpty();
        run.Faults.Should().BeEmpty();
        run.Lib.Printed.Select(value => value.Value).Should().Equal(true, true, "moved in", true, "moved out");
    }

    [AvaloniaFact]
    public void Moving_a_UserControl_into_another_refuses_by_name()
    {
        var run = RunWithUserControl("Set uc2.Container = uc1", UserControlKeyTests.Block("P.Holder", "uc2", 2));
        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Contain("of a UserControl into another UserControl");
    }

    [AvaloniaTheory]
    [InlineData(false, false, false, ">bx down 75|>bx press 107|>bx up 75")]
    [InlineData(false, true, false, ">bx down 75|>bx press 107|>bx up 75")]
    [InlineData(true, false, false, ">form down 75|>bx down 75|>form press 107|>bx press 107|>form up 75|>bx up 75")]
    [InlineData(true, true, false, ">form down 75|>bx down 75|>form press 107|>bx press 107|>form up 75|>bx up 75")]
    [InlineData(false, true, true, ">uc down 75|>uc press 107|>uc up 75")]
    public void KeyPreview_follows_the_text_boxs_declaring_module(bool formPreview, bool ucPreview, bool inside, string expected)
    {
        static string Keys(string owner, string label, bool array = false) => $"""
            Private Sub {owner}_KeyDown({(array ? "Index As Integer, " : "")}KeyCode As Integer, Shift As Integer)
                Debug.Print ">{label} down " & KeyCode
            End Sub
            Private Sub {owner}_KeyPress({(array ? "Index As Integer, " : "")}KeyAscii As Integer)
                Debug.Print ">{label} press " & KeyAscii
            End Sub
            Private Sub {owner}_KeyUp({(array ? "Index As Integer, " : "")}KeyCode As Integer, Shift As Integer)
                Debug.Print ">{label} up " & KeyCode
            End Sub
            """;
        var run = RunWithUserControl($"""
            Me.KeyPreview = {formPreview}
            Set Bx(0).Container = uc1
            uc1.Preview {ucPreview}
            {(inside ? "uc1.FocusOwn" : "Bx(0).SetFocus")}
            """, UserControlKeyTests.Block("VB.TextBox", "Bx", 2, extra: "Index = 0"),
            formCode: Keys("Form", "form") + "\n" + Keys("Bx", "bx", array: true), controlCode: Keys("UserControl", "uc") + "\n" + """
            Public Sub Preview(ByVal setting As Boolean)
                KeyPreview = setting
                Debug.Print ">preview " & UserControl.KeyPreview
            End Sub
            Public Sub FocusOwn()
                OwnBox.SetFocus
            End Sub
            """, inside: UserControlKeyTests.Block("VB.TextBox", "OwnBox", 0), input: TypeK);
        Check(run, [$">preview {ucPreview}", .. expected.Split('|')]);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_focused_control_keeps_focus_entering_a_UserControl_and_gives_it_up_when_leaving(bool leaving)
    {
        var run = RunWithUserControl(leaving ? "Set Tx.Container = uc1" : "", Controls, formCode: $"""
            Public Sub MoveIt()
                Set Tx.Container = {(leaving ? "Me" : "uc1")}
            End Sub
            Private Sub Tx_GotFocus()
                Debug.Print ">got"
            End Sub
            Private Sub Tx_LostFocus()
                Debug.Print ">lost"
            End Sub
            """, controlCode: """
            Private Sub UserControl_EnterFocus()
                Debug.Print ">enter"
            End Sub
            """, inside: UserControlKeyTests.Block("VB.TextBox", "OwnBox", 0), input: window =>
        {
            var text = (VBTextBox)Named(window, "Tx");
            var point = text.TranslatePoint(new Point(20, 10), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            window.FocusManager!.GetFocusedElement().Should().BeSameAs(text);
            VBDebugConsole.Emit(new Vb6Value(">move"));
            window.Context.ExecuteSub("MoveIt");
            Dispatcher.UIThread.RunJobs();
            window.ActiveControl.Should().BeSameAs(Named(window, leaving ? "uc1" : "Tx"));
            TypeK(window);
            text.Text.Should().Be(leaving ? "" : "k");
            VBDebugConsole.Emit(new Vb6Value(">done"));
        });
        run.Errors.Should().BeEmpty();
        run.Log.SkipWhile(line => line != ">move").Skip(1).TakeWhile(line => line != ">done")
            .Where(line => line.StartsWith('>')).Should().Equal(leaving ? [">enter", ">lost"] : []);
    }

    [AvaloniaFact]
    public void An_Image_with_windowless_peers_has_no_measured_stacking_rule()
    {
        var run = Run("Set Im.Container = P1", controls: FormControls + "\n" + Boxes);
        run.Errors.Should().ContainSingle().Which.Should().BeOfType<NotImplementedException>()
            .Which.Message.Should().Contain("with unmeasured windowless stacking");
    }

    private static void TypeK(VBFormRuntime window)
    {
        window.KeyPress(Key.K, RawInputModifiers.None, PhysicalKey.K, "k");
        window.KeyTextInput("k");
        window.KeyRelease(Key.K, RawInputModifiers.None, PhysicalKey.K, "k");
        Dispatcher.UIThread.RunJobs();
    }

    private static MDIChildRuntimeTests.Result RunWithUserControl(string code, string controls, string formCode = "",
        string controlCode = "", bool takesControls = true, string inside = "", string formDeclarations = "",
        Action<VBFormRuntime>? input = null) =>
        MDIChildRuntimeTests.Run("Form1.Show\nForm1.Probe", controls + "\n" + """
            Begin P.Holder uc1
               Left = 3100
               Top = 120
               Width = 2850
               Height = 2400
               TabIndex = 8
            End
            """, ordinaryForm: true, clientWidth: 6000, clientHeight: 4005, userControlName: "Holder", userControlSource: $"""
            VERSION 5.00
            Begin VB.UserControl Holder
               ClientWidth = 3000
               ClientHeight = 2400
               ControlContainer = {(takesControls ? -1 : 0)}
            {inside}
            End
            Attribute VB_Name = "Holder"
            {controlCode}
            """, form1Events: $"Public Sub Probe()\n{code}\nEnd Sub\n{formCode}", form1Declarations: formDeclarations, input: input);

    private static Control Named(VBFormRuntime window, string name) =>
        window.Context.FormInstance!.Controls!.All.Single(control => VBProps.GetName(control) == name);

    private static IEnumerable<string?> InFront(VBFormRuntime window, bool windowless = false) =>
        ((VBPictureBox)Named(window, "P1")).ChildHost!.Children
        .Where(control => ControlStacking.IsWindowless(control) == windowless)
        .OrderByDescending(control => control.ZIndex).Select(VBProps.GetName);

    private static MDIChildRuntimeTests.Result Run(string code, string? controls = null, string settings = "", string other = "",
        string formCode = "", Action<VBFormRuntime, string>? onOutput = null, Action<VBFormRuntime>? input = null, bool show = false) =>
        MDIChildRuntimeTests.Run($"{(show ? "Form1.Show" : "Load Form1")}\nForm1.Probe", settings + "\n" + (controls ?? Controls + "\n" + Boxes),
            ordinaryForm: true, clientWidth: 6000, clientHeight: 4005, form1Events: $"Public Sub Probe()\n{code}\nEnd Sub\n{formCode}",
            form2Blocks: other, input: input, onOutput: onOutput);

    private static void Check(MDIChildRuntimeTests.Result run, params string[] expected)
    {
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should().Equal(expected);
    }
}
