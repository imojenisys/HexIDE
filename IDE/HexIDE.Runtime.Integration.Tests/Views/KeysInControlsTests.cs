using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using HexIDE.Integration.Tests;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// What each key does in a TextBox, a ListBox, the three kinds of combo box, a CheckBox and a CommandButton, and what KeyDown, KeyPress and KeyUp see: every
/// line is VB6's own, from real keys (TestData/Keys/rows.txt). With KeyCode = 0 in KeyDown the control does nothing on the key, and with another code it does
/// that key's work (#9058). The oracle page is key-events-keydown-keypress-and-keyup.md.
/// </summary>
public class KeysInControlsTests
{
    private sealed class NullSink : IDeserializeErrorSink
    {
        public void LogError(string _) { }
    }

    private static readonly string[][] Rows = File.ReadAllLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "Keys", "rows.txt"))
        .Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split('\t'))
        // Windows sorts -dash among the d's, and other systems among the signs, so every index in these lists is another one there.
        .Where(row => OperatingSystem.IsWindows() || !(row[2].Contains("Sorted") && row[4].Contains("-dash"))).ToArray();

    // The second time the handlers give the thread back at every statement, as one in a real window does now and then.
    public static TheoryData<string, bool> Names()
    {
        var names = new TheoryData<string, bool>();
        foreach (var row in Rows)
        {
            names.Add(row[0], false);
            names.Add(row[0], true);
        }
        return names;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Names))]
    public void Each_key_does_what_it_does_in_VB6(string name, bool sliced)
    {
        var row = Rows.Single(r => r[0] == name);
        var (type, properties, state, load, own, form, keys, vb6) = (row[1], row[2], row[3], row[4], row[5].Replace(" ~ ", "\r\n"), row[6].Replace(" ~ ", "\r\n"), row[7], row[9]);
        var events = row[8].Split(' ');
        var change = row.Length > 10 ? row[10] : "";
        // What the row doesn't log isn't raised in the test's program either.
        string Handler(string ev, string arguments, string code) => $"Private Sub Box1_{ev}({arguments})\r\n{code}\r\nEnd Sub\r\n";
        string Say(string what) => $"Debug.Print {what} & \" [\" & Replace({state}, vbCrLf, \"/\") & \"]\"";
        const string Key = "KeyCode As Integer, Shift As Integer";
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 4500
               ClientWidth = 6000
               {(form == "" ? "" : "KeyPreview = -1")}
               Begin VB.{type} Box1
                  {(properties.Contains("Height=") ? "" : "Height = " + (type == "ListBox" || properties.Contains("Style=1") ? 1400 : properties.Contains("MultiLine") ? 900 : 315))}
                  Left = 120
                  TabIndex = 0
                  {string.Join("\r\n", properties.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')).Select(p => int.TryParse(p[1], out _) ? $"{p[0]} = {p[1]}" : $"{p[0]} = \"{p[1]}\""))}
                  Top = 120
                  {(properties.Contains("Width=") ? "" : "Width = 2500")}
               End
               {(own.Contains("other.") ? "Begin VB.TextBox other\r\nLeft = 3000\r\nTabIndex = 1\r\nTop = 2000\r\nEnd" : "")}
            End
            Attribute VB_Name = "Form1"
            Private i As Integer
            Private once As Boolean
            Private x As String

            """ + (form == "" ? "" : $"Private Sub Form_KeyDown({Key})\r\nDebug.Print \"form\" & KeyCode & \",\" & Shift\r\n{form}\r\nEnd Sub\r\n")
            + string.Concat(events.Select(ev => ev switch
            {
                "Release" => Handler("KeyUp", Key, "If KeyCode < 16 Or KeyCode > 18 Then " + Say("\"ku\" & KeyCode & \",\" & Shift")),
                // F9 stands for something the program does between two keys.
                "Code" => Handler("KeyDown", Key, "If KeyCode = 120 Then\r\n" + own + "\r\n" + Say("\"code\"") + "\r\nEnd If"),
                "KeyDown" => Handler(ev, Key, Say("\"kd\" & KeyCode & \",\" & Shift") + "\r\n" + own),
                "Change" => Handler(ev, "", Say("\"Change\"") + "\r\n" + change),
                "KeyPress" => Handler(ev, "KeyAscii As Integer", Say("\"kp\" & KeyAscii")),
                "KeyUp" => Handler(ev, Key, (events.Contains("KeyDown") ? "If KeyCode < 16 Or KeyCode > 18 Then " : "If KeyCode > 18 Then ") + Say("\"ku\" & KeyCode & \",\" & Shift")),
                _ => Handler(ev, "", Say($"\"{ev}\"")),
            }))
            + $"Private Sub Form_Load()\r\nMe.Show\r\nBox1.SetFocus\r\n{load}\r\nEnd Sub\r\n";
        var printed = Run(source, window =>
        {
            foreach (var step in keys.Split(' '))
            {
                var modifiers = (step.Contains("Shift+") ? RawInputModifiers.Shift : 0) | (step.Contains("Ctrl+") ? RawInputModifiers.Control : 0) | (step.Contains("Alt+") ? RawInputModifiers.Alt : 0);
                var (key, text) = KeyOf(int.Parse(step[(step.LastIndexOf('+') + 1)..]), modifiers == RawInputModifiers.Shift);
                if (modifiers.HasFlag(RawInputModifiers.Control) || modifiers.HasFlag(RawInputModifiers.Alt))
                    text = null;
                window.KeyPress(key, modifiers, PhysicalKey.None, text);
                if (text is not null)
                    window.KeyTextInput(text);
                window.KeyRelease(key, modifiers, PhysicalKey.None, text);
                Dispatcher.UIThread.RunJobs();
            }
        }, sliced);

        string.Join("\n", printed).Should().Be(vb6.Replace("~", "\n"), "of the keys {0}", keys);
    }

    private static (Key Key, string? Text) KeyOf(int code, bool shift) => code switch
    {
        >= 65 and <= 90 => (Key.A + (code - 65), ((char)(shift ? code : code + 32)).ToString()),
        >= 48 and <= 57 => (Key.D0 + (code - 48), ((char)code).ToString()),
        // The signs of a British keyboard, which VB6 had.
        186 => (Key.OemSemicolon, ";"),
        187 => (Key.OemPlus, "="),
        188 => (Key.OemComma, ","),
        189 => (Key.OemMinus, shift ? "_" : "-"),
        190 => (Key.OemPeriod, shift ? ">" : "."),
        191 => (Key.OemQuestion, "/"),
        192 => (Key.OemTilde, "'"),
        219 => (Key.OemOpenBrackets, "["),
        220 => (Key.OemPipe, "\\"),
        221 => (Key.OemCloseBrackets, "]"),
        222 => (Key.OemQuotes, "#"),
        223 => (Key.Oem8, "`"),
        32 => (Key.Space, " "),
        8 => (Key.Back, null),
        9 => (Key.Tab, null),
        13 => (Key.Enter, null),
        27 => (Key.Escape, null),
        115 => (Key.F4, null),
        120 => (Key.F9, null),
        45 => (Key.Insert, null),
        46 => (Key.Delete, null),
        _ => (Assert(HeldKey.KeyOf(new VBTextBox(), code)), null),
    };

    private static Key Assert(Key? key) => key ?? throw new InvalidOperationException("The rows have a key this test doesn't know.");

    private static List<string> Run(string source, Action<VBFormRuntime> input, bool sliced)
    {
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var form = new FormDeserializer().Deserialize(project, source.ReplaceLineEndings("\r\n"), new NullSink())!;
        project.AddForm(form);
        var printed = new List<string>();
        var errors = new List<Exception>();
        void OnFaulted(VBWindowContext _, Exception e) => errors.Add(e);
        void OnRunTimeError(VBWindowContext _, VBRunTimeException e) => errors.Add(e);
        void OnCompileError(VBWindowContext _, VBCompileErrorException e) => errors.Add(e);
        Action<string> print = printed.Add;
        VBDebugConsole.Output += print;
        VBWindowContext.Faulted += OnFaulted;
        VBWindowContext.RunTimeError += OnRunTimeError;
        VBWindowContext.CompileError += OnCompileError;
        VBFormRuntime? window = null;
        try
        {
            VBLoader.RunForm(form, CancellationToken.None, out window, sliced ? new DebugController { TimeSliceMs = -1 } : null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            input(window);
            errors.Should().BeEmpty();
            return printed;
        }
        finally
        {
            VBDebugConsole.Output -= print;
            VBWindowContext.Faulted -= OnFaulted;
            VBWindowContext.RunTimeError -= OnRunTimeError;
            VBWindowContext.CompileError -= OnCompileError;
            window?.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
