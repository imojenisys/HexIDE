using Avalonia.Headless.XUnit;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// The Click that an option button raises behind its GotFocus, where the program chooses another one or clears it meanwhile (#9213). Each row is a program run
/// on VB6 SP6 on 2026-12-29, and what it wrote. The two with Me.Show in Form_Load are in <see cref="FirstFocusTests"/>.
/// </summary>
public class OptionClickAfterFocusTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientHeight    =   3000
           ClientWidth     =   4500
           Begin VB.CommandButton Command1
              Height          =   375
              Left            =   120
              TabIndex        =   0
              Top             =   120
              Width           =   1215
           End
           Begin VB.OptionButton K1
              Height          =   375
              Left            =   120
              TabIndex        =   1
              Top             =   600
              Width           =   1215
           End
           Begin VB.OptionButton K2
              Height          =   375
              Left            =   120
              TabIndex        =   2
              Top             =   1080
              Width           =   1215
           End
           Begin VB.OptionButton K3
              Height          =   375
              Left            =   120
              TabIndex        =   3
              Top             =   1560
              Width           =   1215
           End
        End
        Attribute VB_Name = "Form1"
        Private Sub Command1_Click()
        CLICK
        End Sub
        Private Sub K1_Click(): Debug.Print "K1.Click": End Sub
        Private Sub K2_Click(): Debug.Print "K2.Click": End Sub
        Private Sub K3_Click(): Debug.Print "K3.Click": End Sub
        Private Sub K1_GotFocus(): Debug.Print "K1.GotFocus": End Sub
        Private Sub K2_GotFocus(): Debug.Print "K2.GotFocus": End Sub
        Private Sub K3_GotFocus(): Debug.Print "K3.GotFocus": End Sub
        Private Sub K1_LostFocus(): Debug.Print "K1.LostFocus": End Sub

        """;

    [AvaloniaTheory]
    [InlineData("K1.SetFocus", "K1.GotFocus K1.Click")]
    [InlineData("K1.SetFocus: K2.Value = True", "K2.Click K1.GotFocus")]
    [InlineData("K1.SetFocus: K1.Value = False", "K1.GotFocus")]
    [InlineData("K1.SetFocus: K2.SetFocus", "K1.GotFocus K1.LostFocus K2.GotFocus K2.Click")]
    [InlineData("K2.Value = True: K3.SetFocus", "K2.Click K3.GotFocus K3.Click")]
    public void In_a_buttons_Click(string code, string expected)
    {
        using var run = OptionTabStopTests.Start(Form.Replace("CLICK", code));
        run.Call("Command1_Click");
        run.Errors.Should().BeEmpty();
        string.Join(' ', run.Printed).Should().Be(expected);
    }
}
