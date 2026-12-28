using System.IO;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code, #9117, #9118 and #9119. Run each statement in Form_Load with no Show,
// then on a fresh form after Show. The markers catch events from the file or after the statement.
public class ControlAssignmentEventTests
{
    private const string Controls = """
        Begin VB.PictureBox Picture1
           Width = 1575
           Height = 1215
        End
        Begin VB.Label Label1
           Caption = "lab"
           Width = 600
           Height = 255
        End
        Begin VB.Label lbl
           Index = 1
           Caption = "lab"
           Width = 600
           Height = 255
        End
        """;

    private const string Handlers = """
        Private Sub Picture1_Resize()
            Debug.Print ">resize"
        End Sub
        Private Sub Picture1_Change()
            Debug.Print ">picture"
        End Sub
        Private Sub Label1_Change()
            Debug.Print ">label"
        End Sub
        Private Sub lbl_Change(Index As Integer)
            Debug.Print ">index " & Index
        End Sub
        """;

    private static void Check(bool shown, string statement, string expected, string handlers = Handlers,
        string controls = Controls, string beforeLoad = "")
    {
        var probe = $"""
            Debug.Print ">before"
            {statement}
            Debug.Print ">next"
            """;
        var run = MDIChildRuntimeTests.Run(beforeLoad + (shown ? "Form1.Show\nForm1.Probe" : "Load Form1"),
            controls, ordinaryForm: true, form1Load: shown ? "" : probe, form1Events: handlers
                + (shown ? $"\nPublic Sub Probe()\n{probe}\nEnd Sub" : ""));
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should().Equal(
            (">before|" + expected + "|>next").Split('|', StringSplitOptions.RemoveEmptyEntries));
    }

    public static TheoryData<bool, string, string> Assignments()
    {
        var rows = new TheoryData<bool, string, string>();
        foreach (var shown in new[] { false, true })
        {
            void Row(string statement, string events = "") => rows.Add(shown, statement, events);

            // #9117
            Row("Picture1.Width = 3000", ">resize");
            Row("Picture1.Height = 300", ">resize");
            Row("Picture1.Width = 2000: Picture1.Height = 900", ">resize|>resize");
            Row("Picture1.Move 0, 0, 2000, 900", ">resize");
            Row("Picture1.Visible = False: Picture1.Width = 2000", ">resize");
            Row("Picture1.Align = 1", ">resize");
            Row("Picture1.BorderStyle = 0", ">resize");
            Row("Picture1.Appearance = 0", ">resize");
            Row("Picture1.Move 50, 50");
            Row("Picture1.Width = Picture1.Width");
            Row("Picture1.ScaleMode = 3");
            Row("Picture1.AutoSize = True");

            // #9119
            var bitmap = PictureThroughAFormTests.PictureFile("x24.bmp");
            Row($"Set Picture1.Picture = {bitmap}", ">picture");
            Row($"Picture1.Picture = {bitmap}", ">picture");
            Row($"Set Picture1.Picture = {bitmap}\nSet Picture1.Picture = Picture1.Picture", ">picture|>picture");
            Row("Set Picture1.Picture = Nothing", ">picture");
            Row($"Picture1.AutoSize = True\nSet Picture1.Picture = {bitmap}", ">resize|>picture");

            // #9118
            Row("Label1.Caption = \"x\"", ">label");
            Row("Label1 = \"x\"", ">label");
            Row("Label1.Caption = 5", ">label");
            Row("Label1.Caption = \"\"", ">label");
            Row("Label1.Caption = \"LAB\"", ">label");
            Row("Label1.Caption = \"lab\"");
            Row("Label1.Caption = \"x\": Label1.Caption = \"x\"", ">label");
            Row("With Label1\n.Caption = \"x\"\nEnd With", ">label");
            Row("CallByName Label1, \"Caption\", vbLet, \"x\"", ">label");
            Row("Dim c As Control\nFor Each c In Controls\nIf c.Name = \"Label1\" Then c.Caption = \"x\"\nNext", ">label");
            Row("lbl(1).Caption = \"x\"", ">index 1");
            Row("Label1.Tag = \"x\"");
            Row("Label1.AutoSize = True");
            Row("Label1.FontSize = 12");
            Row("Label1.Visible = False");
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(Assignments))]
    public void PictureBox_and_Label_events_run_inside_the_assignment(bool shown, string statement, string expected) =>
        Check(shown, statement, expected);

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void Handlers_can_assign_the_same_property_again(bool shown)
    {
        Check(shown, """
            Picture1.Width = 3000
            Set Picture1.Picture = Nothing
            Label1.Caption = "x"
            """, ">resize|>resize|>resized|>picture|>picture|>assigned|>label|>label|>changed", """
            Private Sub Picture1_Resize()
                Debug.Print ">resize"
                If Picture1.Width = 3000 Then
                    Picture1.Width = 2000
                    Debug.Print ">resized"
                End If
            End Sub
            Private Sub Picture1_Change()
                Debug.Print ">picture"
                If Picture1.Tag = "" Then
                    Picture1.Tag = "again"
                    Set Picture1.Picture = Nothing
                    Debug.Print ">assigned"
                End If
            End Sub
            Private Sub Label1_Change()
                Debug.Print ">label"
                If Label1.Caption = "x" Then
                    Label1.Caption = "y"
                    Debug.Print ">changed"
                End If
            End Sub
            """);
    }

    // #9119. A wildcard can match a single file without being an exact name.
    public static TheoryData<bool, string, string, string> FileNames()
    {
        var rows = new TheoryData<bool, string, string, string>();
        foreach (var shown in new[] { false, true })
        {
            rows.Add(shown, "\"a.txt\"", "", ">pattern|>double");
            rows.Add(shown, "File1.Path & \"\\a.txt\"", "", ">pattern|>double");
            rows.Add(shown, "\"*.txt\"", "", ">pattern");
            rows.Add(shown, "\"\"", "", "");
            rows.Add(shown, "File1.Path", "", "");
            rows.Add(shown, "\"*.txt\"", "PatternChange", ">pattern|>pattern|>double|>back");
            rows.Add(shown, "\"a.txt\"", "DblClick", ">pattern|>double|>pattern|>double|>back");
        }
        return rows;
    }

    [AvaloniaTheory]
    [MemberData(nameof(FileNames))]
    public void FileName_events_run_inside_the_assignment(bool shown, string value, string reenter, string expected)
    {
        var directory = Directory.CreateTempSubdirectory("hexide-filename-");
        try
        {
            File.WriteAllText(Path.Join(directory.FullName, "a.txt"), "");
            File.WriteAllText(Path.Join(directory.FullName, "b.frm"), "");
            const string again = """
                If File1.Pattern <> "b.frm" Then
                    File1.FileName = "b.frm"
                    Debug.Print ">back"
                End If
                """;
            Check(shown, "File1.FileName = " + value, expected, $$"""
                Private Sub File1_PathChange()
                    Debug.Print ">path"
                End Sub
                Private Sub File1_Click()
                    Debug.Print ">click"
                End Sub
                Private Sub File1_PatternChange()
                    Debug.Print ">pattern"
                    {{(reenter == "PatternChange" ? again : "")}}
                End Sub
                Private Sub File1_DblClick()
                    Debug.Print ">double"
                    {{(reenter == "DblClick" ? again : "")}}
                End Sub
                """, """
                Begin VB.FileListBox File1
                   Width = 2400
                   Height = 1500
                End
                """, $"ChDir {LoadPictureFileTests.Literal(directory.FullName)}\n");
        }
        finally { directory.Delete(recursive: true); }
    }
}
