using System.Linq;
using Avalonia.Headless.XUnit;

namespace HexIDE.Runtime.Integration.Tests.Views;

public class AbsentContainerTests
{
    private static readonly string[] Types = ["MSWinsockLib.Winsock", "MSComDlg.CommonDialog", "MSComctlLib.ImageList", "VB.Timer"];
    private static readonly string[] Views = ["Control", "Object", "Variant", "CallByName"];
    private const string Hosts = """
        Begin VB.PictureBox Picture1
           Height = 600
           Width = 900
        End
        Begin VB.Frame Frame1
           Height = 1000
           Width = 1600
        End
        """;

    // #9427, VB6 SP6 native and p-code. Use a Variant operand so Set also reaches dispatch with a scalar.
    public static TheoryData<string, string, string, string> MissingMembers => new(
        from type in Types
        from view in Views
        from operation in Operations
        select (type, view, operation.Kind, operation.Value));

    private static readonly (string Kind, string Value)[] Operations =
    [
        ("Get", ""),
        ("Set", "1"), ("Set", "Form1"), ("Set", "Picture1"), ("Set", "\"text\""), ("Set", "Nothing"),
        ("Let", "1"), ("Let", "Form1"), ("Let", "Picture1"), ("Let", "\"text\""), ("Let", "Nothing"),
    ];

    [AvaloniaTheory]
    [MemberData(nameof(MissingMembers))]
    public void Missing_Container_raises_438(string type, string view, string kind, string value) =>
        Check(TryMember(type, view, kind, value), ">438");

    public static TheoryData<string, string, string> LabelMembers => new(
        from view in Views
        from operation in Operations
        select (view, operation.Kind, operation.Value));

    [AvaloniaTheory]
    [MemberData(nameof(LabelMembers))]
    public void A_Label_still_has_a_Container(string view, string kind, string value)
    {
        // HexIDE's existing answers for a control with a Container, including its CallByName argument checks.
        var expected = (view, kind, value) switch
        {
            (_, "Get", _) or (_, "Set", "Picture1" or "Form1") => 0,
            (_, "Set", "Nothing") => 425,
            ("CallByName", "Set", _) or ("CallByName", "Let", "Form1") => 13,
            (_, "Set", _) => 424,
            ("CallByName", "Let", "1" or "\"text\"") => 438,
            (_, "Let", "1") => 13,
            (_, "Let", "Form1") => 481,
            (_, "Let", "Nothing") => 91,
            _ => 5,
        };
        var owner = kind == "Set" && value == "Picture1" ? "Picture1" : "Form1";
        Check(TryMember("VB.Label", view, kind, value), $">{expected}", $">{owner}");
    }

    [AvaloniaTheory]
    [InlineData("c.Container = Operand()")]
    [InlineData("Set c.Container = Operand()")]
    [InlineData("CallByName c, \"Container\", VbLet, Operand()")]
    [InlineData("CallByName c, \"Container\", VbSet, Operand()")]
    public void The_operand_runs_before_the_missing_member_is_reported(string statement) => Check(Run($$"""
        Dim c As Control
        Set c = Subject
        On Error Resume Next
        {{statement}}
        Debug.Print ">" & Err.Number
        """, "Begin MSWinsockLib.Winsock Subject\nEnd", """
        Private Function Operand() As Variant
            Debug.Print ">operand"
            Set Operand = Nothing
        End Function
        """), ">operand", ">438");

    [AvaloniaFact]
    public void A_Controls_loop_moves_only_controls_with_a_Container() => Check(Run("""
        Dim c As Control, missing As Long, moved As Long
        On Error Resume Next
        For Each c In Me.Controls
            If Not c Is Frame1 Then
                Err.Clear
                Set c.Container = Frame1
                If Err.Number = 438 Then
                    missing = missing + 1
                ElseIf Err.Number = 0 Then
                    If c.Container Is Frame1 Then moved = moved + 1
                End If
            End If
        Next
        Debug.Print ">" & missing & " missing, " & moved & " moved"
        """, string.Join("\n", Types.Select((type, i) => $"Begin {type} Hidden{i}\nEnd"))
            + "\nBegin VB.Label Subject\nEnd"), ">4 missing, 2 moved");

    private static MDIChildRuntimeTests.Result TryMember(string type, string view, string kind, string value)
    {
        var bind = value is "Form1" or "Picture1" or "Nothing" ? "Set " : "";
        var operand = kind == "Set" ? "operand" : value;
        var statement = (view, kind) switch
        {
            ("CallByName", "Get") => "Set owner = CallByName(c, \"Container\", VbGet)",
            ("CallByName", _) => $"CallByName c, \"Container\", Vb{kind}, {operand}",
            (_, "Get") => "Set owner = c.Container",
            (_, "Set") => "Set c.Container = operand",
            _ => $"c.Container = {value}",
        };
        return Run($$"""
            Dim c As {{(view == "CallByName" ? "Object" : view)}}, owner As Object, operand As Variant
            Set c = Subject
            {{(kind == "Set" ? $"{bind}operand = {value}" : "")}}
            On Error Resume Next
            {{statement}}
            Debug.Print ">" & Err.Number
            {{(type == "VB.Label" ? $"Debug.Print \">\" & {(kind == "Get" ? "owner" : "c.Container")}.Name" : "")}}
            """, $"Begin {type} Subject\nEnd");
    }

    private static MDIChildRuntimeTests.Result Run(string code, string controls, string functions = "") =>
        MDIChildRuntimeTests.Run("Load Form1\nForm1.Probe", Hosts + "\n" + controls,
            ordinaryForm: true, form1Events: $"Public Sub Probe()\n{code}\nEnd Sub\n{functions}");

    private static void Check(MDIChildRuntimeTests.Result run, params string[] expected)
    {
        run.Errors.Should().BeEmpty();
        run.Log.Where(line => line.StartsWith('>')).Should().Equal(expected);
    }
}
