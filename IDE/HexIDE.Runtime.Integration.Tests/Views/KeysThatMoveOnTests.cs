using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Integration.Tests;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A key whose handler shows another form, hides its own, or gives the focus away while a LostFocus gives it back (#9058). In VB6 the key does its work first, a letter too, and then
/// come the LostFocus, Deactivate, Activate and GotFocus, each before what a handler of theirs does (measured, docs/vb6-fidelity-oracle/a-lostfocus-that-moves-the-focus.md).
/// </summary>
public class KeysThatMoveOnTests
{
    public static TheoryData<string, string, string, int, string, bool> Rows()
    {
        var rows = new TheoryData<string, string, string, int, string, bool>();
        foreach (var row in File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", "forms.txt"))
                     .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')))
            foreach (var jobsFirst in new[] { false, true })
                rows.Add(row[0], row[1], row[2], int.Parse(row[3]), row[4], jobsFirst);
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Rows))]
    public void The_events_come_as_in_VB6(string first, string moves, string does, int code, string events, bool jobsFirst)
    {
        var comesBack = does == "B.SetFocus";
        const string Arguments = "KeyCode As Integer, Shift As Integer";
        string Sub(string name, string arguments, string log) =>
            $"Private Sub {name}({arguments})\nDebug.Print {log}\n" + (name == moves ? $"n = n + 1: If n = 1 Then {does}\n" : "") + "End Sub\n";
        string Keys(string control) => Sub($"{control}_KeyDown", Arguments, $"\"{control}.KeyDown \" & KeyCode") + Sub($"{control}_KeyUp", Arguments, $"\"{control}.KeyUp \" & KeyCode")
            + Sub($"{control}_KeyPress", "KeyAscii As Integer", $"\"{control}.KeyPress \" & KeyAscii");
        string Plain(string control, params string[] names) => string.Concat(names.Select(name => Sub($"{control}_{name}", "", $"\"{control}.{name}\"")));
        using var run = OptionTabStopTests.Start($$"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 6000
               Begin VB.TextBox Text1
                  Enabled = {{(first == "Form" ? 0 : -1)}}
                  Height = 315
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 2000
               End
               Begin VB.{{(first == "B" ? "ListBox" : "TextBox")}} B
                  Enabled = {{(first == "Form" ? 0 : -1)}}
                  Height = 600
                  Left = 120
                  TabIndex = 1
                  Top = 1000
                  Width = 2000
               End
            End
            Attribute VB_Name = "Form1"
            Private n As Integer

            """ + Keys("Text1") + Plain("Text1", "GotFocus", "Change") + Keys("B") + Plain("B", "GotFocus", "LostFocus", "Click").Replace("Private Sub B_Click()", first == "B" ? "Private Sub B_Click()" : "Private Sub None()")
            + Keys("Form") + Plain("Form", "GotFocus", "LostFocus") + $"""
            Private Sub Text1_LostFocus()
            Debug.Print "Text1.LostFocus"
            {(comesBack ? "Text1.SetFocus" : "")}
            End Sub
            Private Sub Form_Activate(): Debug.Print "Form1.Activate": End Sub
            Private Sub Form_Deactivate(): Debug.Print "Form1.Deactivate": End Sub
            Private Sub Form_Load()
            {(first == "B" ? "B.AddItem \"one\": B.AddItem \"two\"" : "")}
            Me.Show
            {(first == "Form" ? "" : first + ".SetFocus")}
            End Sub
            Public Sub Fin(): Unload Form2: End Sub

            """, second: $"""
            VERSION 5.00
            Begin VB.Form Form2
               ClientHeight = 2000
               ClientWidth = 3000
               Begin VB.TextBox Text9
                  Height = 315
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 2000
               End
            End
            Attribute VB_Name = "Form2"
            Private Sub Form_Load(): Debug.Print "Form2.Load": End Sub
            Private Sub Form_Activate(): Debug.Print "Form2.Activate": End Sub
            Private Sub Text9_GotFocus(): Debug.Print "Text9.GotFocus": End Sub
            Private Sub Text9_KeyDown({Arguments})
            Debug.Print "Text9.KeyDown " & KeyCode
            If KeyCode = 27 Then Unload Me
            End Sub
            Private Sub Text9_KeyUp({Arguments}): Debug.Print "Text9.KeyUp " & KeyCode: End Sub
            """);
        var forms = new List<Window> { run.Window };
        using var watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => forms.Add(window));
        run.Printed.Clear();

        Press(code);
        if (does.Contains("vbModal"))
            Press(27);

        var inKeyPress = moves.EndsWith("KeyPress", StringComparison.Ordinal);
        run.Errors.Should().BeEmpty();
        run.Printed.Where(e => !inKeyPress || !e.Contains(".KeyUp ")).Should().Equal(events.Split(" ~ "));
        run.Call("Fin");

        void Press(int code)
        {
            var (key, text) = code switch
            {
                13 => (Key.Enter, null),
                27 => (Key.Escape, null),
                40 => (Key.Down, null),
                114 => (Key.F3, null),
                88 => (Key.X, "x"),
                _ => throw new InvalidOperationException("The rows have a key this test doesn't know."),
            };
            var at = Focused();
            at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = at });
            // As Windows sends it: right behind its KeyDown, before anything that waits for the message loop. On a Mac Avalonia runs the jobs above Input before it.
            if (text is not null)
            {
                if (jobsFirst)
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Default);
                at = Focused();
                at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text, Source = at });
            }
            OptionTabStopTests.Pump();
            at = Focused();
            at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, Source = at });
            OptionTabStopTests.Pump();
        }

        InputElement Focused()
        {
            var form = forms.LastOrDefault(form => form.IsVisible) ?? run.Window;
            return form.FocusManager?.GetFocusedElement() as InputElement ?? form;
        }
    }

    // A list's KeyDown goes to a combo box, on a form without a text box: each letter goes to the control that heard it.
    [AvaloniaFact]
    public void A_letter_stays_where_it_was_pressed_on_a_form_without_a_text_box()
    {
        using var run = OptionTabStopTests.Start("""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 6000
               Begin VB.ListBox List1
                  Height = 1200
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 2000
               End
               Begin VB.ComboBox Combo1
                  Height = 315
                  Left = 3000
                  TabIndex = 1
                  Top = 120
                  Width = 2000
               End
            End
            Attribute VB_Name = "Form1"
            Private Sub List1_KeyDown(KeyCode As Integer, Shift As Integer): Combo1.SetFocus: End Sub
            Private Sub List1_KeyPress(KeyAscii As Integer): Debug.Print "List1 " & Chr$(KeyAscii): End Sub
            Private Sub Combo1_KeyPress(KeyAscii As Integer): Debug.Print "Combo1 " & Chr$(KeyAscii): End Sub
            Public Sub Fin(): Debug.Print Combo1.Text: End Sub
            """);

        foreach (var letter in "smith")
        {
            var key = Key.A + (letter - 'a');
            var at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
            at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = at });
            at = (InputElement)run.Window.FocusManager!.GetFocusedElement()!;
            at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = letter.ToString(), Source = at });
            OptionTabStopTests.Pump();
        }
        run.Call("Fin");

        run.Printed.Should().Equal("List1 s", "Combo1 m", "Combo1 i", "Combo1 t", "Combo1 h", "mith");
    }
}
