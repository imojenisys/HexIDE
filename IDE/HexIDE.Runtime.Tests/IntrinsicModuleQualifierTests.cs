using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// VBA module names used without the library prefix, measured in VB6 SP6 native and p-code (#9255).
/// </summary>
public class IntrinsicModuleQualifierTests : BaseVBTestFixture
{
    public static TheoryData<string, string, string> FunctionCalls()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var option in new[] { "", "Option Explicit" })
        {
            rows.Add(option, """Strings.Len("abc")""", "3");
            rows.Add(option, """sTrInGs.Left$("abc", 2)""", "ab");
            rows.Add(option, """Conversion.Val("5a")""", "5");
            rows.Add(option, "Math.Abs(-5)", "5");
            // Result types in docs/vb6-fidelity-oracle/verified-findings.md.
            rows.Add(option, "TypeName(DateTime.Now)", "Date");
            rows.Add(option, "TypeName(DateTime.Date)", "Date");
            rows.Add(option, "TypeName(DateTime.Timer)", "Single");
            rows.Add(option, "Information.IsNull(Null)", "True");
            // Values measured in iif-and-choose.md, sequential-files.md and pmt-fv-pv-nper-ipmt-ppmt-and-rate.md.
            rows.Add(option, """Interaction.Choose(2, 5, "x")""", "x");
            rows.Add(option, "FileSystem.FreeFile", "1");
            rows.Add(option, "Financial.PV(0, 10, -100)", "1000");
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(FunctionCalls))]
    public async Task A_module_qualifies_its_function(string option, string expression, string expected)
    {
        await Run($"""
            {option}
            Main
            Sub Main()
                Debug.Print CStr({expression})
            End Sub
            """);
        AssertDebugLog([expected]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Option Explicit")]
    public async Task A_module_qualifies_DoEvents_as_a_statement(string option)
    {
        await Run($"""
            {option}
            Main
            Sub Main()
                Interaction.DoEvents
                Debug.Print "ran"
            End Sub
            """);
        AssertDebugLog(["ran"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Option Explicit")]
    public async Task A_module_qualifies_the_Err_object_in_a_statement(string option)
    {
        await Run($"""
            {option}
            Main
            Sub Main()
                On Error Resume Next
                Err.Raise 5
                Information.Err.Clear
                Debug.Print Err.Number
            End Sub
            """);
        AssertDebugLog([new Vb6Value(0L)]);
    }

    // With the library in front of the module as well, SP6 takes all of these as statements (measured, #9274).
    [Theory]
    [InlineData("VBA.Interaction.DoEvents")]
    [InlineData("Call VBA.Interaction.DoEvents")]
    [InlineData("VBA.Information.Err.Clear")]
    [InlineData("Call VBA.Information.Err.Clear")]
    [InlineData("VBA.Err.Clear")]
    [InlineData("Call Information.Err.Clear")]
    [InlineData("VBA.Err.Raise 5")]
    [InlineData("VBA.Information.Err.Raise 5")]
    [InlineData("""VBA.Strings.UCase "abc" """)]
    [InlineData("""VBA.Conversion.Val "5" """)]
    [InlineData("VBA.Math.Randomize 5")]
    [InlineData("VBA.Interaction.Beep")]
    public async Task A_library_and_its_module_qualify_a_statement(string statement)
    {
        await Run($"""
            Option Explicit
            Main
            Sub Main()
                On Error Resume Next
                Err.Raise 5
                {statement}
                Debug.Print Err.Number
            End Sub
            """);
        AssertDebugLog([new Vb6Value(statement.EndsWith("Clear") ? 0L : 5L)]);
    }

    [Theory]
    [InlineData("VBA.Strings.MsgX")]
    [InlineData("VBA.Strings.Err.Clear")]
    public async Task A_name_that_the_module_lacks_is_a_compile_error(string statement)
    {
        Func<Task> run = () => Run($"""
            Main
            Sub Main()
                {statement}
            End Sub
            """);
        await run.Should().ThrowAsync<VBCompileErrorException>();
    }

    [Theory]
    [InlineData("VBA.Information.Err.Number")]
    [InlineData("VBA.Err.Number")]
    [InlineData("Information.Err.Number")]
    public async Task The_Err_object_is_read_through_its_library(string expression)
    {
        await Run($"""
            Option Explicit
            Main
            Sub Main()
                On Error Resume Next
                Err.Raise 5
                Debug.Print {expression}
            End Sub
            """);
        AssertDebugLog([new Vb6Value(5L)]);
    }

    [Fact]
    public async Task The_module_name_is_available_in_class_code()
    {
        await RunClasses("""
            Option Explicit
            Main
            Sub Main()
                Dim o As New Own
                o.Report
            End Sub
            """, ("Own", Report));
        AssertDebugLog([new Vb6Value(3L)]);
    }

    [Fact]
    public async Task The_module_name_is_available_in_form_code()
    {
        var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, "", formModules: [("Own", Report)]);
        vb.Modules.TryGet("Own", out var module).Should().BeTrue();
        var form = vb.NewFormInstance(module);
        await vb.RunFormDeclarations(form);
        await vb.RunProcedure(module, module.PrePass.Procedures["Report"], [], form.InstanceEnv, Vb6Value.NewObject(form));
        AssertDebugLog([new Vb6Value(3L)]);
    }

    [Fact]
    public async Task The_qualified_call_can_supply_an_argument()
    {
        await Run("""
            Option Explicit
            Main
            Sub Main()
                Report Strings.Len("abc")
            End Sub
            Sub Report(ByVal length As Long)
                Debug.Print length
            End Sub
            """);
        AssertDebugLog([new Vb6Value(3L)]);
    }

    [Fact]
    public async Task The_qualified_Err_object_can_be_a_With_target()
    {
        await Run("""
            Option Explicit
            Main
            Sub Main()
                On Error Resume Next
                Err.Raise 5
                With Information.Err
                    Debug.Print .Number
                End With
            End Sub
            """);
        AssertDebugLog([new Vb6Value(5L)]);
    }

    // #9227's default-member chains, with the equivalent qualifications measured in #9255.
    [Theory]
    [InlineData("Strings.Len((v))", 3, 0)]
    [InlineData("Strings.Len((v))", 4, 13)]
    [InlineData("VBA.Strings.Len((v))", 3, 0)]
    [InlineData("VBA.Strings.Len((v))", 4, 13)]
    public async Task Parentheses_read_a_default_member_before_the_library_call(string expression, int length, int error)
    {
        await RunClasses(NestedDefaultMemberTests.VariantChain(length, $"""
            On Error Resume Next
            r = {expression}
            Debug.Print Err.Number
            """), ("Box", NestedDefaultMemberTests.Box));
        AssertDebugLog([new Vb6Value((long)error)]);
    }

    [Fact]
    public async Task Math_Randomize_already_runs_as_a_statement()
    {
        await Run("""
            Main
            Sub Main()
                Math.Randomize 5
                Debug.Print "ran"
            End Sub
            """);
        AssertDebugLog(["ran"]);
    }

    [Fact]
    public async Task A_local_of_the_same_name_stays_a_variable()
    {
        await Run("""
            Option Explicit
            Main
            Sub Main()
                Dim Math As Long
                Debug.Print Math + 1
            End Sub
            """);
        AssertDebugLog([new Vb6Value(1L)]);
    }

    [Fact]
    public async Task An_object_variable_wins_over_the_intrinsic_module()
    {
        await RunClasses("""
            Option Explicit
            Main
            Sub Main()
                Dim Strings As New Own
                Debug.Print Strings.UCase("abc")
            End Sub
            """, ("Own", Own));
        AssertDebugLog(["own abc"]);
    }

    [Fact]
    public async Task A_function_returning_an_object_keeps_its_members()
    {
        await RunClasses("""
            Option Explicit
            Main
            Sub Main()
                Debug.Print Strings.UCase("abc")
            End Sub
            Private Function Strings() As Own
                Set Strings = New Own
            End Function
            """, ("Own", Own));
        AssertDebugLog(["own abc"]);
    }

    // A property's name comes first too, in an expression and in a statement, in its own class and out of a standard module.
    [Fact]
    public async Task A_class_property_of_the_same_name_keeps_its_members()
    {
        await RunClasses("""
            Option Explicit
            Main
            Sub Main()
                Dim o As New Holder
                o.Report
            End Sub
            """, ("Holder", """
            Option Explicit
            Private list As New Collection
            Public Property Get Strings() As Collection
                Set Strings = list
            End Property
            Public Sub Report()
                Strings.Add "x"
                Strings.Add "y"
                Debug.Print Strings.Count
                Debug.Print Strings.Item(2)
            End Sub
            """));
        AssertDebugLog([new Vb6Value(2L), new Vb6Value("y")]);
    }

    [Fact]
    public async Task A_public_variable_or_property_of_another_module_keeps_its_members()
    {
        await RunModules("""
            Option Explicit
            Main
            Sub Main()
                Set Information = New Collection
                Information.Add "x"
                Math.Add "y"
                Math.Add "z"
                Debug.Print Information.Count
                Debug.Print Math.Count
            End Sub
            """, ("Globals", """
            Option Explicit
            Public Information As Collection
            Private kept As New Collection
            Public Property Get Math() As Collection
                Set Math = kept
            End Property
            """));
        AssertDebugLog([new Vb6Value(1L), new Vb6Value(2L)]);
    }

    [Fact]
    public async Task A_project_module_keeps_its_members()
    {
        await RunModules("""
            Option Explicit
            Main
            Sub Main()
                Debug.Print Strings.UCase("abc")
            End Sub
            """, ("Strings", Own));
        AssertDebugLog(["own abc"]);
    }

    [Fact]
    public async Task An_undotted_module_name_still_reads_and_writes_an_implicit_variable()
    {
        await Run("""
            Main
            Sub Main()
                Dim x As Variant
                x = Strings
                Debug.Print IsEmpty(x)
                Strings = 5
                x = Strings
                Debug.Print x
            End Sub
            """);
        AssertDebugLog([new Vb6Value(true), new Vb6Value(5)]);
    }

    [Theory]
    [InlineData("x = Strings")]
    [InlineData("Strings = 5")]
    public async Task An_undotted_module_name_is_undeclared_under_Option_Explicit(string statement)
    {
        Func<Task> run = () => Run($"""
            Option Explicit
            Main
            Sub Main()
                Dim x As Variant
                {statement}
            End Sub
            """);
        await run.Should().ThrowAsync<VBVariableNotDefinedException>().WithMessage("*Variable not defined (Strings)");
    }

    private const string Report = """
        Option Explicit
        Public Sub Report()
            Debug.Print Strings.Len("abc")
        End Sub
        """;

    private const string Own = """
        Public Function UCase(ByVal text As String) As String
            UCase = "own " & text
        End Function
        """;
}
