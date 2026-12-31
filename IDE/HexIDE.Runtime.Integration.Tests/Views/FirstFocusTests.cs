using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Which control has the focus once a form is shown (#9159): the first by TabIndex over the whole form, those in a Frame or a PictureBox among them, that's a stop for Tab.
/// If none is, the first that can have it. Every line of TestData/FirstFocus/forms.txt is VB6's own, from forms made at random. The oracle page is
/// the-control-a-shown-form-focuses.md.
/// </summary>
public class FirstFocusTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private static string[][] Read(string file) => File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "FirstFocus", file))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).ToArray();

    private static readonly string[][] Rows = Read("forms.txt");
    private static readonly string[][] KeyRows = Read("keys.txt");

    public static TheoryData<string> Forms() => [.. Rows.Select(row => row[0])];

    public static TheoryData<string> Keys() => [.. KeyRows.Select(row => row[0])];

    [AvaloniaTheory]
    [MemberData(nameof(Forms))]
    public void It_is_the_control_that_VB6_gives_it_to(string name)
    {
        var row = Rows.Single(row => row[0] == name);

        Run(row[1] == "child", row[2], "", """
            Public Sub Tell()
            If ActiveControl Is Nothing Then Debug.Print "-" Else Debug.Print ActiveControl.Name
            End Sub
            """, (form, _) => form.Context.ExecuteSub("Tell")).Should().Be(row[3]);
    }

    // And where Tab goes from there: past what a disabled or a hidden Frame holds.
    [AvaloniaTheory]
    [MemberData(nameof(Keys))]
    public void Its_events_and_those_of_the_next_ones_are_those_of_VB6(string name)
    {
        var row = KeyRows.Single(row => row[0] == name);
        var names = row[1].Split(", ").Where(cell => cell.Contains(' ')).Select(cell => cell.Split(' ')[1]).Where(name => name[0] is not ('F' or 'L'));
        var handlers = string.Join("\r\n", names.Select(name => $"""
            Private Sub {name}_GotFocus()
            Debug.Print "{name}.GotFocus " & Act()
            End Sub
            Private Sub {name}_LostFocus()
            Debug.Print "{name}.LostFocus " & Act()
            End Sub
            Private Sub {name}_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "{name}.KeyDown " & KeyCode & " " & Act()
            End Sub
            Private Sub {name}_KeyPress(KeyAscii As Integer)
            Debug.Print "{name}.KeyPress " & KeyAscii & " " & Act()
            End Sub
            Private Sub {name}_KeyUp(KeyCode As Integer, Shift As Integer)
            Debug.Print "{name}.KeyUp " & KeyCode & " " & Act()
            End Sub
            {(name[0] == 'O' ? $"Private Sub {name}_Click()\r\nDebug.Print \"{name}.Click \" & Act()\r\nEnd Sub" : "")}
            """));

        Run(false, row[1], row[2], $"""
            Private Function Act() As String
            Act = "-"
            If Not ActiveControl Is Nothing Then Act = ActiveControl.Name
            End Function
            Private Sub Form_GotFocus()
            Debug.Print "Form1.GotFocus"
            End Sub
            Private Sub Form_LostFocus()
            Debug.Print "Form1.LostFocus"
            End Sub
            Private Sub Form_KeyDown(KeyCode As Integer, Shift As Integer)
            Debug.Print "Form1.KeyDown " & KeyCode
            End Sub
            Private Sub Form_KeyPress(KeyAscii As Integer)
            Debug.Print "Form1.KeyPress " & KeyAscii
            End Sub
            {handlers}
            """, (_, window) =>
        {
            foreach (var key in new[] { Key.X, Key.Tab, Key.Y, Key.Tab, Key.Z })
            {
                var letter = key == Key.Tab ? null : key.ToString().ToLowerInvariant();
                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, letter);
                if (letter is not null)
                    window.KeyTextInput(letter);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, letter);
                Settle();
            }
        }).Should().Be(row[3]);
    }

    // A program that hides a Frame and shows it again finds its TabStop as it was, and Tab goes in again.
    [AvaloniaTheory]
    [InlineData("Frame F1 0, (, TextBox T1 1, ), TextBox T2 2", "F1", "T2 T1 T2")]
    [InlineData("PictureBox P1 0, (, TextBox T1 1, ), TextBox T2 2", "P1", "T2 P1 T1 T2")]
    [InlineData("PictureBox P1 0 s, (, TextBox T1 1, ), TextBox T2 2", "P1", "T2 T1 T2")]
    public void Tab_goes_into_it_again_once_it_is_shown(string controls, string box, string expected)
    {
        var printed = Run(false, controls, $"{box}.Visible = False", $"""
            Public Sub Tell()
            Debug.Print ActiveControl.Name
            End Sub
            Public Sub Again()
            {box}.Visible = True
            End Sub
            """, (form, window) =>
        {
            void Tab()
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.None, null);
                Settle();
            }
            Tab();
            form.Context.ExecuteSub("Tell");
            Settle();
            form.Context.ExecuteSub("Again");
            Settle();
            for (var i = 0; i < expected.Split(' ').Length - 1; i++)
            {
                Tab();
                form.Context.ExecuteSub("Tell");
                Settle();
            }
        });

        printed.Replace(" ~", "").Should().Be(expected);
    }

    // SetFocus to a box that's hidden or disabled, or to what it holds, is error 5 and moves nothing (measured, sw80).
    [AvaloniaTheory]
    [InlineData("F1", "", "T1", "0 T1")]
    [InlineData("F1", "Visible", "T1", "5 T9")]
    [InlineData("F1", "Enabled", "T1", "5 T9")]
    [InlineData("P1", "", "P1", "0 P1")]
    [InlineData("P1", "Visible", "P1", "5 T9")]
    [InlineData("P1", "Enabled", "P1", "5 T9")]
    [InlineData("P1", "Visible", "T2", "5 T9")]
    [InlineData("P1", "Enabled", "T2", "5 T9")]
    public void SetFocus_does_not_reach_into_a_hidden_box(string box, string property, string target, string expected)
    {
        Run(false, "TextBox T9 0, Frame F1 1, (, TextBox T1 2, ), PictureBox P1 3, (, TextBox T2 4, )", property == "" ? "" : $"{box}.{property} = False", $"""
            Public Sub Tell()
            On Error Resume Next
            {target}.SetFocus
            Debug.Print Err.Number & " " & ActiveControl.Name
            End Sub
            """, (form, _) => form.Context.ExecuteSub("Tell")).Should().Be(expected);
    }

    // The first control is an option button, which takes the focus once Form_Load is over. Its Click follows only where it's still the chosen one (measured, #9213).
    [AvaloniaTheory]
    [InlineData("Me.Show", "O1.GotFocus O1.Click")]
    [InlineData("Me.Show: O2.Value = True", "O2.Click O1.GotFocus")]
    [InlineData("Me.Show: O1.Value = False", "O1.GotFocus")]
    public void An_option_that_gets_it_raises_Click_only_while_it_is_chosen(string load, string expected)
    {
        Run(false, "OptionButton O1 0, OptionButton O2 1", load, """
            Private Sub O1_GotFocus(): Debug.Print "O1.GotFocus": End Sub
            Private Sub O2_GotFocus(): Debug.Print "O2.GotFocus": End Sub
            Private Sub O1_Click(): Debug.Print "O1.Click": End Sub
            Private Sub O2_Click(): Debug.Print "O2.Click": End Sub
            """, (_, _) => { }).Replace(" ~", "").Should().Be(expected);
    }

    private static void Settle()
    {
        for (var i = 0; i < 10; i++)
            Dispatcher.UIThread.RunJobs();
    }

    private static string Run(bool child, string controls, string load, string code, Action<IRuntimeFormView, Window> act)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        FormDefinition Add(string source)
        {
            var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
            project.AddForm(form);
            return form;
        }
        if (child)
            Add("""
                VERSION 5.00
                Begin VB.MDIForm Mdi
                   ClientHeight = 6000
                   ClientWidth = 9000
                End
                Attribute VB_Name = "Mdi"
                """);
        project.StartupForm = Add($"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 3500
               ClientWidth = 5000
               {(child ? "MDIChild = -1" : "")}
            {Blocks(controls)}
            End
            Attribute VB_Name = "Form1"
            {code}
            Private Sub Form_Load()
            {load}
            End Sub
            """);
        var printed = new List<string>();
        var errors = new List<Exception>();
        void Failed(VBWindowContext _, Exception error) => errors.Add(error);
        VBWindowContext.Faulted += Failed;
        VBWindowContext.RunTimeError += Failed;
        VBWindowContext.CompileError += Failed;
        VBDebugConsole.Output += printed.Add;
        var opened = new List<VBFormRuntime>();
        using var watch = Window.WindowOpenedEvent.AddClassHandler<VBFormRuntime>((window, _) => opened.Add(window));
        using var cancel = new CancellationTokenSource();
        try
        {
            _ = VBLoader.RunMadeProgram(project, cancel.Token, out _);
            Settle();
            var program = opened[0].Context.Program!;
            act((IRuntimeFormView)program.LoadedForms.Single(form => form.ClassName == "Form1").FormWindow!, opened[0]);
            Settle();
            errors.Should().BeEmpty();
            return string.Join(" ~ ", printed);
        }
        finally
        {
            cancel.Cancel();
            Settle();
            foreach (var window in opened)
                window.Close();
            Settle();
            VBDebugConsole.Output -= printed.Add;
            VBWindowContext.Faulted -= Failed;
            VBWindowContext.RunTimeError -= Failed;
            VBWindowContext.CompileError -= Failed;
        }
    }

    private static string Blocks(string controls)
    {
        var text = new StringBuilder();
        var cells = controls.Split(", ", StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < cells.Length; i++)
        {
            if (cells[i] is "(" or ")")
            {
                if (cells[i] == ")")
                    text.AppendLine("End");
                continue;
            }
            var parts = cells[i].Split(' ');
            var flags = parts.Length > 3 ? parts[3] : "";
            var holds = parts[0] is "Frame" or "PictureBox";
            text.AppendLine($"""
                Begin VB.{parts[0]} {parts[1]}
                Height = {(holds ? 1500 : 300)}
                Left = {60 + i % 4 * 1000}
                TabIndex = {parts[2]}
                Top = {(holds ? 1500 : 60)}
                Width = {(holds ? 1900 : 900)}
                {(flags.Contains('e') ? "Enabled = 0" : "")}
                {(flags.Contains('h') ? "Visible = 0" : "")}
                {(flags.Contains('s') ? "TabStop = 0" : "")}
                {(flags.Contains('v') ? "Value = -1" : "")}
                """);
            if (i + 1 == cells.Length || cells[i + 1] != "(")
                text.AppendLine("End");
        }
        return text.ToString();
    }
}
