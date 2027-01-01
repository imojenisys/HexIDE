#if DEBUG
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A key whose letter goes to the control that heard it is held until the letter comes or the key is released. Where the program ends before either, as with End in KeyDown, it must not
/// take the next program's first letter (#9370).
/// </summary>
public class LetterAfterAnotherProgramTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3000
           ClientWidth = 6000
           Begin VB.TextBox Text1
              Height = 300
              Width = 1500
              TabIndex = 0
           End
           Begin RichTextLib.RichTextBox Rich1
              Height = 600
              Top = 900
              Width = 1500
              TabIndex = 2
           End
           Begin MSComctlLib.ListView List1
              Height = 600
              Left = 2000
              Top = 900
              Width = 1500
              TabIndex = 3
           End
           Begin VB.TextBox Text2
              Height = 300
              Left = 2000
              Width = 1500
              TabIndex = 1
           End
        End
        Attribute VB_Name = "Form1"
        Private Sub Text1_KeyDown(KeyCode As Integer, Shift As Integer)
        'body
        End Sub
        Private Sub Rich1_KeyDown(KeyCode As Integer, Shift As Integer)
        'body
        End Sub
        Private Sub List1_KeyDown(KeyCode As Integer, Shift As Integer)
        'body
        End Sub
        Public Sub Focus_Text1()
        Text1.SetFocus
        End Sub
        Public Sub Focus_Rich1()
        Rich1.SetFocus
        End Sub
        Public Sub Focus_List1()
        List1.SetFocus
        End Sub

        """;

    [AvaloniaTheory]
    [InlineData("Text1", "KeyCode = 0")]
    [InlineData("Text1", "Text2.SetFocus")]
    [InlineData("Text1", "KeyCode = 0: End")]
    [InlineData("Rich1", "KeyCode = 0")]
    [InlineData("Rich1", "Text2.SetFocus")]
    [InlineData("Rich1", "KeyCode = 0: End")]
    [InlineData("List1", "KeyCode = 0")]
    [InlineData("List1", "Text2.SetFocus")]
    [InlineData("List1", "KeyCode = 0: End")]
    public void The_next_programs_first_letter_arrives(string control, string body)
    {
        using (var first = OptionTabStopTests.Start(Form.Replace("'body", body)))
        {
            first.SetFocus(control);
            first.Window.KeyPress(Key.A, RawInputModifiers.None, PhysicalKey.A, "a");
            OptionTabStopTests.Pump();
        }

        using var second = OptionTabStopTests.Start(Form.Replace("'body", ""));
        second.SetFocus("Text1");
        second.Window.KeyTextInput("x");
        OptionTabStopTests.Pump();

        second.Window.GetVisualDescendants().OfType<VBTextBox>().Select(box => box.Text ?? "").Should().Equal("x", "");
    }
}
#endif
