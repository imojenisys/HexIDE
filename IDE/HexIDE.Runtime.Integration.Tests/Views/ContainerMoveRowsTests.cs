using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Headless.XUnit;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6, native and p-code alike, 2026-12-31: a-controls-container-set-at-run-time.md.
public class ContainerMoveRowsTests
{
    // Each step is the statement, what ran within it, and each box that stands elsewhere after it.
    [AvaloniaTheory]
    [InlineData("Tx",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A2.Container = P1 > A4_Resize A5_Resize | A2 0 300 7500 450 in P1, A4 0 300 600 5100, A5 7000 300 500 5100",
        "A2.Container = Form1 > A4_Resize A5_Resize | A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A3.Container = P1 > A4_Resize A5_Resize | A3 0 5400 7500 600 in P1, A4 0 750 600 5250, A5 7000 750 500 5250",
        "A3.Container = Form1 > A4_Resize A5_Resize | A3 0 5400 7500 600, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A4.Container = P1 > | A4 0 750 600 4650 in P1",
        "A4.Container = Form1 > | A4 0 750 600 4650")]
    [InlineData("Tx",
        "A5.Container = P1 > | A5 7000 750 500 4650 in P1",
        "A5.Container = Form1 > | A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A1.Container = P2 > A4_Resize A5_Resize | A1 0 0 500 20 in P2, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A4.Container = P2 > | A4 0 50 40 310 in P2",
        "A4.Container = Form1 > | A4 0 750 600 4650")]
    [InlineData("Tx",
        "A1.Container = Fr > A4_Resize A5_Resize | A1 0 0 7500 300 in Fr, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A2.Container = P1 > A4_Resize A5_Resize | A2 0 300 7500 450 in P1, A4 0 300 600 5100, A5 7000 300 500 5100",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A4 0 0 600 5400, A5 7000 0 500 5400",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A4 0 300 600 5100, A5 7000 300 500 5100",
        "A2.Container = Form1 > A4_Resize A5_Resize | A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A1.Container = A2 > A4_Resize A5_Resize | A1 0 0 7500 300 in A2, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A1.Container = A3 > A4_Resize A5_Resize | A1 0 0 7500 300 in A3, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A4.Container = A1 > | A4 0 750 600 4650 in A1",
        "A4.Container = Form1 > | A4 0 750 600 4650")]
    [InlineData("Tx",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Height = 500 > A1_Resize | A1 0 0 7500 500 in P1",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 500, A2 0 495 7500 450, A4 0 945 600 4455, A5 7000 945 500 4455")]
    [InlineData("Tx",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Left = 200 > error 387  |",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "P1.Width = 3000 > P1_Resize | P1 1000 1000 3000 1600",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("Tx",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "Width = Width + 600 > Form_Resize A2_Resize A3_Resize | A2 0 0 8100 450, A3 0 5400 8100 600, A5 7605 450 500 4950",
        "A1.Container = Form1 > A1_Resize A4_Resize A5_Resize | A1 0 0 8100 300, A2 0 300 8100 450, A4 0 750 600 4650, A5 7605 750 500 4650")]
    [InlineData("K1",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    [InlineData("A1",
        "A1.Container = P1 > A4_Resize A5_Resize | A1 0 0 7500 300 in P1, A2 0 0 7500 450, A4 0 450 600 4950, A5 7000 450 500 4950",
        "A1.Container = Form1 > A4_Resize A5_Resize | A1 0 0 7500 300, A2 0 300 7500 450, A4 0 750 600 4650, A5 7000 750 500 4650")]
    public void An_aligned_box_that_moves_makes_room(string focused, params string[] steps)
    {
        var places = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var box in "A1 0 0 7500 300, A2 0 300 7500 450, A3 0 5400 7500 600, A4 0 750 600 4650, A5 7000 750 500 4650, P1 1000 1000 2600 1600".Split(", "))
            places[box[..2]] = box;
        var lines = Run(focused, 0, steps);
        foreach (var (step, line) in steps.Zip(lines))
        {
            var (statement, events) = Parts(step);
            var changed = step[(step.LastIndexOf('|') + 1)..].Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var box in changed)
                places[box[..2]] = box;
            var fields = line.Split('|', StringSplitOptions.TrimEntries);
            fields[0].Should().Be(events, statement);
            fields[3].Should().Be(string.Join(", ", places.Values), statement);
        }
    }

    // Each step is the statement, what ran within it, what ran after it, and who has the focus then. In seven of the rows VB6 kept the focus in one run of two where
    // these say it goes to the container. They hold the answer it gave most often.
    [AvaloniaTheory]
    [InlineData("T1", 0, "T1.Container = P1 >  | T1_LostFocus P1_GotFocus | P1")]
    [InlineData("P1", 0, "P1.Container = P2 >  |  | P1", "P1.Container = Form1 >  | P1_LostFocus P2_GotFocus | P2")]
    [InlineData("T1", 0, "P1.Container = P2 >  |  | T1", "P1.Container = Form1 >  |  | T1")]
    [InlineData("T1", 0, "P1.Container = Fr >  |  | T1")]
    [InlineData("Tx", 0, "Tx.Container = P1: Tx.Container = Form1 >  | Tx_LostFocus P1_GotFocus | P1")]
    [InlineData("T1", 0, "T1.Container = Form1: T1.SetFocus >  | T1_LostFocus P1_GotFocus P1_LostFocus T1_GotFocus | T1")]
    [InlineData("Cm", 1, "Cm.Value = True > Cm_Click <moved in Click> |  | Cm")]
    [InlineData("Ty", 3, "Tx.SetFocus >  | Ty_LostFocus Tx_GotFocus <moved in GotFocus> | Tx")]
    [InlineData("Tx", 4, "Ty.SetFocus >  | Tx_LostFocus <moved in LostFocus> Ty_GotFocus | Ty")]
    [InlineData("K1", 0, "A1.Container = P1 > A4_Resize A5_Resize |  | K1", "A1.Container = Form1 > A4_Resize A5_Resize |  | K1")]
    [InlineData("A1", 0, "A1.Container = P1 > A4_Resize A5_Resize |  | A1", "A1.Container = Form1 > A4_Resize A5_Resize | A1_LostFocus P1_GotFocus | P1")]
    public void The_focus_stays_or_goes_as_in_VB6(string focused, int inHandler, params string[] steps)
    {
        foreach (var (step, line) in steps.Zip(Run(focused, inHandler, steps)))
            line.Split('|', StringSplitOptions.TrimEntries).Take(3).Should().Equal(
                step[(step.IndexOf(" > ", StringComparison.Ordinal) + 3)..].Split('|', StringSplitOptions.TrimEntries), step);
    }

    private static (string Statement, string Events) Parts(string step)
    {
        var arrow = step.IndexOf(" > ", StringComparison.Ordinal);
        var bar = step.IndexOf('|', arrow);
        return (step[..arrow], step[(arrow + 3)..bar].Trim());
    }

    private static string[] Run(string focused, int inHandler, string[] steps)
    {
        string[] boxes = ["A1", "A2", "A3", "A4", "A5", "P1"];
        var code = string.Join("\n", steps.Select(step => $"""
            Err.Clear
            Evs = ""
            {string.Join(": ", Parts(step).Statement.Split(": ").Select(one => one.Contains(".Container = ", StringComparison.Ordinal) ? "Set " + one : one))}
            If Err.Number Then Evs = "error " & Err.Number & Evs
            Evs = Trim(Evs) & " |"
            DoEvents
            DoEvents
            Debug.Print "> " & Evs & " | " & ActiveControl.Name & " | " & {string.Join(" & \", \" & ", boxes.Select(box => $"Place({box})"))}
            """));
        string[] focusable = ["Tx", "Ty", "T1", "Cm", "P1", "P2", "A1", "K1"];
        var run = MDIChildRuntimeTests.Run("Form1.Show\nForm1.Probe", Controls, ordinaryForm: true, clientWidth: 7500, clientHeight: 6000,
            form1Declarations: "Private Evs As String, W As Integer", form1Events: $$"""
            Private Function Place(c As Object) As String
                Place = c.Name & " " & Round(c.Left, 2) & " " & Round(c.Top, 2) & " " & Round(c.Width, 2) & " " & Round(c.Height, 2)
                If Not c.Container Is Me Then Place = Place & " in " & c.Container.Name
            End Function
            Public Sub Probe()
                DoEvents
                {{focused}}.SetFocus
                DoEvents
                W = {{inHandler}}
                On Error Resume Next
            {{code}}
            End Sub
            Private Sub Cm_Click()
                Evs = Evs & " Cm_Click"
                If W = 1 Then W = 0: Set Cm.Container = P1: Evs = Evs & " <moved in Click>"
            End Sub
            {{string.Join("\n", focusable.Select(name => $"""
            Private Sub {name}_GotFocus()
                Evs = Evs & " {name}_GotFocus"
                {(name == "Tx" ? "If W = 3 Then W = 0: Set Tx.Container = P2: Evs = Evs & \" <moved in GotFocus>\"" : "")}
            End Sub
            Private Sub {name}_LostFocus()
                Evs = Evs & " {name}_LostFocus"
                {(name == "Tx" ? "If W = 4 Then W = 0: Set Tx.Container = P1: Evs = Evs & \" <moved in LostFocus>\"" : "")}
            End Sub
            """))}}
            {{string.Join("\n", boxes.Append("P2").Select(name => $"""
            Private Sub {name}_Resize()
                Evs = Evs & " {name}_Resize"
            End Sub
            """))}}
            """, form1Resize: "Evs = Evs & \" Form_Resize\"");
        run.Errors.Should().BeEmpty();
        return [.. run.Log.Where(line => line.StartsWith("> ", StringComparison.Ordinal)).Select(line => line[2..])];
    }

    private const string Controls = """
        Begin VB.PictureBox A1
           Align = 1
           Height = 300
           Left = 0
           TabIndex = 0
           Top = 0
           Width = 7500
           Begin VB.TextBox K1
              Height = 300
              Left = 100
              TabIndex = 20
              Text = "K1"
              Top = 0
              Width = 900
           End
        End
        Begin VB.PictureBox A2
           Align = 1
           Height = 450
           Left = 0
           TabIndex = 1
           Top = 300
           Width = 7500
        End
        Begin VB.PictureBox A3
           Align = 2
           Height = 600
           Left = 0
           TabIndex = 2
           Top = 5400
           Width = 7500
        End
        Begin VB.PictureBox A4
           Align = 3
           Height = 4650
           Left = 0
           TabIndex = 3
           Top = 750
           Width = 600
        End
        Begin VB.PictureBox A5
           Align = 4
           Height = 4650
           Left = 7000
           TabIndex = 4
           Top = 750
           Width = 500
        End
        Begin VB.PictureBox P1
           Height = 1600
           Left = 1000
           TabIndex = 6
           Top = 1000
           Width = 2600
           Begin VB.CommandButton In1
              Caption = "In1"
              Height = 300
              Left = 100
              TabIndex = 7
              Top = 100
              Width = 900
           End
           Begin VB.TextBox T1
              Height = 300
              Left = 100
              TabIndex = 8
              Text = "T1"
              Top = 600
              Width = 900
           End
        End
        Begin VB.PictureBox P2
           Height = 1600
           Left = 4000
           ScaleMode = 3
           TabIndex = 9
           Top = 1000
           Width = 2400
        End
        Begin VB.Frame Fr
           Caption = "Fr"
           Height = 1400
           Left = 1000
           TabIndex = 10
           Top = 3000
           Width = 2600
           Begin VB.TextBox T2
              Height = 300
              Left = 200
              TabIndex = 11
              Text = "T2"
              Top = 400
              Width = 900
           End
        End
        Begin VB.TextBox Tx
           Height = 300
           Left = 4000
           TabIndex = 12
           Text = "Tx"
           Top = 3000
           Width = 900
        End
        Begin VB.TextBox Ty
           Height = 300
           Left = 4000
           TabIndex = 13
           Text = "Ty"
           Top = 3500
           Width = 900
        End
        Begin VB.CommandButton Cm
           Caption = "Cm"
           Height = 300
           Left = 4000
           TabIndex = 14
           Top = 4000
           Width = 900
        End
        Begin VB.Label Lb
           Caption = "Lb"
           Height = 300
           Left = 5200
           TabIndex = 15
           Top = 3000
           Width = 900
        End
        """;
}
