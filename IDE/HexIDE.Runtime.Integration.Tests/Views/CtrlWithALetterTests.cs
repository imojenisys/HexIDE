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
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// Ctrl with each letter raises KeyPress with 1 to 26, and the control goes by the character that KeyPress leaves: a text box copies on 3, pastes on 22, cuts on
/// 24, takes back on 26 and deletes on 8, and a list looks for the letter (#9155). So a program that sets KeyAscii to 0 keeps its box from being pasted into.
/// Every line of TestData/Keys/ctrl.txt is VB6's own, from real keys. The oracle page is key-events-keydown-keypress-and-keyup.md.
/// </summary>
public class CtrlWithALetterTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private static readonly string[][] Rows = File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", "ctrl.txt"))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t')).ToArray();

    // The second time the handlers give the thread back at every statement, as one in a real window does now and then.
    public static TheoryData<string, string, bool> Controls()
    {
        var controls = new TheoryData<string, string, bool>();
        foreach (var row in Rows)
        {
            controls.Add(row[0], row[1], false);
            controls.Add(row[0], row[1], true);
        }
        return controls;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Controls))]
    public void Each_letter_does_what_it_does_in_VB6(string control, string keyPress, bool sliced)
    {
        var letters = Rows.Single(row => row[0] == control && row[1] == keyPress)[2].Split(' ').Select(cell => cell.Split(':')).ToArray();
        var text = IsText(control);
        using var run = new Run(control, keyPress, sliced);

        var seen = letters.Select(cell =>
        {
            run.Fresh();
            run.Press(Key.A + (cell[0][0] - 'A'), RawInputModifiers.Control);
            var after = run.State();
            // HexIDE selects all on Ctrl+A, where VB6 does nothing.
            return $"{cell[0]}:{run.KeyPresses}:{(text && (after == "abc,1+1,clp" || cell[1] == "1" && after == "abc,0+3,clp") ? "=" : after)}";
        }).ToArray();

        seen.Should().Equal(letters.Select(cell => string.Join(':', cell)));
    }

    // Each is VB6's own (sw68, sw70), with the b of abc selected in a TextBox, and all of it in a ComboBox.
    [AvaloniaTheory]
    [InlineData("TextBox", Key.B, 1, "abc,0+3,clp")] // HexIDE's own: VB6 does nothing.
    [InlineData("TextBox", Key.B, 3, "abc,1+1,b")]
    [InlineData("TextBox", Key.B, 5, "abc,1+1,clp")]
    [InlineData("TextBox", Key.B, 8, "ac,1+0,clp")]
    [InlineData("TextBox", Key.B, 9, "abc,1+1,clp")]
    [InlineData("TextBox", Key.B, 13, "abc,1+1,clp")]
    [InlineData("TextBox", Key.B, 22, "aclpc,4+0,clp")]
    [InlineData("TextBox", Key.B, 24, "ac,1+0,b")]
    [InlineData("TextBox", Key.B, 27, "abc,1+1,clp")]
    [InlineData("TextBox", Key.Enter, 22, "aclpc,4+0,clp")]
    [InlineData("TextBox MultiLine=-1", Key.B, 9, "aTc,2+0,clp")]
    [InlineData("TextBox MultiLine=-1", Key.B, 10, "aRNc,3+0,clp")]
    [InlineData("TextBox MultiLine=-1", Key.B, 13, "aRNc,3+0,clp")]
    [InlineData("ComboBox Style=0", Key.B, 3, "abc,1+1,b")]
    [InlineData("ComboBox Style=0", Key.B, 22, "aclpc,4+0,clp")]
    [InlineData("ComboBox Style=0", Key.B, 24, "ac,1+0,b")]
    [InlineData("ComboBox Style=0", Key.B, 5, "abc,1+1,clp")]
    public void Another_key_that_KeyPress_makes_such_a_character_does_the_same(string control, Key key, int character, string after)
    {
        foreach (var sliced in new[] { false, true })
        {
            using var run = new Run(control, $"KeyAscii = {character}", sliced);
            run.Fresh();
            run.Press(key, text: key == Key.B ? "b" : null);
            run.State().Should().Be(after);
        }
    }

    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox Style=0")]
    public void The_usual_line_that_keeps_all_but_digits_out_keeps_pasting_out_too(string control)
    {
        using var run = new Run(control, "If (KeyAscii < 48 Or KeyAscii > 57) And KeyAscii <> 8 Then KeyAscii = 0", false);
        run.Fresh();

        run.Press(Key.V, RawInputModifiers.Control);
        run.State().Should().Be("abc,1+1,clp");
        run.Press(Key.D8, text: "8");
        run.State().Should().Be("a8c,2+0,clp");
        run.Press(Key.Back);
        run.State().Should().Be("ac,1+0,clp");
    }

    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox Style=0")]
    public void A_form_with_KeyPreview_can_keep_pasting_out_as_well(string control)
    {
        using var run = new Run(control, "", false, form: "If KeyAscii = 22 Then KeyAscii = 0");
        run.Fresh();

        run.Press(Key.V, RawInputModifiers.Control);
        run.State().Should().Be("abc,1+1,clp");
        run.Press(Key.X, RawInputModifiers.Control);
        run.State().Should().Be("ac,1+0,b");
    }

    // What the handler puts on the clipboard is what's pasted (sw70).
    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox Style=0")]
    public void KeyPress_can_change_what_is_pasted(string control)
    {
        using var run = new Run(control, "If KeyAscii = 22 Then x = UCase(Clipboard.GetText): Clipboard.Clear: Clipboard.SetText x", false);
        run.Fresh();

        run.Press(Key.V, RawInputModifiers.Control);

        run.State().Should().Be("aCLPc,4+0,CLP");
    }

    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox Style=0")]
    public void Undo_comes_after_KeyPress_and_not_at_all_for_0(string control)
    {
        using var run = new Run(control, "If KeyAscii = 26 And held Then KeyAscii = 0", false);
        run.Fresh();
        run.Press(Key.X, text: "x");
        run.State().Should().Be("axc,2+0,clp");

        run.Call("Hold");
        run.Press(Key.Z, RawInputModifiers.Control);
        run.State().Should().Be("axc,2+0,clp");
        run.Call("LetGo");
        run.Press(Key.Z, RawInputModifiers.Control);
        run.State().Should().StartWith("abc,");
    }

    // Ctrl+Y isn't VB6's. A letter that KeyPress makes 26 takes back too (sw70).
    [AvaloniaTheory]
    [InlineData("TextBox")]
    [InlineData("ComboBox Style=0")]
    public void What_was_taken_back_comes_again(string control)
    {
        using var run = new Run(control, "If KeyAscii = 98 Then KeyAscii = 26", false);
        run.Fresh();
        run.Press(Key.X, text: "x");
        run.State().Should().Be("axc,2+0,clp");

        run.Press(Key.B, text: "b");
        run.State().Should().StartWith("abc,");
        run.Press(Key.Y, RawInputModifiers.Control);
        run.State().Should().StartWith("axc,");
    }

    // sw68 and sw69: a sorted list puts the letters together with Ctrl as without, one with MultiSelect moves, and only while Ctrl is down is 1 an A.
    [AvaloniaFact]
    public void A_list_takes_the_letters_with_Ctrl_as_those_without()
    {
        using (var sorted = new Run("ListBox Sorted=-1", "", false, items: "ant abbey bat cat"))
        {
            sorted.Press(Key.A, RawInputModifiers.Control);
            sorted.State().Should().Be("0!", "abbey stands first");
            sorted.Press(Key.B, RawInputModifiers.Control);
            sorted.State().Should().Be("0!", "it starts with AB");
        }
        using (var several = new Run("ListBox MultiSelect=1", "", false))
        {
            several.Press(Key.B, RawInputModifiers.Control);
            several.State().Should().Be("1!");
        }
        using var plain = new Run("ListBox", "KeyAscii = 1", false);
        plain.Press(Key.B, text: "b");
        plain.State().Should().Be("-1");
    }

    // VB6 hasn't heard of Cmd, but a program that keeps its box from being pasted into has to be asked on a Mac as well.
    [AvaloniaTheory]
    [InlineData(Key.V, KeyModifiers.Meta, KeyModifiers.Meta, 22)]
    [InlineData(Key.C, KeyModifiers.Meta, KeyModifiers.Meta, 3)]
    [InlineData(Key.Z, KeyModifiers.Meta | KeyModifiers.Shift, KeyModifiers.Meta, null)]
    [InlineData(Key.S, KeyModifiers.Meta, KeyModifiers.Meta, null)]
    [InlineData(Key.V, KeyModifiers.Meta, KeyModifiers.Control, null)]
    [InlineData(Key.V, KeyModifiers.Control, KeyModifiers.Meta, null)]
    public void Cmd_is_Ctrl_for_the_five_keys_of_a_text_box_on_a_Mac(Key key, KeyModifiers pressed, KeyModifiers command, int? character) =>
        ControlCharacter.OfCommand(new KeyEventArgs { Key = key, KeyModifiers = pressed }, command).Should().Be(character);

    private static bool IsText(string control) => control.StartsWith("TextBox", StringComparison.Ordinal) || control.StartsWith("ComboBox", StringComparison.Ordinal) && !control.Contains("Style=2");

    private sealed class Run : IDisposable
    {
        private readonly List<string> printed = [];
        private readonly List<Exception> errors = [];
        private readonly Action<string> print;
        private readonly VBFormRuntime window;
        private readonly bool text;
        private readonly bool list;

        public string KeyPresses => string.Join(',', printed.Where(line => line.StartsWith("P ", StringComparison.Ordinal)).Select(line => line[2..]));

        public Run(string control, string keyPress, bool sliced, string form = "", string items = "apple banana cherry hat ink jam mint very xylo yes zoo 1one")
        {
            var type = control.Split(' ')[0];
            var properties = control.Contains(' ') ? control.Split(' ')[1].Split('|') : [];
            text = IsText(control);
            list = !text && type != "CommandButton";
            var source = $"""
                VERSION 5.00
                Begin VB.Form Form1
                   ClientHeight = 4000
                   ClientWidth = 4000
                   {(form == "" ? "" : "KeyPreview = -1")}
                   Begin VB.{type} Box1
                      Height = {(type == "ListBox" || control.Contains("Style=1") || control.Contains("MultiLine") ? 1500 : 315)}
                      Left = 120
                      {string.Join("\r\n", properties.Select(property => property.Replace("=", " = ")))}
                      Top = 120
                      Width = 2000
                   End
                End
                Attribute VB_Name = "Form1"
                Private quiet As Boolean
                Private held As Boolean
                Private x As String
                Private Sub Form_Load()
                {(list ? string.Join("\r\n", items.Split(' ').Select(item => $"Box1.AddItem \"{item}\"")) : "")}
                End Sub
                Public Sub Hold()
                held = True
                End Sub
                Public Sub LetGo()
                held = False
                End Sub
                Public Sub Fresh()
                quiet = True
                {(text ? "Box1.Text = \"abc\"\r\nBox1.SelStart = 1\r\nBox1.SelLength = 1" : list ? "Box1.ListIndex = -1" : "")}
                quiet = False
                End Sub
                Public Sub State()
                Debug.Print "S " & {(text ? "Replace(Replace(Replace(Box1.Text, vbTab, \"T\"), vbCr, \"R\"), vbLf, \"N\") & \",\" & Box1.SelStart & \"+\" & Box1.SelLength" : list ? "Box1.ListIndex" : "\"\"")}
                End Sub
                {(form == "" ? "" : $"Private Sub Form_KeyPress(KeyAscii As Integer)\r\n{form}\r\nEnd Sub")}
                Private Sub Box1_KeyPress(KeyAscii As Integer)
                Debug.Print "P " & KeyAscii
                {keyPress}
                End Sub
                Private Sub Box1_Click()
                If Not quiet Then Debug.Print "Click"
                End Sub
                """;
            var project = new ProjectDefinition(VBProjectType.EXE, "P");
            var definition = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
            project.AddForm(definition);
            print = printed.Add;
            VBDebugConsole.Output += print;
            VBWindowContext.Faulted += Failed;
            VBWindowContext.RunTimeError += Failed;
            VBLoader.RunForm(definition, CancellationToken.None, out var shown, sliced ? new DebugController { TimeSliceMs = -1 } : null);
            window = shown!;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        private void Failed(VBWindowContext context, Exception error) => errors.Add(error);

        public void Call(string name)
        {
            window.ExecuteSub(name);
            Dispatcher.UIThread.RunJobs();
        }

        public void Fresh()
        {
            Call(nameof(Fresh));
            window.Clipboard!.SetTextAsync("clp");
            Dispatcher.UIThread.RunJobs();
            printed.Clear();
        }

        public void Press(Key key, RawInputModifiers modifiers = RawInputModifiers.None, string? text = null)
        {
            window.KeyPress(key, modifiers, PhysicalKey.None, text);
            if (text is not null)
                window.KeyTextInput(text);
            window.KeyRelease(key, modifiers, PhysicalKey.None, text);
            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>What the control has now. Asked once after each key: it clears the log.</summary>
        public string State()
        {
            Call(nameof(State));
            errors.Should().BeEmpty();
            var state = printed.Single(line => line.StartsWith("S ", StringComparison.Ordinal))[2..];
            var clicks = printed.Count(line => line == "Click");
            printed.RemoveAll(line => !line.StartsWith("P ", StringComparison.Ordinal));
            if (!text)
                return state + new string('!', clicks);
            var clipboard = "";
            Dispatcher.UIThread.InvokeAsync(async () => clipboard = await window.Clipboard!.TryGetTextAsync() ?? "");
            Dispatcher.UIThread.RunJobs();
            return $"{state},{clipboard}";
        }

        public void Dispose()
        {
            VBDebugConsole.Output -= print;
            VBWindowContext.Faulted -= Failed;
            VBWindowContext.RunTimeError -= Failed;
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
