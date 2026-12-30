using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>GotFocus and LostFocus of the control libraries' controls (#8035): VB6 SP6, native code and p-code alike, real mouse and keys.</summary>
public class FocusOfLibraryControlsTests
{
    private const string Header = """
        VERSION 5.00
        Object = "{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0"; "MSCOMCTL.OCX"
        Object = "{5E9E78A0-531B-11CF-91F6-C2863C385E30}#1.0#0"; "MSFLXGRD.OCX"
        Object = "{3B7C8863-D78F-101B-B9B5-04021C009402}#1.2#0"; "RICHTX32.OCX"
        """;

    // The control stands between two TextBoxes in the tab order.
    private static OptionTabStopTests.Run Start(string type, string name, string properties, string code)
    {
        var run = OptionTabStopTests.Start($$"""
            {{Header}}
            Begin VB.Form Form1
               ClientHeight = 6000
               ClientWidth = 6000
               Begin VB.TextBox Text1
                  Height = 420
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 1200
               End
               Begin {{type}} {{name}}
                  Height = 1800
                  Left = 120
                  TabIndex = 1
                  Top = 720
                  Width = 3000
            {{properties}}
               End
               Begin VB.TextBox Text2
                  Height = 420
                  Left = 1440
                  TabIndex = 2
                  Top = 120
                  Width = 1200
               End
            End
            Attribute VB_Name = "Form1"
            {{code}}
            """);
        run.Window.UpdateLayout();
        OptionTabStopTests.Pump();
        run.Printed.Clear();
        return run;
    }

    private const string TextEvents = """
        Private Sub Text1_Validate(Cancel As Boolean)
            Debug.Print "Text1 Validate"
        End Sub
        Private Sub Text1_LostFocus()
            Debug.Print "Text1 LostFocus"
        End Sub
        Private Sub Text2_GotFocus()
            Debug.Print "Text2 GotFocus"
        End Sub
        Private Sub Text2_MouseDown(Button As Integer, Shift As Integer, X As Single, Y As Single)
            Debug.Print "Text2 MouseDown"
        End Sub
        Private Sub X1_Validate(Cancel As Boolean)
            Debug.Print "X1 Validate"
        End Sub
        Private Sub X1_GotFocus()
            Debug.Print "X1 GotFocus"
        End Sub
        Private Sub X1_LostFocus()
            Debug.Print "X1 LostFocus"
        End Sub
        """;

    private const string MouseEvents = """
        Private Sub X1_MouseDown(Button As Integer, Shift As Integer, x As Single, y As Single)
            Debug.Print "X1 MouseDown"
        End Sub
        Private Sub X1_MouseUp(Button As Integer, Shift As Integer, x As Single, y As Single)
            Debug.Print "X1 MouseUp"
        End Sub
        Private Sub X1_Click()
            Debug.Print "X1 Click"
        End Sub
        """;

    [AvaloniaTheory]
    [InlineData("MSComctlLib.ListView")]
    [InlineData("MSComctlLib.Slider")]
    [InlineData("MSFlexGridLib.MSFlexGrid")]
    [InlineData("RichTextLib.RichTextBox")]
    [InlineData("MSComctlLib.TreeView")]
    [InlineData("MSComCtl2.DTPicker")]
    public void The_Tab_key_comes_in_and_goes_out(string type)
    {
        using var run = Start(type, "X1", "", TextEvents);
        Tab(run).Should().Equal("Text1 Validate", "Text1 LostFocus", "X1 GotFocus");
        // In a RichTextBox the key is a tab in the text.
        if (type != "RichTextLib.RichTextBox")
            Tab(run).Should().Equal("X1 Validate", "X1 LostFocus", "Text2 GotFocus");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_click_on_a_ListView()
    {
        using var run = Start("MSComctlLib.ListView", "X1", "      View = 3", TextEvents + "\n" + MouseEvents + "\n" + """
            Private Sub X1_ItemClick(ByVal Item As MSComctlLib.ListItem)
                Debug.Print "X1 ItemClick"
            End Sub
            Private Sub Form_Load()
                X1.ColumnHeaders.Add , , "Name", 2000
                X1.ListItems.Add , , "One"
                X1.ListItems.Add , , "Two"
            End Sub
            """);
        Press(run, "X1", 20, 45).Should().Equal("Text1 Validate", "X1 MouseDown", "X1 ItemClick", "Text1 LostFocus", "X1 GotFocus", "X1 MouseUp", "X1 Click");
        Press(run, "Text2", 8, 8).Should().Equal("X1 Validate", "Text2 MouseDown", "X1 LostFocus", "Text2 GotFocus");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_click_on_a_Slider()
    {
        using var run = Start("MSComctlLib.Slider", "X1", "", TextEvents + "\n" + MouseEvents + "\n" + """
            Private Sub X1_Scroll()
                Debug.Print "X1 Scroll"
            End Sub
            Private Sub X1_Change()
                Debug.Print "X1 Change"
            End Sub
            """);
        // #9302, section 6: press in the channel to test the focus order when the Slider pages.
        var slider = run.Window.GetVisualDescendants().OfType<VBSlider>().Single();
        Press(run, "X1", 120, (int)(slider.Bounds.Height / 2)).Should().Equal("Text1 Validate", "X1 MouseDown", "X1 Scroll", "Text1 LostFocus", "X1 GotFocus", "X1 MouseUp", "X1 Click", "X1 Change");
        Press(run, "Text2", 8, 8).Should().Equal("X1 Validate", "Text2 MouseDown", "X1 LostFocus", "Text2 GotFocus");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_click_on_a_grids_cell()
    {
        using var run = Start("MSFlexGridLib.MSFlexGrid", "X1", "      Rows = 5\n      Cols = 4", TextEvents + "\n" + MouseEvents + "\n" + """
            Private Sub X1_LeaveCell()
                Debug.Print "X1 LeaveCell"
            End Sub
            Private Sub X1_EnterCell()
                Debug.Print "X1 EnterCell"
            End Sub
            Private Sub X1_RowColChange()
                Debug.Print "X1 RowColChange"
            End Sub
            Private Sub X1_SelChange()
                Debug.Print "X1 SelChange"
            End Sub
            """);
        Press(run, "X1", 150, 40).Should().Equal("Text1 Validate", "X1 LeaveCell", "X1 EnterCell", "X1 RowColChange", "X1 MouseDown",
            "Text1 LostFocus", "X1 GotFocus", "X1 SelChange", "X1 MouseUp", "X1 Click");
        Press(run, "Text2", 8, 8).Should().Equal("X1 Validate", "Text2 MouseDown", "X1 LostFocus", "Text2 GotFocus");
        run.Errors.Should().BeEmpty();
    }

    // The box a label is edited in is a part of the list.
    [AvaloniaTheory]
    [InlineData(PhysicalKey.Enter, "X1 AfterLabelEdit new")]
    [InlineData(PhysicalKey.Escape, null)]
    public void Editing_a_label_moves_no_focus(PhysicalKey key, string? raised)
    {
        using var run = Start("MSComctlLib.ListView", "X1", "      View = 3", TextEvents + "\n" + """
            Private Sub X1_BeforeLabelEdit(Cancel As Integer)
                Debug.Print "X1 BeforeLabelEdit"
            End Sub
            Private Sub X1_AfterLabelEdit(Cancel As Integer, NewString As String)
                Debug.Print "X1 AfterLabelEdit " & NewString
            End Sub
            Private Sub Form_Load()
                X1.ColumnHeaders.Add , , "Name", 2000
                X1.ListItems.Add , , "One"
            End Sub
            Public Sub Edit()
                X1.StartLabelEdit
            End Sub
            """);
        Tab(run);
        run.Printed.Clear();
        run.Call("Edit");
        run.Window.KeyTextInput("new");
        OptionTabStopTests.Pump();
        run.Window.KeyPressQwerty(key, RawInputModifiers.None);
        OptionTabStopTests.Pump();
        run.Printed.Should().Equal(raised is null ? ["X1 BeforeLabelEdit"] : ["X1 BeforeLabelEdit", raised]);
        Tab(run).Should().Equal("X1 Validate", "X1 LostFocus", "Text2 GotFocus");
        run.Errors.Should().BeEmpty();
    }

    // The usual way to edit a grid, which has no editing of its own.
    [AvaloniaFact]
    public void The_text_typed_over_a_cell_is_put_into_the_grid()
    {
        using var run = Start("MSFlexGridLib.MSFlexGrid", "Grid1", "      Rows = 3\n      Cols = 3", """
            Private Sub Form_Load()
                Grid1.Row = 1: Grid1.Col = 1: Grid1.Text = "old"
                Text1.Text = "new"
            End Sub
            Private Sub Text1_KeyPress(KeyAscii As Integer)
                If KeyAscii = 13 Then KeyAscii = 0: Grid1.SetFocus
            End Sub
            Private Sub Grid1_GotFocus()
                If Text1.Visible Then Grid1.Text = Text1.Text: Text1.Visible = False
            End Sub
            Public Sub State()
                Debug.Print Grid1.Text & " " & Text1.Visible
            End Sub
            """);
        run.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        OptionTabStopTests.Pump();
        run.Call("State");
        run.Printed.Should().Equal("new False");
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void A_RichTextBoxs_text_is_kept_as_it_is_left()
    {
        using var run = Start("RichTextLib.RichTextBox", "Rich1", "", """
            Private kept As String
            Private Sub Form_Load()
                Rich1.Text = "old"
            End Sub
            Private Sub Rich1_GotFocus()
                Rich1.SelStart = 0: Rich1.SelLength = Len(Rich1.Text)
            End Sub
            Private Sub Rich1_LostFocus()
                kept = Rich1.Text
            End Sub
            Public Sub State()
                Debug.Print Rich1.Text & "|" & kept
            End Sub
            """);
        Tab(run);
        run.Window.KeyTextInput("new");
        OptionTabStopTests.Pump();
        Press(run, "Text2", 8, 8);
        run.Call("State");
        run.Printed.Should().Equal("new|new");
        run.Errors.Should().BeEmpty();
    }

    private static List<string> Tab(OptionTabStopTests.Run run)
    {
        run.Printed.Clear();
        run.Window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
        OptionTabStopTests.Pump();
        return [.. run.Printed];
    }

    private static List<string> Press(OptionTabStopTests.Run run, string name, int x, int y)
    {
        run.Printed.Clear();
        var window = run.Window;
        var control = window.GetVisualDescendants().OfType<Control>().First(c => VBProps.GetName(c) == name);
        var point = control.TranslatePoint(new Point(x, y), window)!.Value;
        window.MouseMove(new Point(1, 1));
        window.MouseDown(point, MouseButton.Left);
        OptionTabStopTests.Pump();
        window.MouseUp(point, MouseButton.Left);
        OptionTabStopTests.Pump();
        return [.. run.Printed];
    }
}
