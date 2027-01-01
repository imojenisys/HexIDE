using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Interpreter.ConditionalCompilation;

namespace HexIDE.Runtime.Tests;

// vb6.exe SP6 native and p-code measurements: https://github.com/hexide-io/HexIDE/issues/4415.
public class ParseFailureMessageTests : BaseVBTestFixture
{
    public static TheoryData<string, string, int> Rows => new()
    {
        { "x = ", "Syntax error", 3 }, { "x = = 1", "Syntax error", 3 },
        { "x = 1 2", "Syntax error", 3 }, { "x = 1 +", "Syntax error", 3 },
        { "x = (1 + 2", "Syntax error", 3 }, { "x = 1)", "Syntax error", 3 },
        { "x = Mid$(\"abc\", 1", "Syntax error", 3 },
        { "If x = 1\nx = 2\nEnd If", "Syntax error", 3 },
        { "ReDim", "Syntax error", 3 }, { "Do\nLoop Until", "Syntax error", 4 },
        { "If x 1 Then x = 2", "Syntax error", 3 }, { "For i = 1 10", "Syntax error", 3 },
        { "For i 1 To 10", "Syntax error", 3 }, { "Dim", "Syntax error", 3 },
        { "Dim y As", "Syntax error", 3 },
        { "On Error", "Syntax error", 3 }, { "GoTo", "Syntax error", 3 },
        { "Const K 5", "Syntax error", 3 },
        { "If x = 1 Then", "Block If without End If", 4 },
        { "For i = 1 To 3", "For without Next", 4 }, { "Do", "Do without Loop", 4 },
        { "Select Case x\nCase 1", "Select Case without End Select", 5 },
        { "With c", "Expected End With", 4 },
        { "Next", "Next without For", 3 }, { "Loop", "Loop without Do", 3 },
        { "End If", "End If without block If", 3 }, { "Case 1", "Case without Select Case", 3 },
        { "Else", "Else without If", 3 }, { "Wend", "Wend without While", 3 },
        { "End With", "End With without With", 3 }
    };

    [Theory]
    [MemberData(nameof(Rows))]
    public async Task Procedure_failures_keep_the_measured_message_and_line(string body, string message, int line)
    {
        await Check("Private Function PF() As Variant\nDim x As Variant, i As Long, c As New Collection\n"
            + body + "\nEnd Function\n", message, line);
    }

    [Theory]
    [InlineData("Private Sub Foo()\nx = 1\n", "Expected End Sub", 2)]
    [InlineData("End Sub\n", "Invalid outside procedure", 1)]
    [InlineData("Private Sub Foo(\nEnd Sub\n", "Expected: identifier", 1)]
    [InlineData("Private Function G() As\nEnd Function\n", "Expected: type name", 1)]
    public async Task Module_failures_keep_the_measured_message_and_line(string code, string message, int line)
        => await Check(code, message, line);

    // #8307: a missing End Sub with another procedure below it.
    [Fact]
    public async Task A_following_procedure_reports_the_missing_end_on_the_line_above_it()
        => await Check("\nPrivate Sub First()\nx = 1\nPrivate Sub Second()\nEnd Sub\n", "Expected End Sub", 3);

    // #9025, point 1: VB6 SP6 reports the missing end where it belongs.
    [Theory]
    [InlineData("Function F() As Long", "Function", "Sub Second()\nEnd Sub", 2)]
    [InlineData("Function F() As Long", "Function", "", 2)]
    [InlineData("Private Static Function F() As Long", "Function", "' comment\n\n\nSub Second()\nEnd Sub", 5)]
    [InlineData("Property Get P() As Long", "Property", "Sub Second()\nEnd Sub", 2)]
    [InlineData("Property Get P() As Long", "Property", "", 2)]
    [InlineData("Private Property Let P(ByVal value As Long)", "Property", "' comment\n\n", 4)]
    public async Task A_missing_procedure_end_names_the_open_kind(string header, string kind, string following, int line)
        => await Check(header + "\nx = 1\n" + following, "Expected End " + kind, line);

    // #8307: the module's last line, whatever stands on it. One line break after the text begins no further line (measured, 70 modules, native and p-code).
    [Theory]
    [InlineData("", 2)]
    [InlineData("\n", 2)]
    [InlineData("\n\n", 3)]
    [InlineData("\n\n\n", 4)]
    [InlineData("\n' comment", 3)]
    [InlineData("\n' comment\n", 3)]
    [InlineData("\n   ", 3)]
    public async Task A_missing_end_at_the_bottom_is_told_on_the_last_line(string ending, int line)
    {
        foreach (var (header, kind) in new[] { ("Sub F()", "Sub"), ("Private Sub F()", "Sub"), ("Function F() As Long", "Function"), ("Property Get F() As Long", "Property") })
        {
            await Check(header + "\nx = 1" + ending, "Expected End " + kind, line);
            await Check((header + "\nx = 1" + ending).Replace("\n", "\r\n"), "Expected End " + kind, line);
        }
    }

    // An error in the procedure's own lines comes before its missing end (measured, #8307).
    [Theory]
    [InlineData("Sub F()\nx = = 1\n", 2)]
    [InlineData("Sub F()\nx = = 1\ny = 2\n", 2)]
    [InlineData("Sub F()\nIf x Then\nx = = 1\ny = 2\n", 3)]
    [InlineData("Function F()\nx = = 1\ny = 2\n", 2)]
    [InlineData("Sub F()\nx = = 1\ny = 2\nSub G()\nEnd Sub\n", 2)]
    public async Task An_error_in_its_own_lines_comes_before_the_missing_end(string code, int line)
        => await Check(code, "Syntax error", line);

    // The same with the end in its place and a block left open (measured with If, #8307).
    [Theory]
    [InlineData("If x Then")]
    [InlineData("For i = 1 To 3")]
    [InlineData("Do")]
    [InlineData("While x")]
    [InlineData("With c")]
    [InlineData("Select Case x\nCase 1")]
    public async Task A_broken_line_in_an_open_block_comes_before_the_block(string block)
    {
        foreach (var broken in new[] { "x = = 1", "y = 1 +", "Foo 1 2 3 )" })
            foreach (var above in new[] { "", "z = 1\n" })
            {
                var body = "Sub F()\n" + block + "\n" + above;
                await Check(body + broken + "\nz = 2\nEnd Sub\n", "Syntax error", body.Count(c => c == '\n') + 1);
            }
    }

    [Fact]
    public async Task A_missing_end_before_a_conditional_procedure_keeps_the_module_line()
    {
        const string code = "Sub First()\nx = 1\n#If -1 Then\nSub Second()\nEnd Sub\n#End If";
        var run = () => Run(code);
        AssertMessage((await run.Should().ThrowAsync<VBCompileErrorException>()).Which, "Expected End Sub", 3);

        var check = () => SyntaxChecker.CheckModule(code, "Module1", CompilationConstants.Vb6, objectModule: false, hostedControl: false);
        AssertMessage(check.Should().Throw<VBCompileErrorException>().Which, "Expected End Sub", 3);
    }

    // #9025, point 1: an open block does not hide a missing End Sub.
    public static TheoryData<string, bool> OpenBlocks => new(
        from block in new[] { "If True Then", "For i = 1 To 3", "Do", "While True", "With c", "Select Case x\nCase 1" }
        from following in new[] { false, true }
        select (block, following));

    [Theory]
    [MemberData(nameof(OpenBlocks))]
    public async Task A_missing_end_sub_takes_precedence_over_an_open_block(string block, bool following)
    {
        var body = "Sub First()\n" + block + "\nBeep";
        var tail = following ? "\nSub Second()\nEnd Sub\n" : "\n";
        await Check(body + tail, "Expected End Sub", body.Count(c => c == '\n') + 1);
    }

    [Theory]
    [InlineData("Sub First()\nBeep\nEnd Function", "Expected End Sub", 3)]
    [InlineData("Sub First()\nWhile True\nEnd Sub", "While without Wend", 3)]
    public async Task A_procedure_closer_reports_the_error_at_its_own_line(string code, string message, int line)
        => await Check(code, message, line);

    // #9025, point 2 (#8803): the continuation joins Beep and Loop on one statement line.
    [Fact]
    public async Task A_stray_loop_on_the_same_statement_line_wins()
        => await Check("Sub First()\nWhile True\nBeep: _\nLoop\nWend\nEnd Sub\n", "Loop without Do", 4);

    [Fact]
    public async Task A_syntax_error_on_an_earlier_statement_line_wins()
        => await Check("Sub First()\nWhile True\nx = = 1\nBeep: _\nLoop\nWend\nEnd Sub\n", "Syntax error", 3);

    // The decision uses Syntax error for unmeasured inputs. These guard keyword pairing, not new VB6 measurements.
    [Theory]
    [InlineData("If True Then x = 1")]
    [InlineData("If True Then: x = 1")]
    [InlineData("10 If True Then\nx = 1\n20 End If")]
    [InlineData("Debug.Print \"If x Then\"")]
    public async Task Balanced_or_inline_blocks_do_not_replace_the_default_message(string before)
    {
        var code = "Sub Main()\n" + before + "\nx = = 1\nEnd Sub\n";
        await Check(code, "Syntax error", before.Count(c => c == '\n') + 3);
    }

    // #5064; measured in docs/vb6-fidelity-oracle/what-make-says-for-a-syntax-error-or-an-unbalanced-block.md.
    [Theory]
    [InlineData("Exit", true)]
    [InlineData("Exit", false)]
    [InlineData("exit", true)]
    [InlineData("Exit ' note", true)]
    [InlineData("Debug.Print 2: Exit: Debug.Print 3", true)]
    public async Task Bare_exit_is_refused_before_anything_runs(string statement, bool called)
    {
        var run = () => Run("Private Sub Foo()\n" + statement + "\nEnd Sub\nDebug.Print 1\n"
            + (called ? "Foo\n" : ""));
        var error = (await run.Should().ThrowAsync<VBCompileErrorException>()).Which;
        error.Message.Should().StartWith("Compile error:\n\nSyntax error");
        error.Line.Should().Be(2);
        debug.Should().BeEmpty();
    }

    [Fact]
    public async Task Exit_names_are_unchanged()
    {
        await Run("Sub Exit_()\nDebug.Print 2\nEnd Sub\n"
            + "Dim ExitCode As Long\nExitCode = 1\nDebug.Print ExitCode\nExit_\n");
        AssertDebugLog([new Vb6Value(1L), 2]);
    }

    [Theory]
    [InlineData("Sub Foo()\nExit Sub\nDebug.Print 9\nEnd Sub\nFoo\n")]
    [InlineData("Function Foo() As Long\nFoo = 1\nExit Function\nFoo = 9\nEnd Function\nDebug.Print Foo()\n")]
    [InlineData("Property Get Foo() As Long\nFoo = 1\nExit Property\nFoo = 9\nEnd Property\nDebug.Print Foo\n")]
    [InlineData("Sub Foo()\nDo\nExit Do\nDebug.Print 9\nLoop\nEnd Sub\nFoo\n")]
    [InlineData("Sub Foo()\nFor i = 1 To 3\nExit For\nDebug.Print 9\nNext\nEnd Sub\nFoo\n")]
    public async Task Qualified_exit_statements_are_unchanged(string code)
    {
        await Run(code + "Debug.Print 2\n");
        debug.Should().NotContain(v => v.Equals((Vb6Value)9));
        debug.Last().Should().Be((Vb6Value)2);
    }

    private async Task Check(string code, string message, int line)
    {
        var run = () => Run(code);
        var error = (await run.Should().ThrowAsync<VBCompileErrorException>()).Which;
        AssertMessage(error, message, line);
        var check = () => new SyntaxChecker().Run(code);
        AssertMessage(check.Should().Throw<VBCompileErrorException>().Which, message, line);
    }

    private static void AssertMessage(VBCompileErrorException error, string message, int line)
    {
        error.Line.Should().Be(line);
        error.Message.ReplaceLineEndings("\n").Should().Be($"Compile error:\n\n{message}");
        error.ParserDetail.Should().StartWith("Parser: ");
    }
}
