using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Integration.Tests.Views;

namespace HexIDE.Runtime.Integration.Tests.Debugging;

/// <summary>
/// A handler that the user sets off has the thread for its first 15 ms, however long the program did nothing before (#9108). Its first statement gave way, and
/// the control that had raised KeyDown or MouseDown did the key's or the click's work before the handler had looked at it.
/// </summary>
public class HandlerTimeTests
{
    // The time is longer here than in a run, so that a busy machine doesn't use it up.
    private const int Slice = 400;

    private static string Form(string ocx, string type, string props, string load, string handler, string state) => $"""
        VERSION 5.00
        {ocx}
        Begin VB.Form Form1
           ClientHeight = 3000
           ClientWidth = 4500
           Begin {type} K
              Height = 1200
              Left = 120
              TabIndex = 0
              Top = 120
              Width = 4000
              {props}
           End
        End
        Attribute VB_Name = "Form1"
        Private Sub Form_Load()
        {load}
        End Sub
        Private Function State() As String
           State = {state}
        End Function
        Private Sub Say()
           Debug.Print "now " & State()
        End Sub
        Private Sub K_{handler}
           Debug.Print "handler " & State()
        End Sub
        """;

    // Handlers out of the queue follow each other without the dispatcher, and Break has to get in between them. Each gives up by itself, so that a fault is a
    // failed test and not a hung run.
    [AvaloniaTheory]
    [InlineData("the focus goes to and fro")]
    [InlineData("many wait")]
    public void Break_gets_into_a_row_of_short_handlers(string row)
    {
        const string code = """
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 4500
               Begin VB.TextBox Text1
                  Height = 300
                  TabIndex = 0
                  Width = 900
               End
               Begin VB.TextBox Text2
                  Height = 300
                  TabIndex = 1
                  Top = 400
                  Width = 900
               End
            End
            Attribute VB_Name = "Form1"
            Dim Going As Boolean, n As Long, t As Single
            Private Sub Start()
               Going = True
               t = Timer + 10
               Text2.SetFocus
            End Sub
            Private Sub Text1_GotFocus()
               n = n + 1
               If Going And Timer < t Then Text2.SetFocus
            End Sub
            Private Sub Text2_GotFocus()
               n = n + 1
               If Going And Timer < t Then Text1.SetFocus
            End Sub
            Private Sub Tick()
               Dim i As Long
               For i = 1 To 20
                  n = n + 1
               Next
               If n = 160000 Then Debug.Print "all"
            End Sub
            """;
        var asked = 0;
        var debug = new DebugController();
        using var run = OptionTabStopTests.Start(code, debug);
        run.Printed.Clear();
        // Long enough that no handler lasts as long by itself, and more than once in case one does on a busy machine.
        debug.TimeSliceMs = 200;
        debug.BreakKeyDown = () => ++asked >= 4;

        var form = (VBFormRuntime)run.Window;
        if (row == "many wait")
            using (form.Events.Together())
                for (var i = 0; i < 8000; i++) form.ExecuteSub("Tick");
        else
            form.ExecuteSub("Start");
        for (var i = 0; i < 200 && debug.State != DebugState.Paused; i++) OptionTabStopTests.Pump();

        debug.State.Should().Be(DebugState.Paused, $"it was asked for {asked} times");
        run.Printed.Should().BeEmpty();
        debug.Stop();
    }

    private const string Keys = "KeyDown(KeyCode As Integer, Shift As Integer)", Mouse = "MouseDown(Button As Integer, Shift As Integer, x As Single, y As Single)";
    private const string Common = "Object = \"{831FDD16-0C5C-11D2-A9FC-0000F8754DA1}#2.0#0\"; \"MSCOMCTL.OCX\"";
    private const string Common2 = "Object = \"{86CF1D34-0C5F-11D2-A9FC-0000F8754DA1}#2.0#0\"; \"MSCOMCT2.OCX\"";

    [AvaloniaTheory]
    [InlineData("", "VB.ListBox", "", "K.AddItem 1\nK.AddItem 2\nK.ListIndex = 0", Keys, "K.ListIndex", Key.Down, 0, 0, "0", "1")]
    [InlineData("", "VB.TextBox", "Text = \"abc\"", "", Keys, "K.Text", Key.Delete, 0, 0, "abc", "bc")]
    [InlineData(Common, "MSComctlLib.TreeView", "", "K.Nodes.Add , , \"a\", \"aaaa\"\nK.Nodes.Add , , \"b\", \"bbbb\"\nSet K.SelectedItem = K.Nodes(1)", Mouse, "K.SelectedItem.Key", Key.None, 12, 28, "a", "b")]
    [InlineData(Common, "MSComctlLib.Slider", "", "K.Max = 100\nK.Value = 50", Mouse, "K.Value", Key.None, 250, 40, "50", "55")]
    [InlineData(Common2, "MSComCtl2.UpDown", "", "K.Max = 100\nK.Value = 50", Mouse, "K.Value", Key.None, 130, 20, "50", "51")]
    public void A_handler_sees_the_control_as_it_was_before(string ocx, string type, string props, string load, string handler, string state, Key key, int x, int y,
        string before, string after)
    {
        using var run = OptionTabStopTests.Start(Form(ocx, type, props, load, handler, state).ReplaceLineEndings("\n"), new DebugController { TimeSliceMs = Slice });
        var window = run.Window;
        var control = window.GetVisualDescendants().OfType<Control>().First(c => VBProps.GetName(c) == "K");
        control.Focus();
        OptionTabStopTests.Pump();
        run.Printed.Clear();
        Thread.Sleep(Slice + 50);

        if (key != Key.None) window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        else window.MouseDown(control.TranslatePoint(new Point(x, y), window)!.Value, MouseButton.Left);
        OptionTabStopTests.Pump();

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal("handler " + before);
        // A TreeView chooses its node when the button is let go (measured, #9302).
        if (key == Key.None) window.MouseUp(control.TranslatePoint(new Point(x, y), window)!.Value, MouseButton.Left);
        OptionTabStopTests.Pump();
        run.Call("Say");
        run.Printed[^1].Should().Be("now " + after, "the key or the click still does its work");
    }
}
