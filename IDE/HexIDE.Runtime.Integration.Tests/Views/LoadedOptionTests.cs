using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Runtime.Integration.Tests.Views;

/// <summary>
/// An option button that <c>Load</c> adds takes the first one's Value as if the program had assigned it, without a Click: the selection goes along to the new one (#9445).
/// TestData/LoadedOptions/vb6.txt is what VB6 SP6 says, the same natively and in p-code, on a form, in a Frame and in a PictureBox, in Form_Load and after Show. A letter is a step:
/// L1 loads Opt(1), V shows them all, T1 and F1 set Value, S0 clears TabStop, D0 disables, C1 changes the caption, U1 unloads. Then the form is shown and Opt(0) selected.
/// In brackets each has its index, * where it's selected, and s or - for its TabStop.
/// </summary>
public class LoadedOptionTests
{
    private sealed class NullSink : IDeserializeErrorSink { public void LogError(string _) { } }

    public static TheoryData<string, bool> Places => new() { { "", false }, { "", true }, { "Frame", false }, { "Frame", true }, { "PictureBox", false }, { "PictureBox", true } };

    [AvaloniaTheory]
    [MemberData(nameof(Places))]
    public async Task Loading_an_option_says_what_VB6_says(string container, bool afterShow)
    {
        var expected = File.ReadAllText(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "LoadedOptions", "vb6.txt")).ReplaceLineEndings("\n").TrimEnd('\n');
        var programs = expected.Split('\n').Where(line => line[0] != ' ').Select(line => line.Split(" | ")).ToArray();
        programs.Should().HaveCount(36);

        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        project.AddForm(Form(project, "On_", container, selected: true));
        project.AddForm(Form(project, "Off_", container, selected: false));
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode($"""
            Public Acts As String, Kind As String, Late As Boolean
            Sub Says(ByVal What As String)
                Debug.Print What
            End Sub
            Sub One(F As Object)
                F.Show: DoEvents
                If Late Then F.DoIt
                F.After
                Unload F
            End Sub
            Sub Main()
                Late = {afterShow}
            {string.Concat(programs.Select(p => $"    Kind = \"{p[0]}\": Acts = \"{p[1]}\": One New {(p[0].EndsWith("not selected") ? "Off_" : "On_")}\n"))}
            End Sub
            """);
        project.AddModule(module);
        var printed = new List<string>();
        Action<string> print = printed.Add;
        VBDebugConsole.Output += print;
        try
        {
            await VBLoader.RunSubMain(new VBProgram(project, new VBWindowContext(new StandaloneStandardLib(new Window(), "")), null, VBLoader.OpenWindow), TestContext.Current.CancellationToken);
        }
        finally { VBDebugConsole.Output -= print; }

        string.Join("\n", printed).Should().Be(expected);
    }

    // Written by hand, or by another tool: VB6's own designer saves one at most. The later one in the file is selected.
    [AvaloniaFact]
    public async Task Of_two_that_are_saved_as_selected_the_later_one_is()
    {
        var printed = await ContainerRuntimeHarness.RunSubMain("""
            VERSION 5.00
            Begin VB.Form Form1
               Begin VB.OptionButton OptA
                  TabIndex        =   0
                  Value           =   -1  'True
               End
               Begin VB.OptionButton OptB
                  TabIndex        =   1
                  Value           =   -1  'True
               End
               Begin VB.OptionButton OptC
                  TabIndex        =   2
               End
            End
            Attribute VB_Name = "Form1"
            """, """
            Sub Main()
                Load Form1
                Debug.Print CStr(Form1.OptA.Value & Form1.OptB.Value & Form1.OptC.Value)
                Form1.Show: DoEvents
                Debug.Print CStr(Form1.OptA.Value & Form1.OptB.Value & Form1.OptC.Value)
                Unload Form1
            End Sub
            """);
        printed.Select(value => value.Value).Should().Equal("FalseTrueFalse", "FalseTrueFalse");
    }

    // VB6 SP6, 2027-01-01 (#8226). What a form file says about the others, and a TabStop of 0 at the selected one itself, doesn't count beside a selected one.
    [AvaloniaTheory]
    [InlineData("", "Value = 0", "", "True True True")]
    [InlineData("", "TabStop = 0", "", "True False True")]
    [InlineData("Value = -1", "", "", "True False False")]
    [InlineData("Value = -1", "TabStop = -1", "TabStop = 0", "True False False")]
    [InlineData("Value = -1\nTabStop = 0", "", "", "True False False")]
    [InlineData("Value = -1", "Value = -1", "", "False True False")]
    public async Task What_a_form_file_says_about_stops(string a, string b, string c, string stops)
    {
        var option = (string name, string lines) => $"Begin VB.OptionButton {name}\n{lines}\nEnd\n".Replace("\n\n", "\n");
        var printed = await ContainerRuntimeHarness.RunSubMain("VERSION 5.00\nBegin VB.Form Form1\n" + option("A", a) + option("B", b) + option("C", c) + "End\nAttribute VB_Name = \"Form1\"\n", """
            Sub Main()
                Dim Late As Object
                Load Form1
                Debug.Print Form1.A.TabStop & " " & Form1.B.TabStop & " " & Form1.C.TabStop
                Set Late = Form1.Controls.Add("VB.OptionButton", "Late")
                Debug.Print Late.TabStop & " " & Form1.A.TabStop & " " & Form1.B.TabStop & " " & Form1.C.TabStop
                Unload Form1
            End Sub
            """);
        // One that the program adds has a stop, even beside a selected one.
        printed.Select(value => value.Value).Should().Equal(stops, "True " + stops);
    }

    public static TheoryData<string> Stops => new(File.ReadLines(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Integration.Tests", "TestData", "LoadedOptions", "stops.txt")));

    /// <summary>
    /// Who has a TabStop after a program set Visible or Enabled, and where the Tab key goes then (#8226). Each row of stops.txt is VB6's log of one program, with real keys: the form,
    /// its steps, the state after each, the way that Tab takes from the text box back to it, the Clicks on it, and the state after. h and v set Visible to False and True, d and e
    /// Enabled, l is Load alone, L shows it as well, A is Controls.Add, R Controls.Remove, t selects that one, M moves it into the Frame, B back, p Top, c Caption, r Refresh, x ZOrder, i TabIndex to what it is,
    /// j another one, k BackColor, and H hides and shows the form.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(Stops))]
    public void Visible_and_Enabled_give_and_take_a_TabStop_as_in_VB6(string row)
    {
        var parts = row.Split(" | ");
        var option = (int index, string extra) => $"""
               Begin VB.OptionButton Opt
                  Height          =   250
                  Left            =   100
                  TabIndex        =   {index + 1}
                  Top             =   {500 + 300 * index}
                  Width           =   1200
                  Index           =   {index}
            {extra}   End

            """;
        var three = parts[0] == "F11";
        var beforeShow = parts[2] == "before Show";
        var source = $"""
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight    =   6000
               ClientWidth     =   9000
               Begin VB.TextBox T1
                  Height          =   300
                  Left            =   100
                  TabIndex        =   0
                  Top             =   100
                  Width           =   900
               End
            {option(0, parts[0] == "F1" ? "      Value           =   -1  'True\n" : "")}{(three ? option(1, "") + option(2, "") : "")}   Begin VB.CommandButton Cmd
                  Height          =   300
                  Left            =   100
                  TabIndex        =   {(three ? 4 : 2)}
                  Top             =   2600
                  Width           =   900
               End
            {(three ? "" : """
               Begin VB.Frame Fr
                  Height          =   1500
                  Left            =   1600
                  TabIndex        =   3
                  Top             =   500
                  Width           =   2000
                  Begin VB.OptionButton Fo
                     Height          =   250
                     Left            =   100
                     TabIndex        =   4
                     Top             =   300
                     Width           =   1200
                     Value           =   -1  'True
                  End
               End

            """)}End
            Attribute VB_Name = "Form1"
            Option Explicit
            Dim Clicks As String
            Private Sub Opt_Click(Index As Integer)
                Clicks = Clicks & " Opt(" & Index & ").Click"
            End Sub
            Private Function Named(ByVal o As Object) As String
                Named = o.Name
                If Named = "Opt" Then Named = "Opt(" & o.Index & ")"
            End Function
            Private Function State() As String
                Dim o As Object
                For Each o In Controls
                    If TypeOf o Is OptionButton Then State = State & " " & Named(o) & IIf(o.Value, "*", "") & "=" & IIf(o.TabStop, "stop", "-") & "@" & o.TabIndex
                Next
            End Function
            Public Sub Steps()
                Dim a, n As Integer, All As String, o As Object
                All = "loaded" & State
                For Each a In Split("{parts[1]}", " ")
                    n = Val(Mid(a, 2, 1))
                    Select Case Left(a, 1)
                        Case "M": Set Opt(n).Container = Fr: Opt(n).Move 100, 700
                        Case "B": Set Opt(n).Container = Me
                        Case "l": Load Opt(n)
                        Case "L": Load Opt(n): Opt(n).Top = 500 + 300 * n: Opt(n).Visible = True
                        Case "A": Set o = Controls.Add("VB.OptionButton", "X" & n): o.Move 100, 1700 + 300 * n, 1200, 250: o.Visible = True
                        Case "R": Controls.Remove "X" & n
                        Case "t": Controls("X" & n).Value = True
                        Case "j": Opt(n).TabIndex = Val(Mid(a, 3))
                        Case "U": Unload Opt(n)
                        Case "T": Opt(n).Value = True
                        Case "F": Opt(n).Value = False
                        Case "S": Opt(n).TabStop = (Mid(a, 3) = "+")
                        Case "v": Opt(n).Visible = True
                        Case "h": Opt(n).Visible = False
                        Case "e": Opt(n).Enabled = True
                        Case "d": Opt(n).Enabled = False
                        Case "p": Opt(n).Top = Opt(n).Top + 15
                        Case "c": Opt(n).Caption = "other"
                        Case "r": Opt(n).Refresh
                        Case "x": Opt(n).ZOrder
                        Case "i": Opt(n).TabIndex = Opt(n).TabIndex
                        Case "k": Opt(n).BackColor = vbRed
                        Case "H": Me.Hide: Me.Show
                    End Select
                    All = All & "; " & a & ":" & State
                Next
                Debug.Print All
                Clicks = ""
            End Sub
            Private Sub Form_Load()
                {(beforeShow ? "Steps" : "")}
            End Sub
            Public Sub Where()
                Debug.Print Named(ActiveControl)
            End Sub
            Public Sub After()
                Debug.Print IIf(Clicks = "", "-", Trim(Clicks)) & " |" & State
            End Sub
            """;
        using var run = OptionTabStopTests.Start(source);
        if (!beforeShow) run.Call("Steps");
        run.SetFocus("T1");
        var way = new List<string> { "T1" };
        do
        {
            run.Tab();
            run.Call("Where");
            way.Add(run.Printed[^1].Trim());
        }
        while (way[^1] != "T1" && way.Count < 9);
        run.Call("After");
        run.Errors.Should().BeEmpty();
        string.Join(" | ", parts[0], parts[1], parts[2], run.Printed[0].Trim(), "Tab: " + string.Join(" > ", way), run.Printed[^1].Trim()).Should().Be(row);
    }

    private static FormDefinition Form(ProjectDefinition project, string name, string container, bool selected)
    {
        var option = $"""
            Begin VB.OptionButton Opt
               Height          =   250
               Left            =   100
               TabIndex        =   2
               Top             =   300
               Width           =   1200
               Index           =   0
            {(selected ? "   Value           =   -1  'True" : "   Caption         =   \"Opt0\"")}
            End
            """;
        if (container.Length > 0)
            option = $"""
                Begin VB.{container} Box
                   Height          =   2600
                   Left            =   1500
                   TabIndex        =   1
                   Top             =   300
                   Width           =   2500
                {option}
                End
                """;
        return new FormDeserializer().Deserialize(project, $"""
            VERSION 5.00
            Begin VB.Form {name}
               ClientHeight    =   6000
               ClientLeft      =   60
               ClientTop       =   345
               ClientWidth     =   9000
               Begin VB.TextBox Text1
                  Height          =   300
                  Left            =   100
                  TabIndex        =   0
                  Top             =   100
                  Width           =   900
               End
            {option}
            End
            Attribute VB_Name = "{name}"
            Attribute VB_Creatable = False
            Attribute VB_PredeclaredId = True
            Option Explicit
            Dim Ev As String
            Private Sub Opt_Click(Index As Integer)
                Ev = Ev & " Click" & Index & St(False)
            End Sub
            Private Function St(Optional ByVal Full As Boolean = True) As String
                Dim o As Object
                For Each o In Opt
                    St = St & o.Index & IIf(o.Value, "*", "") & IIf(Full, IIf(o.TabStop, "s", "-"), "") & " "
                Next
                St = "[" & RTrim(St) & "]"
            End Function
            Public Sub DoIt()
                Dim a, n As Integer
                On Error Resume Next
                Says Kind & " | " & Acts & " | before " & St
                For Each a In Split(Acts, " ")
                    n = Val(Mid(a, 2)): Ev = ""
                    Select Case Left(a, 1)
                        Case "L": Load Opt(n)
                        Case "V": For n = 1 To Opt.UBound: Opt(n).Top = 300 + 400 * n: Opt(n).Visible = True: Next
                        Case "T": Opt(n).Value = True
                        Case "F": Opt(n).Value = False
                        Case "S": Opt(n).TabStop = False
                        Case "D": Opt(n).Enabled = False
                        Case "C": Opt(n).Caption = "other"
                        Case "U": Unload Opt(n)
                    End Select
                    If Err.Number Then Ev = Ev & " error " & Err.Number: Err.Clear
                    Says "    " & a & " " & St & Ev
                Next
                Ev = ""
            End Sub
            Private Sub Form_Load()
                If Not Late Then DoIt
            End Sub
            Public Sub After()
                Dim i As Integer, s As String
                On Error Resume Next
                For i = 0 To Opt.UBound: Opt(i).Visible = True: Opt(i).Top = 300 + 400 * i: Next
                DoEvents
                s = St & Ev
                Ev = "": Opt(0).Value = True: s = s & " | T0 " & St & Ev
                Says "    shown " & s
            End Sub
            """.ReplaceLineEndings("\r\n"), new NullSink())!;
    }
}
