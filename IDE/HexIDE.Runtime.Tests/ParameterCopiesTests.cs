using System.IO;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// Which variables a ByRef parameter shares, and which it has a copy of: the variable is cleared or set anew while the procedure runs, and the parameter too (#7865). VB6 SP6,
/// native and p-code alike (2026-12-26): implements-and-interface-typed-variables.md.
/// </summary>
public class ParameterCopiesTests : BaseVBTestFixture
{
    // The variables, with an object for each and another one.
    private static readonly Dictionary<string, (string First, string Other)> Variables = new()
    {
        ["c"] = ("New Class1", "New Class1"), ["i"] = ("New Class1", "New Class1"), ["o"] = ("New Class1", "New Class2"), ["v"] = ("New Class1", "New Class2"),
        ["cl"] = ("New Collection", "New Collection"), ["nw"] = ("New Class1", "New Class1"), ["a(1)"] = ("New Class1", "New Class1"), ["ao(1)"] = ("New Class1", "New Class2"),
        ["av(1)"] = ("New Class1", "New Class2"), ["t.c"] = ("New Class1", "New Class1"), ["t.o"] = ("New Class1", "New Class2"), ["d(1)"] = ("New Class1", "New Class1"),
    };

    private static readonly Dictionary<string, string> Parameters = new() { ["V"] = "p", ["W"] = "p As Variant", ["O"] = "p As Object", ["X"] = "Optional p", ["B"] = "ByVal p" };

    private static string Body(string what, string kind, string variable, string other) => what switch
    {
        "Gone" => $"On Error Resume Next\nSet {variable} = Nothing\nTraceValue \"in \" & TypeName(p) & \" \" & TypeName({variable}): TraceValue \"e\" & Err.Number: Err.Clear",
        "Anew" => $"On Error Resume Next\nSet {variable} = {other}\nTraceValue \"in \" & (p Is {variable}): TraceValue \"e\" & Err.Number: Err.Clear",
        "Mine" => $"On Error Resume Next\nSet p = Nothing\nTraceValue \"in \" & TypeName(p) & \" \" & TypeName({variable}): TraceValue \"e\" & Err.Number: Err.Clear",
        "Late" => $"On Error Resume Next\nSet p = {other}\nTraceValue \"in \" & (p Is {variable}): TraceValue \"e\" & Err.Number: Err.Clear",
        "Hand" => $"On Error Resume Next\nMine{(kind == "O" ? "O" : "V")}{Name(variable)} p\nTraceValue \"after \" & TypeName(p) & \" \" & TypeName({variable}): TraceValue \"e\" & Err.Number: Err.Clear",
        "Fail" => $"Set p = {other}\nTraceValue \"in \" & (p Is {variable})\nErr.Raise 77",
        "FailN" => "Set p = Nothing\nErr.Raise 77",
        "Wrong" => "On Error Resume Next\nSet p = New Class2\nTraceValue \"in\" & Err.Number & \" \" & TypeName(p): Err.Clear",
        _ => throw new ArgumentOutOfRangeException(nameof(what)),
    };

    private static string Name(string variable) => string.Concat(variable.Where(char.IsLetterOrDigit));

    [Fact]
    public async Task Every_row_answers_as_in_VB6()
    {
        var rows = File.ReadAllText(Path.Join(RepoTree.Root(), "IDE", "HexIDE.Runtime.Tests", "TestData", "ParameterCopies", "rows.txt")).ReplaceLineEndings("\n").TrimEnd('\n')
            .Split('\n').Select(line => line.Split('\t')).Select(row => (Variable: row[0], Kind: row[1], What: row[2], VB6: row[3])).ToArray();
        var program = new System.Text.StringBuilder(Start);
        for (var i = 0; i < rows.Length; i++)
        {
            var (x, kind, what, _) = rows[i];
            var (first, other) = Variables[x];
            program.Append($"Sub {what}{kind}{Name(x)}({Parameters[kind]})\n{Body(what, kind, x, other)}\nEnd Sub\n")
                .Append($"Sub T{i}()\nOn Error Resume Next\nDim was As Object\nSet {x} = {first}\nSet was = {x}\nErr.Clear\n{what}{kind}{Name(x)} {x}\nTraceValue \"e\" & Err.Number: Err.Clear\n")
                .Append($"TraceValue TypeName({x}) & \" \" & (was Is {x})\nSet {x} = Nothing\nDebug.Print tr: tr = \"\"\nEnd Sub\n");
        }

        await RunModulesAndClasses(program + "\nReDim d(2)\n" + string.Join("\n", rows.Select((_, i) => $"T{i}")) + "\n", [],
            [("IShape", "Public Sub Draw()\nEnd Sub\n"), ("Class1", "Implements IShape\nPrivate Sub IShape_Draw()\nEnd Sub\n"), ("Class2", "Public N As Long\n")]);

        debug.Should().HaveCount(rows.Length);
        string.Join("\n", rows.Select((row, i) => (Row: row, VB6: Element(row.Variable) && row is { What: "Wrong", Kind: "V" or "W" or "X" } ? Refused : row.VB6, Is: (debug[i].Value as string ?? "").Trim()))
            .Where(x => x.Is != x.VB6).Select(x => $"{x.Row.What} {Parameters[x.Row.Kind]} {x.Row.Variable}: VB6 {x.VB6}\n    is {x.Is}")).Should().BeEmpty();
    }

    // A Let into the copy is the object's default member, also from another procedure that has it, and a Property Set gives nothing back but through CallByName (measured).
    [Theory]
    [InlineData("Set x = New Val1: Reset x", "Val1 new")]
    [InlineData("Set x = New Val1: ResetV x", "Val1 new")]
    [InlineData("Set x = New Val1: ResetB x", "Val1 new")]
    [InlineData("Set x = New Val1: SetIt x, \"new\"", "Val1 new")]
    [InlineData("Set o = New Val1: Reset o: Set x = o", "Val1 new")]
    [InlineData("Set o = New Val1: ResetB o: Set x = o", "Val1 new")]
    [InlineData("Set o = New Both: Set h.P = o", "Both 22")]
    [InlineData("Set o = New Both: Set lh.P = o", "Both 22")]
    [InlineData("Set o = New Both: CallByName h, \"P\", VbSet, o", "Both 11")]
    [InlineData("Set o = New Both: CallByName h, \"PV\", VbSet, o", "Both 22")]
    [InlineData("Set o = New Both: h.M o", "Both 11")]
    [InlineData("Set o = New Both: n = h.G(o)", "Both 11")]
    public async Task What_a_copy_stores_and_when_it_goes_back(string statement, string left)
    {
        await RunModulesAndClasses($"""
            Dim x As Val1, o As Object, h As New Holder, lh As Object, n As Long
            Sub SetIt(v, ByVal n)
                v = n
            End Sub
            Sub Reset(o As Object)
                SetIt o, "new"
            End Sub
            Sub ResetV(o)
                SetIt o, "new"
            End Sub
            Sub ResetB(ByVal o As Object)
                SetIt o, "new"
            End Sub
            Set lh = h
            {statement}
            If x Is Nothing Then Debug.Print TypeName(o) & " " & o.V Else Debug.Print TypeName(x) & " " & x.Value
            """, [], [("Val1", """
            Dim held As Variant
            Public Property Get Value() As Variant
            Attribute Value.VB_UserMemId = 0
                Value = held
            End Property
            Public Property Let Value(ByVal n As Variant)
                held = n
            End Property
            """), ("IGet", "Public Property Get V() As Long\nEnd Property\n"), ("Both", """
            Implements IGet
            Private Property Get IGet_V() As Long
                IGet_V = 11
            End Property
            Public Property Get V() As Long
                V = 22
            End Property
            """), ("Holder", """
            Public Property Set P(n As IGet)
            End Property
            Public Property Set PV(ByVal n As IGet)
            End Property
            Public Sub M(n As IGet)
            End Sub
            Public Function G(n As IGet) As Long
            End Function
            """)]);

        debug.Should().ContainSingle().Which.Value.Should().Be(left);
    }

    // After an error the caller's variable has the new object where it was handed over as it is, and the old one where a copy went: late-bound that's a class's variable,
    // whatever the parameter's type, and early-bound one whose type isn't the parameter's. Numbers and Variants change at once (measured, #9286:
    // object-parameters-and-wrong-arguments-late-bound.md, "An object handed over ByRef to a call that ends in an error").
    [Theory]
    [InlineData("c", "K", "new", "old")]
    [InlineData("c", "O", "old", "old")]
    [InlineData("c", "V", "old", "old")]
    [InlineData("a(1)", "K", "new", "old")]
    [InlineData("t.c", "K", "new", "old")]
    [InlineData("t.c", "V", "old", "old")]
    [InlineData("mine", "K", "new", "old")]
    [InlineData("cl", "C", "new", "old")]
    [InlineData("o", "K", "old", "new")]
    [InlineData("o", "O", "new", "new")]
    [InlineData("o", "V", "new", "new")]
    [InlineData("va", "V", "new", "new")]
    public async Task What_a_call_that_ends_in_an_error_leaves_in_the_variable(string variable, string parameter, string early, string late)
    {
        var calls = new (string Call, string Left)[]
        {
            ($"h.S{parameter} {variable}", early), ($"r = h.F{parameter}({variable})", early),
            ($"lh.S{parameter} {variable}", late), ($"r = lh.F{parameter}({variable})", late),
            ($"With lh: .S{parameter} {variable}: End With", late), ($"CallByName h, \"S{parameter}\", VbMethod, {variable}", late),
        };
        var set = variable == "cl" ? "Collection" : "Class1";
        string Body(string end) => $"Set p = New {(parameter == "C" ? "Collection" : "Class1")}\n{end}";
        string Holder(string what, string type) => $"""
            Public Sub S{what}(p As {type})
            {Body("If Fails Then Err.Raise 5")}
            End Sub
            Public Function F{what}(p As {type}) As Long
            {Body("If Fails Then Err.Raise 5")}
            End Function

            """;
        await RunModulesAndClasses($"""
            Type Rec
                c As Class1
            End Type
            Dim c As Class1, o As Object, va As Variant, cl As Collection, a(2) As Class1, t As Rec, h As New Holder, lh As Object
            Sub One(ByVal n As Long, ByVal fails As Boolean)
                Dim was As Object, r As Long, mine As Class1
                Set {variable} = New {set}
                Set was = {variable}
                h.Fails = fails
                On Error Resume Next
                Select Case n
            {string.Join("\n", calls.Select((call, i) => $"Case {i}\n{call.Call.Replace(": ", "\n")}"))}
                End Select
                Dim e As Long
                e = Err.Number
                Debug.Print e & IIf({variable} Is was, " old", " new")
            End Sub
            Set lh = h
            Dim i As Long
            For i = 0 To {calls.Length - 1}
                One i, True
                One i, False
            Next
            """, [], [("Class1", "Public N As Long\n"), ("Holder", "Public Fails As Boolean\n" + Holder("K", "Class1") + Holder("C", "Collection") + Holder("O", "Object") + Holder("V", "Variant"))]);

        debug.Select(line => (line.Value as string ?? "").Trim()).Should().Equal(calls.SelectMany(call => new[] { $"5 {call.Left}", "0 new" }));
    }

    [Fact]
    public async Task Three_arguments_of_a_late_bound_call_that_fails_each_go_their_own_way()
    {
        await RunModulesAndClasses("""
            Sub Main2()
                Dim c As Class1, was As Object, n As Long, v As Variant, h As Object
                Set c = New Class1: Set was = c: Set h = New Holder
                On Error Resume Next
                h.Three c, n, v
                Debug.Print Err.Number & " " & (c Is was) & " " & n & " " & v
            End Sub
            Main2
            """, [], [("Class1", "Public N As Long\n"), ("Holder", "Public Sub Three(c As Class1, n As Long, v As Variant)\nSet c = New Class1: n = 7: v = \"set\"\nErr.Raise 5\nEnd Sub\n")]);

        debug.Should().ContainSingle().Which.Value.Should().Be("5 True 7 set");
    }

    // VB6 doesn't look at what an untyped parameter gives back to an element of a Class1 array: it holds a Class2 then. Here that's 13, as it is for a variable and an As Object
    // parameter in VB6.
    private static bool Element(string variable) => variable is "a(1)" or "d(1)";
    private const string Refused = "in0 Class2 e13 Class1 True";

    private const string Start = "Type Rec\nc As Class1\no As Object\nEnd Type\nDim c As Class1, i As IShape, o As Object, v As Variant, cl As Collection, nw As New Class1, t As Rec\n"
        + "Dim a(2) As Class1, ao(2) As Object, av(2) As Variant, d() As Class1\nDim tr As String\nSub TraceValue(ByVal s As String)\ntr = tr & \" \" & s\nEnd Sub\n";
}
