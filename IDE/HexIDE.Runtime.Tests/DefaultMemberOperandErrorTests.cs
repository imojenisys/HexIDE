using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class DefaultMemberOperandErrorTests : BaseVBTestFixture
{
    // #8854, VB6 SP6 native and p-code. A Variant's default member raises 440 from arithmetic, concatenation and logic.
    private static readonly string[] BinaryOperators = ["+", "-", "*", "/", "\\", "Mod", "^", "&", "And", "Or", "Xor", "Eqv", "Imp"];

    public static TheoryData<string> VariantOperators()
    {
        var rows = new TheoryData<string> { "-ho", "Not ho", "ho & \"a\"", "\"a\" & ho" };
        foreach (var op in BinaryOperators)
        {
            foreach (var operand in new[] { "1", "Empty" })
            {
                rows.Add($"ho {op} {operand}");
                rows.Add($"{operand} {op} ho");
            }
            // A Variant's Nothing on the left can skip the read altogether (an-object-whose-default-member-gives-nothing.md, #8795).
            rows.Add($"ho {op} n");
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(VariantOperators))]
    public async Task A_Variants_default_member_error_becomes_440(string expression)
    {
        await Probe(expression, "Variant");
        AssertDebugLog([new Vb6Value(440L), "unset", new Vb6Value(1L), true]);
    }

    public static TheoryData<string, string> OriginalErrors()
    {
        var rows = new TheoryData<string, string>();
        foreach (var holder in new[] { "Variant", "Object", "Holder" })
        {
            foreach (var expression in new[] { "ho = 1", "ho < 1", "ho Like \"x\"", "1 = ho", "1 < ho", "\"x\" Like ho" })
                rows.Add(holder, expression);
        }
        foreach (var holder in new[] { "Object", "Holder" })
        {
            foreach (var expression in new[] { "1 + ho", "ho & \"a\"", "ho And 1", "-ho", "Not ho" })
                rows.Add(holder, expression);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(OriginalErrors))]
    public async Task Comparison_Like_and_non_Variant_holders_keep_the_members_error(string holder, string expression)
    {
        await Probe(expression, holder);
        AssertDebugLog([new Vb6Value(1000L), "unset", new Vb6Value(1L), true]);
    }

    [Theory]
    [InlineData("ho + Other()")]
    [InlineData("Other() + ho")]
    [InlineData("ho - Other()")]
    [InlineData("Other() - ho")]
    [InlineData("ho * Other()")]
    [InlineData("Other() * ho")]
    [InlineData("ho / Other()")]
    [InlineData("Other() / ho")]
    public async Task Null_skips_the_Variants_default_and_evaluates_the_other_operand_once(string expression)
    {
        await Probe(expression, "Variant", observations: "Debug.Print IsNull(r)\nDebug.Print OtherReads");
        AssertDebugLog([new Vb6Value(0L), true, new Vb6Value(1L), new Vb6Value(0L), true]);
    }

    [Fact]
    public async Task Automation_error_uses_the_runtimes_description_and_source()
    {
        // #8854 leaves the VB6 text unmeasured. Use HexIDE's standard 440 description and runtime source.
        await Probe("1 + ho", "Variant", "Err.Raise 1000, \"MemberSource\", \"MemberDescription\"",
            "Debug.Print Err.Description\nDebug.Print Err.Source");
        AssertDebugLog([new Vb6Value(440L), "Automation error", "Project1", new Vb6Value(1L), true]);
    }

    [Fact]
    public async Task Not_of_a_Variants_default_Function_still_raises_450_without_running_it()
    {
        // Measured for #174 in an-object-used-as-a-value.md.
        await Probe("Not ho", "Variant", member: "Function");
        AssertDebugLog([new Vb6Value(450L), "unset", new Vb6Value(0L), true]);
    }

    [Fact]
    public async Task End_inside_the_member_stops_the_program()
    {
        await Probe("1 + ho", "Variant", "Debug.Print \"inside\"\nEnd");
        AssertDebugLog(["inside"]);
    }

    [Fact]
    public async Task A_refusal_inside_the_member_escapes_Resume_Next()
    {
        Func<Task> run = () => Probe("1 + ho", "Variant", "AppActivate \"x\"");
        await run.Should().ThrowAsync<NotImplementedException>();
    }

    [Fact]
    public async Task A_compile_error_inside_the_member_escapes_Resume_Next()
    {
        Func<Task> run = () => Probe("1 + ho", "Variant", "Call UnknownProcedure");
        await run.Should().ThrowAsync<VBCompileErrorException>();
    }

    private Task Probe(string expression, string holder, string body = "Err.Raise 1000",
        string observations = "Debug.Print r", string member = "Property Get") => RunClasses($"""
        Public Reads As Long, OtherReads As Long
        Go
        Sub Go()
            Dim ho As {holder}, original As Holder, n As Variant, r As Variant
            Set original = New Holder
            Set ho = original
            Set n = Nothing
            r = "unset"
            On Error Resume Next
            r = {expression}
            Debug.Print Err.Number
            {observations}
            Debug.Print Reads
            Debug.Print ho Is original
        End Sub
        Function Other() As Variant
            OtherReads = OtherReads + 1
            Other = Null
        End Function
        """, ("Holder", $"""
        Public {member} D() As Variant
            Attribute D.VB_UserMemId = 0
            Reads = Reads + 1
            {body}
        End {(member == "Function" ? "Function" : "Property")}
        """));
}
