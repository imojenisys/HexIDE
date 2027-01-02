using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// #7996, 1 January 2027: 156 rows measured in VB6 SP6, native and p-code.
// See also a-let-into-an-object-variable.md, "Aside: a variable that hides a procedure", and
// object-parameters-and-wrong-arguments-late-bound.md for binding named arguments to a method (#8230).
public class LocalProcedureShadowingTests : BaseVBTestFixture
{
    private const string SubR = """
        Public Sub R(Optional a As Variant, Optional b As Variant)
            Debug.Print "ran R"
        End Sub

        """;

    private const string DefaultSub = """
        Public Sub Take(ByVal s As String)
        Attribute Take.VB_UserMemId = 0
            Debug.Print s
        End Sub
        """;

    private const string NoArgs = """
        Public Sub Take()
        Attribute Take.VB_UserMemId = 0
            Debug.Print "default"
        End Sub
        """;

    public static TheoryData<string, string, string, string, int, string?> ObjectCalls()
    {
        TheoryData<string, string, string, string, int, string?> rows = new();
        foreach (var type in new[] { "C1", "Object" })
        {
            Add(type, "", "", "Set r = New C1", 438, null);
            Add(type, "", """ "x" """, "Set r = New C1", 438, null);
            Add(type, "", "1, 2", "Set r = New C1", 438, null);
            Add(type, DefaultSub, """ "x" """, "", 91, null);
            Add(type, NoArgs, "", "Set r = Nothing", 91, null);
            Add(type, "", "1, 2", "", 91, null);
            Add(type, DefaultSub, """ "x" """, "Set r = New C1", 0, "x");
            Add(type, DefaultSub, """ s:="x" """, "Set r = New C1", 0, "x");
            Add(type, DefaultSub.Replace("Sub", "Function"), """ "x" """, "Set r = New C1", 0, "x");
            Add(type, DefaultSub.Replace("ByVal s As String", """Optional ByVal s As String = "optional" """),
                "", "Set r = New C1", 0, "optional");
            Add(type, NoArgs, "", "Set r = New C1", 0, "default");
        }
        Add("Object", DefaultSub, "", "Set r = New C1", 449, null);
        Add("Object", DefaultSub.Replace("s As String)", "s As String, ByVal other As Variant)"),
            """ "x" """, "Set r = New C1", 449, null);
        Add("Object", DefaultSub, "1, 2", "Set r = New C1", 450, null);
        Add("Object", NoArgs, """ "x" """, "Set r = New C1", 450, null);
        Add("Object", NoArgs.Replace("Sub", "Function"), """ "x" """, "Set r = New C1", 450, null);
        Add("Object", NoArgs, "1, 2", "Set r = New C1", 450, null);
        foreach (var property in new[] { Property(""), Property("ByVal n As Variant") })
            foreach (var arguments in new[] { "", """ "x" """, "1, 2" })
                Add("Object", property, arguments, "Set r = New C1", 450, null);
        return rows;

        void Add(string type, string member, string arguments, string setup, int error, string? printed)
        {
            foreach (var call in Calls(arguments))
                rows.Add(type, member, call, setup, error, printed);
        }
    }

    [Theory]
    [MemberData(nameof(ObjectCalls))]
    public async Task Object_statement_calls_its_default_or_reports_the_measured_error(
        string type, string member, string call, string setup, int error, string? printed)
    {
        await RunClasses(Program($"Dim r As {type}\n{setup}\nOn Error Resume Next\n{call}\nDebug.Print Err.Number"), ("C1", member));
        AssertDebugLog(printed is null ? [new Vb6Value((long)error)] : [new Vb6Value(printed), new Vb6Value((long)error)]);
    }

    public static TheoryData<string, string, string, string> InvalidCalls()
    {
        TheoryData<string, string, string, string> rows = new();
        foreach (var declaration in new[]
        {
            "Dim r As Long", "Dim r As Integer", "Dim r As String", "Dim r As Boolean", "Dim r As Date",
            "Dim r As Variant", "Dim r As Variant\nSet r = New C1", "Dim r(1) As C1", "Const r = 1"
        })
            foreach (var arguments in new[] { "", """ "x" """ })
                Add(declaration, "", arguments, "Expected Sub, Function, or Property");

        const string typed = "Dim r As C1\nSet r = New C1";
        const string wrongCount = "Wrong number of arguments or invalid property assignment";
        Add(typed, DefaultSub, "", "Argument not optional");
        Add(typed, DefaultSub, "1, 2", wrongCount);
        Add(typed, NoArgs, """ "x" """, wrongCount);
        Add(typed, NoArgs, "1, 2", wrongCount);
        foreach (var property in new[] { Property(""), Property("ByVal n As Variant") })
            foreach (var arguments in new[] { "", """ "x" """, "1, 2" })
                Add(typed, property, arguments, "Invalid use of property");
        Add("Dim r As New Collection", "", "", "Argument not optional");
        return rows;

        void Add(string declaration, string member, string arguments, string message)
        {
            foreach (var call in Calls(arguments))
                rows.Add(declaration, member, call, message);
        }
    }

    [Theory]
    [MemberData(nameof(InvalidCalls))]
    public async Task Compile_refusals_stop_at_the_statement(string setup, string member, string call, string message)
    {
        Func<Task> run = () => RunClasses(Program($"{setup}\nOn Error Resume Next\nDebug.Print \"before\"\n{call}\nDebug.Print \"after\""), ("C1", member));
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.ReplaceLineEndings("\n").Should().Be($"Compile error:\n\n{message}");
        AssertDebugLog(["before"]);
    }

    [Theory]
    [InlineData("Dim r As New C1", "R \"x\"")]
    [InlineData("Dim r As New C1", "Call R(\"x\")")]
    [InlineData("Static r As C1\nSet r = New C1", "R \"x\"")]
    [InlineData("Static r As C1\nSet r = New C1", "Call R(\"x\")")]
    [InlineData("Dim r As New C1", "[R] (\"x\")")]
    [InlineData("Dim r As New C1", "Call [R](\"x\")")]
    public async Task Static_auto_instancing_and_bracketed_names_use_the_local(string setup, string call)
    {
        await RunClasses(Program($"{setup}\n{call}"), ("C1", DefaultSub));
        AssertDebugLog(["x"]);
    }

    [Theory]
    [InlineData("R \"x\"")]
    [InlineData("Call R(\"x\")")]
    public async Task A_collection_reads_the_item_and_discards_it(string call)
    {
        await RunClasses(Program($"Dim r As New Collection\nr.Add 123, \"x\"\nOn Error Resume Next\n{call}\nDebug.Print Err.Number"), ("C1", ""));
        AssertDebugLog([new Vb6Value(0L)]);
    }

    [Theory]
    [InlineData("Dim r As New Collection", "R 1, 2", "a Collection with multiple arguments")]
    [InlineData("Dim r As New Collection", "Call R(1, 2)", "a Collection with multiple arguments")]
    [InlineData("Dim r As New C1", "R 1", "a default variable")]
    [InlineData("Dim r As New C1", "Call R(1)", "a default variable")]
    public async Task Unmeasured_default_call_shapes_refuse_instead_of_running_the_sub(string setup, string call, string reason)
    {
        const string field = "Public Value As Long\nAttribute Value.VB_VarUserMemId = 0";
        Func<Task> run = () => RunClasses(Program($"{setup}\n{call}"), ("C1", field));
        (await run.Should().ThrowAsync<NotImplementedException>()).Which.Message.Should().Contain(reason).And.Contain("#7996");
        AssertDebugLog([]);
    }

    [Theory]
    [InlineData("R")]
    [InlineData("Call R()")]
    public async Task A_dim_after_the_call_hides_the_sub(string call)
    {
        await RunClasses(Program($"On Error Resume Next\n{call}\nDebug.Print Err.Number\nDim r As C1"), ("C1", ""));
        AssertDebugLog([new Vb6Value(91L)]);
    }

    [Theory]
    [InlineData("R \"x\"")]
    [InlineData("Call R(\"x\")")]
    public async Task A_parameter_hides_the_sub(string call)
    {
        await RunClasses(SubR + $"""
            Sub Go(ByRef r As C1)
                {call}
            End Sub
            Dim c As New C1
            Go c
            """, ("C1", DefaultSub));
        AssertDebugLog(["x"]);
    }

    [Theory]
    [InlineData("F \"x\"")]
    [InlineData("Call F(\"x\")")]
    public async Task A_statement_also_hides_a_function(string call)
    {
        await RunClasses($"""
            Function F(Optional s As Variant)
                Debug.Print "ran F"
            End Function
            Sub Go()
                Dim f As New C1
                Dim v As Variant
                On Error Resume Next
                {call}
                Debug.Print Err.Number
                Err.Clear
                v = F("x")
                Debug.Print Err.Number
                Err.Clear
                v = F
                Debug.Print Err.Number
            End Sub
            Go
            """, ("C1", ""));
        AssertDebugLog([new Vb6Value(438L), new Vb6Value(438L), new Vb6Value(438L)]);
    }

    [Theory]
    [InlineData("F(\"x\")")]
    [InlineData("F")]
    public async Task A_function_is_already_hidden_in_an_expression(string expression)
    {
        await RunClasses($"""
            Function F(Optional s As Variant)
                Debug.Print "ran F"
            End Function
            Sub Go()
                Dim f As New C1
                Dim v As Variant
                On Error Resume Next
                v = {expression}
                Debug.Print Err.Number
            End Sub
            Go
            """, ("C1", ""));
        AssertDebugLog([new Vb6Value(438L)]);
    }

    [Theory]
    [InlineData("R \"x\"")]
    [InlineData("Call R(\"x\")")]
    public async Task The_same_site_reads_the_object_held_by_each_call(string call)
    {
        await RunClasses(SubR + $"""
            Sub Go(ByVal r As Object)
                On Error Resume Next
                {call}
                Debug.Print Err.Number
            End Sub
            Dim c As New C1, p As New Plain
            Go c
            Go p
            """, ("C1", DefaultSub), ("Plain", ""));
        AssertDebugLog(["x", new Vb6Value(0L), new Vb6Value(438L)]);
    }

    [Fact]
    public async Task A_module_cannot_declare_its_own_variable_with_the_procedures_name()
    {
        Func<Task> run = () => Run("Private r As Long\n" + SubR);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Ambiguous name detected");
    }

    [Theory]
    [InlineData("R \"x\"")]
    [InlineData("Call R(\"x\")")]
    public async Task A_local_also_hides_a_public_sub_in_another_module(string call)
    {
        await RunModulesAndClasses($"Sub Go()\nDim r As New C1\n{call}\nEnd Sub\nGo",
            [("Module2", SubR)], [("C1", DefaultSub)]);
        AssertDebugLog(["x"]);
    }

    // Preserve the interpreter's existing answers for these names outside the #7996 measurements.
    [Theory]
    [InlineData("R \"x\"")]
    [InlineData("Call R(\"x\")")]
    public async Task Another_modules_public_variable_does_not_hide_the_sub(string call)
    {
        await RunModules(Program(call), ("Module2", "Public r As Long"));
        AssertDebugLog(["ran R"]);
    }

    [Theory]
    [InlineData("Beep")]
    [InlineData("Call Beep")]
    public async Task A_local_named_beep_still_hides_the_builtin_statement(string call)
    {
        Func<Task> run = () => RunClasses($"Sub Go()\nDim Beep As C1\n{call}\nEnd Sub\nGo", ("C1", ""));
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Expected procedure, not variable");
    }

    [Theory]
    [InlineData("Module1.R \"x\"")]
    [InlineData("Call Module1.R(\"x\")")]
    public async Task A_module_qualifier_still_reaches_the_procedure(string call)
    {
        await RunClasses(Program($"Dim r As New C1\n{call}"), ("C1", DefaultSub));
        AssertDebugLog(["ran R"]);
    }

    [Theory]
    [InlineData("R n - 1", "F n - 1")]
    [InlineData("Call R(n - 1)", "Call F(n - 1)")]
    public async Task A_sub_and_a_function_still_call_themselves(string subCall, string functionCall)
    {
        await Run($"""
            Sub R(ByVal n As Long)
                If n = 0 Then Exit Sub
                Debug.Print "sub"
                {subCall}
            End Sub
            Function F(ByVal n As Long) As Long
                If n = 0 Then Exit Function
                F = 1
                Debug.Print "function"
                {functionCall}
            End Function
            R 2
            F 2
            """);
        AssertDebugLog(["sub", "sub", "function", "function"]);
    }

    [Theory]
    [InlineData(false, "R \"x\"")]
    [InlineData(false, "Call R(\"x\")")]
    [InlineData(true, "R \"x\"")]
    [InlineData(true, "Call R(\"x\")")]
    public async Task An_object_modules_procedure_sees_its_local(bool hosted, string call)
    {
        const string moduleName = "Container";
        var code = SubR + $"Public Sub Go()\nDim r As New C1\n{call}\nEnd Sub";
        var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, "", "Module1",
            additionalModules: null, classModules: [("C1", DefaultSub)], primaryKind: InterpreterModuleKind.Standard,
            formModules: hosted ? null : [(moduleName, code)], compilationConstants: null,
            hostedControls: hosted ? [(moduleName, code)] : null);
        vb.Modules.TryGet(moduleName, out var module).Should().BeTrue();
        var instance = new VbObject(module, module.ModuleEnv.Clone()) { Interpreter = vb };
        await vb.RunProcedure(module, module.PrePass.Procedures["Go"], [], instance.InstanceEnv, Vb6Value.NewObject(instance));
        AssertDebugLog(["x"]);
    }

    private static IEnumerable<string> Calls(string arguments)
    {
        arguments = arguments.Trim();
        yield return arguments.Length == 0 ? "R" : "R " + arguments;
        yield return "Call R(" + arguments + ")";
        if (arguments.Length == 0)
            yield return "Call R";
    }

    private static string Program(string body) => SubR + $"Sub Go()\n{body}\nEnd Sub\nGo\n";

    private static string Property(string parameters) => $"""
        Public Property Get Take({parameters}) As String
        Attribute Take.VB_UserMemId = 0
            Debug.Print "property"
        End Property
        """;
}
