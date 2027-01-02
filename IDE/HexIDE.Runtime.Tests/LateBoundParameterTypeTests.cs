using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// SP6 native and p-code measurements in the 24 December comment on
/// https://github.com/hexide-io/HexIDE/issues/8370. A typed ByRef parameter checks the declaration of
/// a variable, field or element. Expressions take the conversion path.
/// </summary>
public class LateBoundParameterTypeTests : BaseVBTestFixture
{
    private static readonly (string Type, string Initial, string Replacement)[] Scalars =
    [
        ("Byte", "1", "2"),
        ("Integer", "1", "2"),
        ("Long", "1", "2"),
        ("Single", "1", "2"),
        ("Double", "1", "2"),
        ("Currency", "1", "2"),
        ("Date", "CDate(1)", "CDate(2)"),
        ("Boolean", "False", "True"),
        ("String", "\"7\"", "\"8\""),
    ];

    public static TheoryData<string, string, string, string, bool> ByRefVariables()
    {
        var rows = new TheoryData<string, string, string, string, bool>();
        foreach (var (parameter, _, replacement) in Scalars)
        {
            foreach (var (type, initial, _) in Scalars)
                rows.Add(parameter, type, "x = " + initial, replacement, parameter == type);
            foreach (var initial in new[] { "CInt(7)", "CLng(7)", "\"7\"", "Empty", "Null" })
                rows.Add(parameter, "Variant", "x = " + initial, replacement, false);
            rows.Add(parameter, "Object", "Set x = New Collection", replacement, false);
            rows.Add(parameter, "Collection", "Set x = New Collection", replacement, false);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(ByRefVariables))]
    public async Task A_scalar_parameter_checks_the_variables_declaration(string parameter, string variable,
        string initialize, string replacement, bool matches)
    {
        await RunClasses($"""
            Dim h As Object, x As {variable}
            Set h = New Receiver
            {initialize}
            On Error Resume Next
            h.Take x
            Debug.Print Err.Number
            {(matches ? "Debug.Print x = " + replacement : "")}
            """, ("Receiver", $"""
            Public Sub Take(ByRef a As {parameter})
                Debug.Print "ran"
                a = {replacement}
            End Sub
            """));

        AssertDebugLog(matches ? ["ran", new Vb6Value(0L), true] : [new Vb6Value(13L)]);
    }

    private const string Members = """
        Public Fld As Long
        Public Sub Change(ByRef a As Long)
            Debug.Print "ran"
            a = 9
        End Sub
        Public Function F(ByRef a As Long) As Long
            Debug.Print "ran"
            a = 9
            F = a
        End Function
        Public Property Get Item(ByRef a As Long) As Long
        Attribute Item.VB_UserMemId = 0
            Debug.Print "ran"
            a = 9
            Item = a
        End Property
        Public Property Let Item(ByRef a As Long, ByVal v As Long)
            Debug.Print "ran"
            a = 9
        End Property
        Public Property Set Obj(ByRef a As Long, ByVal v As Object)
            Debug.Print "ran"
            a = 9
        End Property
        Public Sub Maybe(Optional ByRef a As Long = 1)
            Debug.Print "ran"
            a = 9
        End Sub
        """;

    public static TheoryData<string, string, bool> CallRoutes()
    {
        var rows = new TheoryData<string, string, bool>();
        foreach (var (holder, call) in new[]
        {
            ("Object", "h.Change x"),
            ("Object", "r = h.F(x)"),
            ("Object", "r = h.Item(x)"),
            ("Object", "h.Item(x) = 5"),
            ("Object", "Set h.Obj(x) = h"),
            ("Object", "r = h(x)"),
            ("Object", "h(x) = 5"),
            ("Object", "h.Change a:=x"),
            ("Object", "h.Maybe x"),
            ("Object", "CallByName h, \"Change\", VbMethod, x"),
            ("Receiver", "CallByName h, \"Change\", VbMethod, x"),
            ("Variant", "h.Change x"),
            ("Form", "h.Change x"),
        })
        {
            rows.Add(holder, call, true);
            rows.Add(holder, call, false);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(CallRoutes))]
    public async Task Late_bound_call_routes_share_a_match_and_refuse_a_mismatch(string holder, string call, bool matches)
    {
        var code = $"""
            Dim h As {(holder == "Form" ? "Object" : holder)}, x As {(matches ? "Long" : "Integer")}, r As Long
            Set h = {(holder == "Form" ? "Form1" : "New Receiver")}
            x = 1
            On Error Resume Next
            {call}
            Debug.Print Err.Number
            Debug.Print CLng(x)
            """;
        if (holder == "Form")
        {
            var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, code, formModules: [("Form1", Members)]);
            vb.Modules.TryGet("Form1", out var form).Should().BeTrue();
            vb.NewFormInstance(form);
            await vb.Execute();
        }
        else
            await RunClasses(code, ("Receiver", Members));

        AssertDebugLog(matches ? ["ran", new Vb6Value(0L), new Vb6Value(9L)] : [new Vb6Value(13L), new Vb6Value(1L)]);
    }

    [Theory]
    [InlineData("Dim a(0) As Long", "a(0)", true)]
    [InlineData("Dim a(0) As Integer", "a(0)", false)]
    [InlineData("Dim a(0) As Variant: a(0) = CLng(1)", "a(0)", false)]
    [InlineData("Dim u As Rec: u.L = 1", "u.L", true)]
    [InlineData("Dim u As Rec: u.I = 1", "u.I", false)]
    [InlineData("Dim u As Rec: u.V = CLng(1)", "u.V", false)]
    public async Task Elements_and_type_fields_use_their_declarations(string setup, string argument, bool matches)
    {
        await RunClasses($"""
            Type Rec
                L As Long
                I As Integer
                V As Variant
            End Type
            Dim h As Object
            Set h = New Receiver
            {setup}
            On Error Resume Next
            h.Change {argument}
            Debug.Print Err.Number
            {(matches ? "Debug.Print " + argument : "")}
            """, ("Receiver", Members));

        AssertDebugLog(matches ? ["ran", new Vb6Value(0L), new Vb6Value(9L)] : [new Vb6Value(13L)]);
    }

    [Theory]
    [InlineData("(i)")]
    [InlineData("7")]
    [InlineData("7.6")]
    [InlineData("i + 1")]
    [InlineData("CInt(i)")]
    [InlineData("\"7\"")]
    [InlineData("K")]
    [InlineData("e.Fld")]
    public async Task Expressions_convert_without_writing_back(string argument)
    {
        await RunClasses($"""
            Const K As Integer = 7
            Dim h As Object, e As New Receiver, i As Integer
            Set h = e
            i = 7
            e.Fld = 7
            h.Change {argument}
            Debug.Print i
            Debug.Print e.Fld
            """, ("Receiver", Members));

        AssertDebugLog(["ran", 7, new Vb6Value(7L)]);
    }

    [Fact]
    public async Task A_nonnumeric_string_variable_already_raises_type_mismatch()
    {
        await RunClasses("""
            Dim h As Object, x As String
            Set h = New Receiver
            x = "abc"
            On Error Resume Next
            h.Change x
            Debug.Print Err.Number
            """, ("Receiver", Members));

        AssertDebugLog([new Vb6Value(13L)]);
    }

    [Fact]
    public async Task An_early_bound_scalar_mismatch_still_converts_a_copy()
    {
        await RunClasses("""
            Dim h As New Receiver, i As Integer
            i = 7
            h.Change i
            Debug.Print i
            """, ("Receiver", Members));

        AssertDebugLog(["ran", 7]);
    }

    // The earlier argument runs once. The callee never reaches the declaration or the first use of its As New local.
    [Fact]
    public async Task A_mismatch_is_reported_in_the_caller_after_argument_evaluation()
    {
        await RunClasses("""
            Function Before() As Long
                Debug.Print "argument"
            End Function
            Dim h As Object, i As Integer, source As String, n As Long
            Set h = New Receiver
            On Error Resume Next
            n = CLng("abc")
            source = Err.Source
            Err.Clear
            h.Take Before(), i
            Debug.Print Err.Number
            Debug.Print Err.Source = source
            """, ("Receiver", """
            Public Sub Take(ByVal first As Long, ByRef second As Long)
                Dim local As New Marker
                Debug.Print local.Value
            End Sub
            """), ("Marker", """
            Public Value As Long
            Private Sub Class_Initialize()
                Debug.Print "initialize"
            End Sub
            """));

        AssertDebugLog(["argument", new Vb6Value(13L), true]);
    }

    public static TheoryData<string, string, string, string> ByValArguments()
    {
        var rows = new TheoryData<string, string, string, string>
        {
            // The Byte value is also measured in true-in-a-byte-and-the-words-cbool-reads.md.
            { "Byte", "Dim x As Boolean: x = True", "x", "Byte 255" },
            { "Long", "Dim x As Integer: x = 7", "x", "Long 7" },
            { "Date", "", "\"7\"", "" },
            { "Long", "Dim x As Object: Set x = New NoDefault", "x", "" },
        };
        foreach (var (type, _, _) in Scalars)
            rows.Add(type, "", "Null", "");
        foreach (var type in new[] { "Object", "Collection" })
        {
            rows.Add(type, "", "7", "");
            rows.Add(type, "", "\"7\"", "");
            rows.Add(type, "Dim x As Variant", "x", "");
            rows.Add(type, "", "Null", "");
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(ByValArguments))]
    public async Task ByVal_converts_or_raises_the_measured_error(string parameter, string setup, string argument, string result)
    {
        var print = parameter is "Object" or "Collection" ? "TypeName(a)" : "TypeName(a) & \" \" & CStr(a)";
        await RunClasses($"""
            Dim h As Object
            Set h = New Receiver
            {setup}
            On Error Resume Next
            h.Take {argument}
            Debug.Print Err.Number
            """, ("Receiver", $"""
            Public Sub Take(ByVal a As {parameter})
                Debug.Print {print}
            End Sub
            """), ("NoDefault", "Public Fld As Long"));

        AssertDebugLog(result.Length == 0 ? [new Vb6Value(13L)] : [result, new Vb6Value(0L)]);
    }

    // An object's kept interface supplies its default member (#7865, implements-and-interface-typed-variables.md).
    [Fact]
    public async Task A_scalar_copy_can_read_the_default_member_of_an_interface()
    {
        await RunClasses("""
            Dim h As Object, x As IValue, o As Object
            Set h = New Receiver
            Set x = New Number
            Set o = x
            h.Take o
            """, ("Receiver", """
            Public Sub Take(ByVal a As Long)
                Debug.Print a
            End Sub
            """), ("IValue", """
            Public Property Get Value() As Long
            Attribute Value.VB_UserMemId = 0
            End Property
            """), ("Number", """
            Implements IValue
            Private Property Get IValue_Value() As Long
                IValue_Value = 5
            End Property
            """));

        AssertDebugLog([new Vb6Value(5L)]);
    }

    [Theory]
    [InlineData("Object", "Dim x As Object: Set x = New Collection", "Collection")]
    [InlineData("Object", "Dim x As Collection: Set x = New Collection", "Collection")]
    [InlineData("Collection", "Dim x As Collection: Set x = New Collection", "Collection")]
    [InlineData("Collection", "Dim x As Object: Set x = New NoDefault", "")]
    [InlineData("Object", "Dim x As Variant: Set x = New Collection", "")]
    [InlineData("Collection", "Dim x As Variant: Set x = New Collection", "")]
    [InlineData("Variant", "Dim x As Variant: Set x = New Collection", "Collection")]
    [InlineData("Variant", "Dim x As Long: x = 1", "Long")]
    [InlineData("Variant", "Dim x As Variant: x = Null", "Null")]
    public async Task Object_and_variant_parameters_keep_their_measured_rules(string parameter, string setup, string result)
    {
        await RunClasses($"""
            Dim h As Object
            Set h = New Receiver
            {setup}
            On Error Resume Next
            h.Take x
            Debug.Print Err.Number
            """, ("Receiver", $"""
            Public Sub Take(ByRef a As {parameter})
                Debug.Print TypeName(a)
            End Sub
            """), ("NoDefault", "Public Fld As Long"));

        AssertDebugLog(result.Length == 0 ? [new Vb6Value(13L)] : [result, new Vb6Value(0L)]);
    }
}
