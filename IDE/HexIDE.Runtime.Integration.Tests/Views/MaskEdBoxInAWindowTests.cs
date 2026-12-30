using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>What a MaskEdBox leaves to the window it's in (#9058).</summary>
public class MaskEdBoxInAWindowTests
{
    private static OptionTabStopTests.Run Start() => OptionTabStopTests.Start("""
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight = 3000
           ClientWidth = 6000
           Begin MSMask.MaskEdBox M
              Height = 600
              Left = 120
              TabIndex = 0
              Top = 120
              Width = 2000
           End
           Begin VB.TextBox Text1
              Height = 315
              Left = 3000
              TabIndex = 1
              Top = 120
              Width = 2000
           End
        End
        Attribute VB_Name = "Form1"
        Private Sub Form_Load()
        Me.Show
        M.SetFocus
        End Sub
        Private Sub M_GotFocus()
        Debug.Print "M.Got"
        End Sub
        Private Sub M_LostFocus()
        Debug.Print "M.Lost"
        End Sub
        Private Sub Text1_GotFocus()
        Debug.Print "Text1.Got"
        End Sub
        Public Sub Fin()
        Debug.Print ActiveControl.Name
        End Sub
        """);

    // Windows sends the letter behind its KeyDown, and Avalonia drops the letter of a KeyDown that was handled. Nothing could be typed into it.
    [AvaloniaTheory]
    [InlineData(Key.D1, false)]
    [InlineData(Key.X, false)]
    [InlineData(Key.Back, true)]
    public void It_handles_no_key_that_brings_a_letter(Key key, bool handled)
    {
        using var run = Start();
        var box = run.Window.GetVisualDescendants().OfType<VBMaskEdBox>().Single();
        var pressed = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = box };

        box.RaiseEvent(pressed);

        pressed.Handled.Should().Be(handled);
        run.Errors.Should().BeEmpty();
    }

    [AvaloniaFact]
    public void Tab_goes_on_from_it_with_its_focus_events()
    {
        using var run = Start();

        run.Window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Printed.Should().Equal("M.Got", "M.Lost", "Text1.Got", "Text1");
    }

    // As in a TextBox: the letter goes into the box that heard its KeyDown. In VB6 it raises KeyPress and Change there too, but is lost (measured, #9058).
    [AvaloniaFact]
    public void A_letter_whose_KeyDown_gives_the_focus_away_goes_into_it()
    {
        using var run = OptionTabStopTests.Start("""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 6000
               Begin MSMask.MaskEdBox M
                  Height = 600
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 2000
               End
               Begin VB.TextBox Text1
                  Height = 315
                  Left = 3000
                  TabIndex = 1
                  Top = 120
                  Width = 2000
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub M_KeyDown(KeyCode As Integer, Shift As Integer)
            Text1.SetFocus
            End Sub
            Public Sub Fin()
            Debug.Print ActiveControl.Name & " [" & M.Text & "] [" & Text1.Text & "]"
            End Sub
            """);
        var box = run.Window.GetVisualDescendants().OfType<VBMaskEdBox>().Single();
        box.Focus();
        OptionTabStopTests.Pump();

        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.D1, Source = box });
        var at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
        at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = "1", Source = at });
        OptionTabStopTests.Pump();
        run.Call("Fin");

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("Text1 [1] []");
    }
}
