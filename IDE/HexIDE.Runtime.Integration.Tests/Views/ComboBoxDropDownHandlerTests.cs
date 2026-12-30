using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>What DropDown's handler may do to its own ComboBox while the list opens. Closing the list from inside the notification that it opens never came to an end.</summary>
public class ComboBoxDropDownHandlerTests
{
    private static List<string> Did(string style, string body, string open, bool sliced, string keyDown = "")
    {
        var form = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight    =   3600
               ClientWidth     =   6000
               Begin VB.ComboBox K
                  Left            =   120
                  Style           =   {style}
                  TabIndex        =   0
                  Top             =   120
                  Width           =   2000
               End
               Begin VB.TextBox Other
                  Height          =   300
                  Left            =   4400
                  TabIndex        =   1
                  Top             =   120
                  Width           =   900
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub Form_Load()
               K.AddItem "aaaa": K.AddItem "bbbb": K.ListIndex = 0
            End Sub
            Private Sub K_KeyDown(KeyCode As Integer, Shift As Integer)
               {keyDown}
            End Sub
            Private Sub K_DropDown()
               Debug.Print "DropDown " & K.ListCount
               {body}
               Debug.Print "through " & K.ListCount & K.Visible & K.Enabled
            End Sub
            """;
        return ComboBoxSelectionTests.Run(form, (window, printed) =>
        {
            void Settle() { for (var i = 0; i < 40; i++) Dispatcher.UIThread.RunJobs(); }
            var combo = window.GetVisualDescendants().OfType<VBComboBox>().Single();
            window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Settle();
            combo.Focus();
            Settle();
            if (open == "key")
            {
                window.KeyPress(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
                if (window.IsVisible)
                    window.KeyRelease(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
            }
            else
            {
                var at = combo.TranslatePoint(new Point(combo.Bounds.Width - 8, combo.Bounds.Height / 2), window)!.Value;
                window.MouseDown(at, MouseButton.Left);
                window.MouseUp(at, MouseButton.Left);
            }
            Settle();
            window.Context.Events.IsIdle.Should().BeTrue();
            printed.Add(combo.IsDropDownOpen ? "open" : "closed");
        }, sliced);
    }

    [AvaloniaTheory]
    [InlineData("0", "key", false)]
    [InlineData("0", "key", true)]
    [InlineData("0", "mouse", false)]
    [InlineData("0", "mouse", true)]
    [InlineData("2", "key", false)]
    [InlineData("2", "key", true)]
    [InlineData("2", "mouse", false)]
    [InlineData("2", "mouse", true)]
    public void DropDown_may_do_anything_to_its_own_box(string style, string open, bool sliced)
    {
        // VB6 SP6, native and p-code, 2026-12-28, with the focus in the box: it stays open after these.
        Did(style, "", open, sliced).Should().Equal("DropDown 2", "through 2TrueTrue", "open");
        Did(style, "K.Clear: K.AddItem \"x\"", open, sliced).Should().Equal("DropDown 2", "through 1TrueTrue", "open");
        Did(style, "K.RemoveItem 0", open, sliced).Should().Equal("DropDown 2", "through 1TrueTrue", "open");
        // And closes after these.
        Did(style, "K.Enabled = False", open, sliced).Should().Equal("DropDown 2", "through 2TrueFalse", "closed");
        Did(style, "K.Visible = False", open, sliced).Should().Equal("DropDown 2", "through 2FalseTrue", "closed");
        Did(style, "Other.SetFocus", open, sliced).Should().Equal("DropDown 2", "through 2TrueTrue", "closed");
    }

    // KeyDown comes first, and F4 then finds a box that's disabled or that nobody can see. On purpose: VB6 raises DropDown all the same.
    [AvaloniaTheory]
    [InlineData("K.Enabled = False", false)]
    [InlineData("K.Enabled = False", true)]
    [InlineData("K.Visible = False", false)]
    [InlineData("K.Visible = False", true)]
    [InlineData("Me.Hide", false)]
    [InlineData("Me.Hide", true)]
    [InlineData("Unload Me", false)]
    [InlineData("Unload Me", true)]
    public void F4_opens_no_list_of_a_box_that_KeyDown_has_hidden(string keyDown, bool sliced)
    {
        foreach (var style in new[] { "0", "2" })
            Did(style, "", "key", sliced, keyDown)[^1].Should().Be("closed");
    }
}
