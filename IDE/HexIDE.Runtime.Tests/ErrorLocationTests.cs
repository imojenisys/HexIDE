using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HexIDE.Runtime.Interpreter;
using HexIDE.IDE;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// An error carries the module and line it was raised at (#955). The dialog named the statement but not where it is, and
/// once it closed neither a person nor get_last_runtime_error could reach the line.
/// </summary>
public class ErrorLocationTests : BaseVBTestFixture
{
    private static async Task<ErrorLocation?> RaisedAt(Func<Task> run) => ErrorLocation.Of(await Raised(run));

    private static async Task<Exception> Raised(Func<Task> run)
    {
        Exception? raised = null;
        try { await run(); }
        catch (Exception e) { raised = e; }
        raised.Should().NotBeNull("the program raises");
        return raised!;
    }

    [Fact]
    public async Task An_error_in_a_called_procedure_is_placed_where_it_was_raised_not_at_the_call()
    {
        var at = await RaisedAt(() => RunModules(
            "Dim n As Integer\nn = 1\nModule2.Divide\n",
            ("Module2", "Public Sub Divide()\n    Dim d As Integer\n    Debug.Print 10 \\ d\nEnd Sub\n")));

        at.Should().Be(new ErrorLocation("Module2", 3));
    }

    [Fact]
    public async Task An_error_in_a_nested_block_is_placed_on_its_own_line()
    {
        var at = await RaisedAt(() => Run("Dim d As Integer\nIf True Then\n    d = 0\n    Debug.Print 1 / d\nEnd If\n"));

        at.Should().Be(new ErrorLocation("Module1", 4));
    }

    [Fact]
    public async Task An_error_in_an_ElseIf_condition_is_placed_on_the_ElseIf()
    {
        var at = await RaisedAt(() => Run("Dim d As Integer\nIf False Then\n    d = 1\nElseIf 1 / d > 0 Then\n    d = 2\nEnd If\n"));

        at.Should().Be(new ErrorLocation("Module1", 4));
    }

    [Fact]
    public async Task An_error_in_a_single_line_If_tail_is_placed_on_that_line()
    {
        var at = await RaisedAt(() => Run("Dim d As Integer\n\nIf True Then d = 1: Debug.Print 1 \\ 0\n"));

        at.Should().Be(new ErrorLocation("Module1", 3));
    }

    [Fact]
    public async Task An_error_a_built_in_raises_is_placed_on_the_statement_that_called_it()
    {
        var at = await RaisedAt(() => Run("Dim i As Integer\ni = CInt(40000)\n"));

        at.Should().Be(new ErrorLocation("Module1", 2));
    }

    // As the IDE runs, with a halt for an error nothing handles: placed on the line the debugger stops on.
    private async Task<ErrorLocation?> HaltedAt(string code)
    {
        var (vb, dbg) = NewDebuggable(code);
        var halts = new List<ErrorLocation?>();
        dbg.HaltHost = e =>
        {
            halts.Add(ErrorLocation.Of(e));
            return Task.FromResult(false);   // End
        };
        try { await vb.RunStartupSubMain(); }
        catch (Exception) { /* End unwinds the run */ }
        return halts.Should().ContainSingle().Subject;
    }

    [Theory]
    [InlineData("    Debug.Print 1 \\ d\n", 3)]
    [InlineData("    If 1 / d > 0 Then\n        d = 1\n    End If\n", 3)]
    [InlineData("    If False Then\n        d = 1\n    ElseIf 1 / d > 0 Then\n        d = 2\n    End If\n", 5)]
    [InlineData("    If 1 / d Then d = 1\n", 3)]
    [InlineData("    Do While 1 / d\n    Loop\n", 3)]
    [InlineData("    Do\n        d = d\n    Loop Until 1 / d\n", 5)]
    [InlineData("    Debug.Print 1 + _\n        1 \\ d\n", 3)]
    public async Task A_halted_error_is_placed_where_the_debugger_stops(string body, int line)
    {
        var at = await HaltedAt("Sub Main()\n    Dim d As Integer\n" + body + "End Sub\n");

        at.Should().Be(new ErrorLocation("Module1", line));
    }

    // Raised from a statement loop's own catch, where its filter cannot see it: a handler reached by falling into it.
    [Fact]
    public async Task Resume_without_an_error_is_placed_on_the_Resume_not_at_the_call()
    {
        var at = await RaisedAt(() => RunModules(
            "Dim n As Integer\nModule2.Fall\n",
            ("Module2", "Public Sub Fall()\n    Dim n As Integer\n    Resume Next\nEnd Sub\n")));

        at.Should().Be(new ErrorLocation("Module2", 3));
    }

    [Fact]
    public async Task A_compile_error_met_mid_run_is_placed_too()
    {
        var at = await RaisedAt(() => Run("Debug.Print 1\nNoSuchProcedure\n"));

        at.Should().Be(new ErrorLocation("Module1", 2));
    }

    // Location metadata requested by https://github.com/hexide-io/HexIDE/issues/3960;
    // these are HexIDE diagnostics, not new VB6 measurements.
    [Theory]
    [InlineData("x = = 1")]
    [InlineData("x += 2")]
    [InlineData("x = True AndAlso False")]
    [InlineData("x = `")]
    public async Task A_load_time_compile_error_carries_its_module_and_preprocessed_file_line(string statement)
    {
        var at = await RaisedAt(() => RunModules("Debug.Print 1\n",
            ("Broken", "Attribute VB_Name = \"Broken\"\n#If False Then\nignored += 1\n#End If\nSub Work()\n    "
                + statement + "\nEnd Sub\n")));

        at.Should().Be(new ErrorLocation("Broken", 6));
    }

    // The place with its procedure, as a run with no code window reports it (#6609). RunModules' first text is a module's own
    // statements, in no procedure.
    [Theory]
    [InlineData("Module2.Divide", "Public Sub Divide()\n    Dim d\n    d = 1 / d\nEnd Sub", "module Module2, procedure Divide, line 3")]
    [InlineData("Debug.Print Module2.Total", "Public Property Get Total()\n    Err.Raise 5\nEnd Property", "module Module2, procedure Total(Get), line 2")]
    [InlineData("Module2.Total = 1", "Public Property Let Total(ByVal v)\n    Err.Raise 5\nEnd Property", "module Module2, procedure Total(Let), line 2")]
    [InlineData("Module2.Refused", "Public Sub Refused()\n    AppActivate \"x\"\nEnd Sub", "module Module2, procedure Refused, line 2")]
    [InlineData("Module2.Handled", "Public Sub Handled()\n    On Error GoTo H\n    Err.Raise 5\nH:\n    Err.Raise 6\nEnd Sub",
        "module Module2, procedure Handled, line 5")]
    [InlineData("Module2.Tested", "Public Sub Tested()\n    Dim d\n    If False Then\n    ElseIf 1 / d Then\n    End If\nEnd Sub",
        "module Module2, procedure Tested, line 4")]
    [InlineData("\nErr.Raise 5", "Public Sub Unused()\nEnd Sub", "module Module1, outside any procedure, line 2")]
    // The parser stops at a line of a module it can't read, so there's no procedure to name.
    [InlineData("Debug.Print 1", "Public Sub Broken()\n    x = = 1\nEnd Sub", "module Module2, procedure not known, line 2")]
    public async Task The_place_names_the_procedure_the_error_was_raised_in(string main, string other, string place)
    {
        ErrorPlace.Describe(await Raised(() => RunModules(main + "\n", ("Module2", other + "\n")))).Should().Be(place);
    }

    // A procedure's locals are declared before its first statement, so only the declaration can say whose line it is. Without it the
    // place was the call in the caller. The IDE still read that call through ErrorLocation after #6609.
    // See vb6-fidelity-oracle/a-compile-error-met-while-a-program-runs.md, the #8233 IDE and /make rows.
    [Theory]
    [InlineData("Dim a As Nowhere")]
    [InlineData("Dim b, a As New Nowhere")]
    [InlineData("Static a As Nowhere")]
    [InlineData("Dim a(5 To 1)")]
    [InlineData("Const a As Byte = 300")]
    public async Task An_error_in_a_local_declaration_is_placed_there_and_not_at_the_call(string declaration)
    {
        var error = await Raised(() => RunModules("Debug.Print 1\nModule2.Inner\n",
            ("Module2", "Public Sub Inner()\n    Debug.Print 2\n    Dim fine\n    " + declaration + "\nEnd Sub\n")));

        ErrorPlace.Describe(error).Should().Be("module Module2, procedure Inner, line 4");
        ErrorLocation.Of(error).Should().Be(new ErrorLocation("Module2", 4));
    }

    public static TheoryData<string, string, bool> LocalDeclarationSites()
    {
        var cases = new TheoryData<string, string, bool>();
        foreach (var (body, hoisted) in new[]
        {
            ("Dim a As Nowhere", true),
            ("Const A = B + 1\nConst B = 2", true),
            ("Dim a(5 To 1) As Integer", true),
            ("Static a As Nowhere", true),
            ("Dim a(3) As Byte\nReDim a(10)", false)
        })
        foreach (var site in new[] { "Main", "Inner", "Deep", "Class", "Property" })
            cases.Add(body, site, hoisted);
        return cases;
    }

    // #8233's measured declarations above, with the forward Const measured in #894, through different call paths.
    // ReDim still fails as a statement in HexIDE (see the #970 rows on
    // vb6-fidelity-oracle/subscripts-bounds-and-a-method-called-from-class_initialize.md).
    [Theory]
    [MemberData(nameof(LocalDeclarationSites))]
    public async Task The_fault_points_to_its_own_line_at_each_call_depth(string body, string site, bool hoisted)
    {
        var member = site switch { "Main" => "Main", "Property" => "Total", _ => "Inner" };
        var property = site == "Property";
        var code = $"Public {(property ? "Property Get" : "Sub")} {member}()\n"
            + $"Debug.Print 2\n{body}\nEnd {(property ? "Property" : "Sub")}\n";
        var call = site switch
        {
            "Inner" => "Module2.Inner",
            "Deep" => "Outer",
            "Class" => "Dim instance As New Worker\ninstance.Inner",
            _ => "Dim instance As New Worker\nDebug.Print instance.Total"
        };
        var main = site == "Main" ? code : $"Sub Main()\nOn Error Resume Next\nDebug.Print 1\n{call}\nDebug.Print 3\nEnd Sub\n";
        if (site == "Deep")
            main += "Sub Outer()\nMiddle\nEnd Sub\nSub Middle()\nModule2.Inner\nEnd Sub\n";
        var (vb, _) = NewDebuggableProject(main,
            site is "Inner" or "Deep" ? [("Module2", code)] : [],
            site is "Class" or "Property" ? [("Worker", code)] : []);

        var error = await Raised(vb.RunStartupSubMain);

        var module = site == "Main" ? "Module1" : site is "Inner" or "Deep" ? "Module2" : "Worker";
        var line = hoisted ? 3 : 4;
        ErrorLocation.Of(error).Should().Be(new ErrorLocation(module, line));
        ErrorPlace.Of(error)!.Value.Procedure.Should().Be(property ? "Total(Get)" : member);
        if (site == "Main")
            AssertDebugLog(hoisted ? [] : [2]);
        else
            AssertDebugLog(hoisted ? [1] : [1, 2]);
    }

    // #8233's line rule, using the source layout requested for HexIDE.
    [Theory]
    [InlineData("Dim ok As Integer, _\n    bad As Nowhere", 3)]
    [InlineData("Dim ok As Integer: Dim bad As Nowhere", 2)]
    [InlineData("Here: Dim bad As Nowhere", 2)]
    public async Task The_fault_points_to_the_declarators_physical_line(string declaration, int line)
    {
        var at = await RaisedAt(() => RunModules("Module2.Inner\n",
            ("Module2", $"Public Sub Inner()\n{declaration}\nEnd Sub\n")));

        at.Should().Be(new ErrorLocation("Module2", line));
    }

    [Fact]
    public void A_place_nothing_noted_is_said_to_be_unknown()
    {
        ErrorPlace.Of(new VBCompileErrorException("Must have startup form or Sub Main()")).Should().BeNull();
        ErrorPlace.Describe(new InvalidOperationException("x")).Should().Be("not known");
    }

    // The innermost place is the one kept, and an error noted without a procedure is never given a caller's.
    [Fact]
    public void A_procedure_is_only_ever_given_with_its_own_line()
    {
        var error = new InvalidOperationException("x");
        ErrorLocation.Note(error, "Inner", 3);
        ErrorPlace.Note(error, "Outer", 9, "Main");
        ErrorPlace.Describe(error).Should().Be("module Inner, procedure not known, line 3");

        var noted = new InvalidOperationException("y");
        ErrorPlace.Note(noted, "Inner", 3, "Callee");
        ErrorPlace.Note(noted, "Outer", 9, "Main");
        ErrorPlace.NameProcedure(noted, "Main");
        ErrorPlace.Describe(new InvalidOperationException("wrapped", noted)).Should().Be("module Inner, procedure Callee, line 3");
    }

    [Fact]
    public void A_compile_error_without_a_line_stays_unlocated()
    {
        ErrorLocation.Of(new VBCompileErrorException("Must have startup form or Sub Main()"))
            .Should().BeNull();
    }
}
