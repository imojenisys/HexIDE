using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Dialogs;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A KeyDown that gives the focus away, hides or disables its control, shows a MsgBox, writes the text or unloads the form. In VB6 the key does its work in the
/// control where it was pressed, a letter too (measured, docs/vb6-fidelity-oracle/setfocus-in-keydown-a-held-key-and-undo-by-the-keyboard.md, #9058).
/// </summary>
/// <remarks>
/// The events are raised as Windows sends them: a letter comes to whatever has the focus, right behind its KeyDown, before anything that waits for the message loop.
/// </remarks>
public class KeyDownThatDoesMoreTests
{
    private static string[][] Rows(string file) => File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", file))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).ToArray();

    public static TheoryData<string, bool> Names()
    {
        var names = new TheoryData<string, bool>();
        foreach (var row in Rows("keydown.txt"))
        {
            names.Add(row[0], false);
            names.Add(row[0], true);
        }
        return names;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Names))]
    public void The_key_does_its_work_where_it_was_pressed(string name, bool sliced)
    {
        var row = Rows("keydown.txt").Single(r => r[0] == name);
        const string Key = "KeyCode As Integer, Shift As Integer";
        const string State = "\" [\" & B.Text & \"] \" & B.SelStart & \"+\" & B.SelLength & \" other \" & other.Text";
        string Handlers(string control, string more) => $"""
            Private Sub {control}_KeyDown({Key})
            If KeyCode > 18 Then Debug.Print "{control} kd" & KeyCode & "," & Shift & {State}
            {more}
            End Sub
            Private Sub {control}_KeyPress(KeyAscii As Integer): Debug.Print "{control} kp" & KeyAscii & {State}: End Sub
            Private Sub {control}_KeyUp({Key})
            If KeyCode > 18 Then Debug.Print "{control} ku" & KeyCode & "," & Shift & {State}
            End Sub
            Private Sub {control}_Change(): Debug.Print "{control} Change" & {State}: End Sub

            """;
        using var boxes = new Boxes();
        using var run = OptionTabStopTests.Start($"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3000
               ClientWidth = 6000
               Begin VB.{row[1]} B
                  Height = 315
                  Left = 120
                  TabIndex = 0
                  Top = 120
                  Width = 2500
               End
               Begin VB.TextBox other
                  Height = 285
                  Left = 3000
                  TabIndex = 1
                  Text = "xyz"
                  Top = 120
                  Width = 1500
               End
            End
            Attribute VB_Name = "Form1"
            Private once As Boolean

            """ + Handlers("B", row[2]) + Handlers("other", "") + $"""
            Private Sub Form_Load()
            Me.Show
            B.SetFocus
            B.Text = "abcdef"
            B.SelStart = 3
            End Sub
            Public Sub Fin(): Debug.Print "end" & {State} & " " & ActiveControl.Name: End Sub

            """, sliced ? new DebugController { TimeSliceMs = -1 } : null);
        run.Printed.Clear();

        foreach (var code in row[3].Split(' ').Select(key => int.Parse(key.Split(',')[0])))
            if (code == 13)
                boxes.Answer();
            else
                Press(run.Window, boxes.Open.LastOrDefault(box => box.IsVisible), code);
        if (row[4].Contains(" ~ end"))
            run.Call("Fin");

        run.Errors.Should().BeEmpty();
        string.Join("\n", run.Printed).Should().Be(row[4].Replace(" ~ ", "\n"), "{0}", row[2]);
    }

    public static TheoryData<string, string, int, string, string> Moves()
    {
        var moves = new TheoryData<string, string, int, string, string>();
        foreach (var row in Rows("setfocus.txt"))
            moves.Add(row[0], row[1], int.Parse(row[2]), row[3], row[4]);
        return moves;
    }

    // The focus events come once the key has done its work, and the other control has the focus at the end.
    [AvaloniaTheory]
    [MemberData(nameof(Moves))]
    public void The_focus_moves_after_the_key(string from, string does, int code, string events, string focus)
    {
        var inKeyPress = does.StartsWith("KeyPress ", StringComparison.Ordinal);
        does = inKeyPress ? does["KeyPress ".Length..] : does;
        using var boxes = new Boxes();
        string[] names = ["T1", "T2", "L1", "L2", "LC", "C0", "C1", "C2", "CB"];
        string Control(string name, int i)
        {
            var type = name switch { "CB" => "CommandButton", ['T', _] => "TextBox", ['L', _] => "ListBox", _ => "ComboBox" };
            var more = name switch { "T1" => "Text = \"abc\"", "T2" or "CB" => "", "LC" => "Columns = 3", ['L', _] => "", _ => $"Style = {(name == "C2" ? 2 : name == "C0" ? 1 : 0)}" };
            var height = name is ['L', _] or "C0" ? 1300 : 315;
            return $"   Begin VB.{type} {name}\n      Height = {height}\n      Left = {100 + 1800 * (i % 5)}\n      TabIndex = {i}\n      Top = {i / 5 * 1500}\n      Width = 1700\n      {more}\n   End\n";
        }
        string Handler(string name, string ev, string arguments, string code) => $"Private Sub {name}_{ev}({arguments})\n{code}\nEnd Sub\n";
        var code_ = string.Concat(names.Select(name => Handler(name, "KeyDown", "KeyCode As Integer, Shift As Integer", $"Debug.Print \"{name}.D\" & KeyCode" + (name == from && !inKeyPress ? "\n" + does : ""))
            + Handler(name, "KeyPress", "KeyAscii As Integer", $"Debug.Print \"{name}.P\" & KeyAscii" + (name == from && inKeyPress ? "\n" + does : "")) + Handler(name, "KeyUp", "KeyCode As Integer, Shift As Integer", $"Debug.Print \"{name}.U\" & KeyCode")
            + Handler(name, "GotFocus", "", $"Debug.Print \"{name}.Got\"") + Handler(name, "LostFocus", "", $"Debug.Print \"{name}.Lost\"")
            + (name[0] == 'T' ? "" : Handler(name, "Click", "", $"Debug.Print \"{name}.Click\"")) + (name[0] == 'T' || name is "C0" or "C1" ? Handler(name, "Change", "", $"Debug.Print \"{name}.Change\"") : "")));
        var filled = names.Where(name => name[0] is 'L' or 'C' && name != "CB").ToArray();
        using var run = OptionTabStopTests.Start("VERSION 5.00\nBegin VB.Form Form1\n   ClientHeight = 4500\n   ClientWidth = 9500\n" + string.Concat(names.Select(Control)) + "End\nAttribute VB_Name = \"Form1\"\n" + code_
            + "Private Sub Form_Load()\nDim i\nFor i = 0 To 9\n" + string.Concat(filled.Select(name => $"{name}.AddItem Chr$(97 + i) & \"tem\" & i\n")) + "Next\n"
            + string.Concat(filled.Select(name => $"{name}.ListIndex = 1\n")) + $"Me.Show\n{from}.SetFocus\n{(from == "T1" ? "T1.SelStart = 1" : "")}\nEnd Sub\n"
            + "Public Sub Fin(): Debug.Print ActiveControl.Name: End Sub\n");
        run.Printed.Clear();

        Press(run.Window, null, code);
        if (boxes.Open.Count > 0)
            boxes.Answer();

        string.Join(" ", run.Printed.Where(e => !inKeyPress || e.Split('.')[1] is not ("Lost" or "Got" or ['U', ..]))).Should().Be(events);
        run.Printed.Clear();
        run.Call("Fin");
        run.Printed.Should().Equal(focus);
        run.Errors.Should().BeEmpty();
    }

    private static void Press(Window form, Window? box, int code)
    {
        var (key, text) = code switch
        {
            >= 65 and <= 90 => (Key.A + (code - 65), ((char)(code + 32)).ToString()),
            8 => (Key.Back, null),
            34 => (Key.PageDown, null),
            37 => (Key.Left, null),
            38 => (Key.Up, null),
            39 => (Key.Right, null),
            40 => (Key.Down, null),
            46 => (Key.Delete, (string?)null),
            _ => throw new InvalidOperationException("The rows have a key this test doesn't know."),
        };
        var at = Focused(form, box);
        at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = at });
        if (text is not null)
        {
            // A box that KeyDown has opened has the focus by now.
            at = Focused(form, form.OwnedWindows.LastOrDefault(owned => owned.Content is MessageBox) ?? box);
            at.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text, Source = at });
        }
        OptionTabStopTests.Pump();
        if (!form.IsVisible || form.OwnedWindows.Any(owned => owned.Content is MessageBox))
            return;
        at = Focused(form, box);
        at.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key, Source = at });
        OptionTabStopTests.Pump();
    }

    private static InputElement Focused(Window form, Window? box) =>
        (box ?? form).FocusManager?.GetFocusedElement() as InputElement ?? box ?? form;

    private sealed class Boxes : IDisposable
    {
        private readonly IDisposable watch;
        internal List<Window> Open { get; } = [];

        internal Boxes() => watch = Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) =>
        {
            if (window.Content is MessageBox)
                Open.Add(window);
        });

        internal void Answer()
        {
            ((MessageBox)Open[^1].Content!).GetVisualDescendants().OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            OptionTabStopTests.Pump();
        }

        public void Dispose()
        {
            foreach (var box in Open)
                box.Close();
            OptionTabStopTests.Pump();
            watch.Dispose();
        }
    }
}
