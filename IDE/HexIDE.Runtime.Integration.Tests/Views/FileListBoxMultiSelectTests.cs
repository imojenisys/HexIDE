using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.VisualTree;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Views;

// #164, the 31 December VB6 SP6 MultiSelect probe, native and p-code.
public sealed class FileListBoxMultiSelectTests : IDisposable
{
    private static readonly string[] Names =
        ["ant.txt", "bear.txt", "cat.txt", "dog.txt", "eel.txt", "fox.txt", "goat.txt", "hare.txt"];

    private readonly string root = Directory.CreateTempSubdirectory("hexide-file-multiselect-").FullName;
    private string Other => Path.Combine(root, "other");

    public FileListBoxMultiSelectTests()
    {
        foreach (var name in Names)
            File.WriteAllText(Path.Combine(root, name), "");
        Directory.CreateDirectory(Other);
        File.WriteAllText(Path.Combine(Other, "zebra.txt"), "");
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    private OptionTabStopTests.Run Start(int mode, string statements = "", bool preselect = false)
    {
        static string Events(string name, bool files) => string.Join("\n", new[]
        {
            ("Click", ""), ("DblClick", ""), ("KeyDown", "KeyCode As Integer, Shift As Integer"),
            ("KeyPress", "KeyAscii As Integer"), ("KeyUp", "KeyCode As Integer, Shift As Integer"),
            ("MouseDown", "Button As Integer, Shift As Integer, X As Single, Y As Single"),
            ("MouseUp", "Button As Integer, Shift As Integer, X As Single, Y As Single"),
        }.Concat(files ? [("PathChange", ""), ("PatternChange", "")] : []).Select(e => $"""
            Private Sub {name}_{e.Item1}({e.Item2})
                If Recording Then Report "{e.Item1}", {name}, {files}
            End Sub
            """));

        return OptionTabStopTests.Start($$"""
            VERSION 5.00
            Begin VB.Form Form1
                ClientWidth = 6900
                ClientHeight = 3300
                Begin VB.ListBox List1
                    Left = 120
                    Top = 120
                    Width = 3000
                    Height = 2700
                    TabIndex = 0
                    MultiSelect = {{mode}}
                End
                Begin VB.FileListBox File1
                    Left = 3330
                    Top = 120
                    Width = 3000
                    Height = 2700
                    TabIndex = 1
                    MultiSelect = {{mode}}
                End
            End
            Attribute VB_Name = "Form1"
            Private Recording As Boolean
            Private Sub Form_Load()
                File1.Path = "{{root}}"
                {{string.Join("\n", Names.Select(name => $"""List1.AddItem "{name}" """))}}
                {{(preselect ? "File1.Selected(4) = True" : "")}}
                Recording = True
                {{statements}}
            End Sub
            Private Sub Report(label As String, box As Object, files As Boolean)
                Dim name As String, bits As String, i As Integer
                If files Then
                    name = box.FileName
                Else
                    name = box.Text
                End If
                For i = 0 To box.ListCount - 1
                    If box.Selected(i) Then
                        bits = bits & "1"
                    Else
                        bits = bits & "0"
                    End If
                Next
                Debug.Print label & "|" & box.ListIndex & "|" & name & "|" & bits
            End Sub
            Public Sub ReadList()
                Report "after", List1, False
            End Sub
            Public Sub ReadFiles()
                Report "after", File1, True
            End Sub
            {{Events("List1", false)}}
            {{Events("File1", true)}}
            """);
    }

    public static IEnumerable<object[]> Assignments()
    {
        foreach (var mode in new[] { 1, 2 })
        {
            foreach (var row in new (string Statement, bool Preselect, int Error, string Pattern, string State, string[] Events)[]
            {
                ("File1.ListIndex = 0", false, 381, "*.*", "0|ant.txt|00000000", []),
                ("File1.ListIndex = 4", false, 381, "*.*", "0|ant.txt|00000000", []),
                ("File1.ListIndex = -1", true, 0, "*.*", "4|eel.txt|00001000", ["Click|4|eel.txt|00001000"]),
                ("x = o.SelCount", true, 438, "*.*", "4|eel.txt|00001000", []),
                ("x = o.Text", true, 438, "*.*", "4|eel.txt|00001000", []),
                ("File1.MultiSelect = 0", true, 382, "*.*", "4|eel.txt|00001000", []),
                ("File1.Selected(8) = True", true, 381, "*.*", "4|eel.txt|00001000", []),
                ("File1.Pattern = File1.Pattern", true, 0, "*.*", "4|eel.txt|00001000", []),
                ("""File1.Pattern = "d*.*" """, true, 0, "d*.*", "0|dog.txt|0", ["PatternChange|0|dog.txt|0"]),
                ("""File1.Path = "{other}" """, false, 0, "*.*", "0|zebra.txt|0", ["PathChange|0|zebra.txt|0"]),
                ("""File1.FileName = "dog.txt" """, false, 0, "dog.txt", "0|dog.txt|0", ["PatternChange|0|dog.txt|0", "DblClick|0|dog.txt|0"]),
                ("""File1.FileName = "missing.txt" """, true, 53, "*.*", "4|eel.txt|00001000", []),
                ("File1.Refresh", true, 0, "*.*", "0|ant.txt|00000000", []),
            })
                yield return [mode, row.Statement, row.Preselect, row.Error, row.Pattern, row.State, row.Events];
        }
    }

    [AvaloniaTheory]
    [MemberData(nameof(Assignments))]
    public void FileListBox_assignments_keep_the_measured_focus_selection_and_event_order(
        int mode, string statement, bool preselect, int error, string pattern, string state, string[] events)
    {
        using var run = Start(mode, $$"""
            Dim o As Object, x
            Set o = File1
            On Error Resume Next
            {{statement.Replace("{other}", Other, StringComparison.Ordinal)}}
            Debug.Print "error|" & Err.Number & "|" & File1.Pattern
            ReadFiles
            """, preselect);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal([.. events, $"error|{error}|{pattern}", $"after|{state}"]);
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public void Pointer_and_keyboard_steps_match_a_ListBox_with_the_same_names(int mode)
    {
        using var run = Start(mode);
        run.Errors.Should().BeEmpty();
        var lists = run.Window.GetVisualDescendants().OfType<VBListBox>().ToArray();
        var regular = lists.Single(list => list is not VBFileListBox);
        var files = lists.OfType<VBFileListBox>().Single();
        var command = (RawInputModifiers)Application.Current!.PlatformSettings!.HotkeyConfiguration.CommandModifiers;
        var shift = RawInputModifiers.Shift;
        var step = 0;

        Point Row(VBListBox list, int index)
        {
            var item = list.ContainerFromIndex(index)!;
            return item.TranslatePoint(new Point(16 + 22 * (step % 6), item.Bounds.Height / 2), run.Window)!.Value;
        }

        void Click(Point point, RawInputModifiers modifiers)
        {
            run.Window.MouseDown(point, MouseButton.Left, modifiers);
            run.Window.MouseUp(point, MouseButton.Left, modifiers);
        }

        void Compare(string description, Action<VBListBox> action)
        {
            step++;
            string[] Apply(VBListBox list, string read)
            {
                list.Focus();
                OptionTabStopTests.Pump();
                run.Printed.Clear();
                action(list);
                OptionTabStopTests.Pump();
                run.Call(read);
                run.Errors.Should().BeEmpty("step {0}, {1}", step, description);
                return run.Printed.ToArray();
            }

            var expected = Apply(regular, "ReadList");
            Apply(files, "ReadFiles").Should().Equal(expected, "step {0}, {1}", step, description);
        }

        Compare("click", list => Click(Row(list, 1), 0));
        Compare("another click", list => Click(Row(list, 3), 0));
        Compare("Shift click", list => Click(Row(list, 5), shift));
        Compare("Ctrl click", list => Click(Row(list, 2), command));
        Compare("Ctrl+Shift click", list => Click(Row(list, 4), command | shift));
        Compare("double click", list =>
        {
            var point = Row(list, 3);
            Click(point, 0);
            Click(point, 0);
        });
        Compare("drag", list =>
        {
            var start = Row(list, 1);
            var end = Row(list, 5);
            run.Window.MouseDown(start, MouseButton.Left);
            run.Window.MouseMove(end, RawInputModifiers.LeftMouseButton);
            run.Window.MouseUp(end, MouseButton.Left);
        });
        Compare("click below the last item", list =>
            Click(list.TranslatePoint(new Point(16, list.Bounds.Height - 16), run.Window)!.Value, 0));

        foreach (var key in new[] { PhysicalKey.ArrowUp, PhysicalKey.ArrowDown, PhysicalKey.ArrowLeft, PhysicalKey.ArrowRight,
                     PhysicalKey.Home, PhysicalKey.End, PhysicalKey.PageDown, PhysicalKey.Space })
            foreach (var modifiers in new[] { RawInputModifiers.None, shift, command })
                Compare($"{modifiers} {key}", _ => run.Press(key, modifiers));
        foreach (var (key, modifiers) in new[] { (PhysicalKey.C, RawInputModifiers.None), (PhysicalKey.E, shift), (PhysicalKey.B, command) })
            Compare($"{modifiers} {key}", _ => run.Press(key, modifiers));
    }

    // With one choice, Selected is a ListBox's in every row.
    [AvaloniaTheory]
    [InlineData("{0}.Selected(2) = True")]
    [InlineData("{0}.Selected(2) = True: {0}.Selected(5) = True")]
    [InlineData("{0}.Selected(2) = True: {0}.Selected(2) = False")]
    [InlineData("{0}.Selected(2) = True: {0}.Selected(4) = False")]
    [InlineData("{0}.Selected(8) = True")]
    [InlineData("{0}.Selected(-1) = True")]
    [InlineData("Debug.Print {0}.Selected(8)")]
    [InlineData("{0}.ListIndex = 3: Debug.Print {0}.Selected(3), {0}.Selected(2)")]
    public void Selected_with_one_choice_is_a_ListBoxs(string statement)
    {
        string[] Lines(string list, string files)
        {
            using var run = Start(0, $"""
                On Error Resume Next
                {string.Format(statement, list)}
                Debug.Print Err.Number
                Report "after", {list}, {files}
                """);
            run.Errors.Should().BeEmpty();
            return [.. run.Printed];
        }

        Lines("File1", "True").Should().Equal(Lines("List1", "False"));
    }

    // A list without any file has its focus on 0, and never on -1.
    [AvaloniaTheory]
    [InlineData(1, "", "0||", 0)]
    [InlineData(2, "", "0||", 0)]
    [InlineData(1, "File1.ListIndex = 0", "0||", 0)]
    [InlineData(1, "File1.ListIndex = 1", "0||", 381)]
    [InlineData(1, "File1.Refresh", "0||", 0)]
    [InlineData(1, "File1.Selected(0) = True", "0||", 381)]
    [InlineData(1, "File1.Pattern = \"*.*\"", "0|ant.txt|00000000", 0, "PatternChange|0|ant.txt|00000000")]
    [InlineData(1, "File1.ListIndex = -1", "0||", 0, "Click|0||")]
    [InlineData(0, "", "-1||", 0)]
    public void An_empty_list(int mode, string statement, string state, int error, params string[] events)
    {
        using var run = Start(mode, $"""
            Recording = False
            File1.Pattern = "*.none"
            Recording = True
            On Error Resume Next
            {statement}
            Debug.Print "error|" & Err.Number
            ReadFiles
            """);

        run.Errors.Should().BeEmpty();
        run.Printed.Should().Equal([.. events, $"error|{error}", $"after|{state}"]);
    }
}
