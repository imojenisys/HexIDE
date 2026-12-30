using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// A key that a menu's item has as its shortcut goes on to the control with the focus where the item can't be chosen: disabled, hidden, in a menu that is, or made so by the
/// menu's own Click (#9160). A letter with Ctrl raises KeyDown before the menu's Click. Every other key comes to the menu first, and raises none if the menu takes it.
/// Every line of TestData/Keys/shortcuts.txt is VB6's own, from real keys. The oracle page is when-a-menus-click-is-raised.md.
/// </summary>
public class MenuShortcutGoesOnTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private static readonly string[][] Rows = File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", "shortcuts.txt"))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).ToArray();

    // The second time the handlers give the thread back at every statement, as one in a real window does now and then.
    public static TheoryData<string, bool> Programs()
    {
        var programs = new TheoryData<string, bool>();
        foreach (var row in Rows)
        {
            programs.Add(row[0], false);
            programs.Add(row[0], true);
        }
        return programs;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Programs))]
    public void The_key_does_what_it_does_in_VB6(string name, bool sliced)
    {
        var row = Rows.Single(row => row[0] == name);
        var control = row[1].Split(' ');
        var list = control[0] == "ListBox";
        var may = row[5].Split(' ');
        var state = list ? "\"[\" & C1.ListIndex & \"]\"" : "\"[\" & C1.Text & \",\" & C1.SelStart & \"+\" & C1.SelLength & \"]\"";
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4000
               ClientWidth = 4000
               {(row[6] == "keypreview" ? "KeyPreview = -1" : "")}
               Begin VB.{control[0]} C1
                  Height = {(list ? 1500 : 315)}
                  Left = 120
                  {(control.Length > 1 ? control[1].Replace("=", " = ") : "")}
                  Top = 120
                  Width = 2000
               End
               Begin VB.Menu mEdit
                  Caption = "Edit"
                  Enabled = {may[2]}
                  Visible = {may[3]}
                  Begin VB.Menu mA
                     Caption = "Item"
                     Enabled = {may[0]}
                     Shortcut = {row[2]}
                     Visible = {may[1]}
                  End
                  Begin VB.Menu mB
                     Caption = "Other"
                  End
               End
               Begin VB.Menu mFile
                  Caption = "File"
               End
            End
            Attribute VB_Name = "Form1"
            Private Function St() As String
            St = {state}
            End Function
            Private Sub Form_Load()
            {(list ? "C1.AddItem \"apple\"\r\nC1.AddItem \"banana\"" : "C1.Text = \"abc\"\r\nC1.SelStart = 1\r\nC1.SelLength = 1")}
            {(row[6] == "nofocus" ? "C1.Enabled = False" : "")}
            End Sub
            {(row[6] == "" ? "" : """
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
            If KeyCode < 16 Or KeyCode > 18 Then Debug.Print "Form.KeyDown " & KeyCode
            End Sub
            Private Sub Form_KeyPress(KeyAscii As Integer)
            Debug.Print "Form.KeyPress " & KeyAscii
            End Sub
            Private Sub Form_KeyUp(KeyCode As Integer, Shift As Integer)
            If KeyCode < 16 Or KeyCode > 18 Then Debug.Print "Form.KeyUp " & KeyCode
            End Sub
            """)}
            Private Sub mEdit_Click()
            Debug.Print "Edit"
            {row[9]}
            End Sub
            Private Sub mA_Click()
            Debug.Print "Click " & St()
            End Sub
            Private Sub C1_KeyDown(KeyCode As Integer, Shift As Integer)
            If KeyCode >= 16 And KeyCode <= 18 Then Exit Sub
            Debug.Print "KeyDown " & KeyCode & " " & St()
            {row[7]}
            End Sub
            Private Sub C1_KeyPress(KeyAscii As Integer)
            Debug.Print "KeyPress " & KeyAscii & " " & St()
            {row[8]}
            End Sub
            Private Sub C1_{(list ? "Click" : "Change")}()
            Debug.Print "{(list ? "Click" : "Change")} " & St()
            End Sub
            Private Sub C1_KeyUp(KeyCode As Integer, Shift As Integer)
            If KeyCode < 16 Or KeyCode > 18 Then Debug.Print "KeyUp " & KeyCode & " " & St()
            End Sub
            """;
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var printed = new List<string>();
        var errors = new List<Exception>();
        void Failed(VBWindowContext _, Exception error) => errors.Add(error);
        VBWindowContext.Faulted += Failed;
        VBWindowContext.RunTimeError += Failed;
        VBDebugConsole.Output += printed.Add;
        VBFormRuntime? window = null;
        try
        {
            VBLoader.RunForm(form, CancellationToken.None, out window, sliced ? new DebugController { TimeSliceMs = -1 } : null);
            Dispatcher.UIThread.RunJobs();
            window!.UpdateLayout();
            _ = window.Clipboard!.SetTextAsync("clp");
            Dispatcher.UIThread.RunJobs();
            printed.Clear();

            var key = int.Parse(row[3]) switch { 8 => Key.Back, 45 => Key.Insert, 46 => Key.Delete, >= 112 and var f => Key.F1 + f - 112, var letter => Key.A + letter - 'A' };
            var (held, with) = row[4] switch
            {
                "16" => (Key.LeftShift, RawInputModifiers.Shift),
                "17" => (Key.LeftCtrl, RawInputModifiers.Control),
                "18" => (Key.LeftAlt, RawInputModifiers.Alt),
                _ => (Key.None, RawInputModifiers.None),
            };
            if (held != Key.None)
                window.KeyPress(held, with, PhysicalKey.None, null);
            window.KeyPress(key, with, PhysicalKey.None, null);
            window.KeyRelease(key, with, PhysicalKey.None, null);
            if (held != Key.None)
                window.KeyRelease(held, RawInputModifiers.None, PhysicalKey.None, null);
            for (var i = 0; i < 10; i++)
                Dispatcher.UIThread.RunJobs();

            if (row[^1].Contains("clipboard ", StringComparison.Ordinal))
            {
                var clipboard = "";
                Dispatcher.UIThread.InvokeAsync(async () => clipboard = await window.Clipboard!.TryGetTextAsync() ?? "");
                Dispatcher.UIThread.RunJobs();
                printed.Add($"clipboard {clipboard}");
            }
            errors.Should().BeEmpty();
            string.Join(" ~ ", printed).Should().Be(row[^1]);
        }
        finally
        {
            window?.Close();
            Dispatcher.UIThread.RunJobs();
            VBDebugConsole.Output -= printed.Add;
            VBWindowContext.Faulted -= Failed;
            VBWindowContext.RunTimeError -= Failed;
        }
    }
}
