using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 native and p-code measurements: https://github.com/hexide-io/HexIDE/issues/5871.
public class MemberAccessContinuationTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("L c. _\n    Count", 2L)]
    [InlineData("L c _\n    . _\n    Count", 2L)]
    [InlineData("L c _\n    ! _\n    k", 2)]
    [InlineData("Debug.Print c _\n    ! _\n    k", 2)]
    [InlineData("x = c. _\n    Count\n    L x", 2L)]
    [InlineData("c. _\n    Add 3\n    L c.Count", 3L)]
    [InlineData("L c _\n    .Count", 2L)]
    [InlineData("With c\n        L (! _\nk)\n    End With", 2)] // Preserve the existing HexIDE parse and lookup.
    public async Task MemberAccessRunsAcrossAContinuation(string statement, object expected)
    {
        await RunMain(statement);

        AssertDebugLog([expected is long count ? new Vb6Value(count) : new Vb6Value((int)expected)]);
    }

    [Theory]
    [InlineData("L c! _\n    k")]
    [InlineData("L c! _\nk")]
    [InlineData("L c. Count")] // Preserve the existing refusal. VB6 was not measured for this shape.
    [InlineData("L c _\n    !k")] // Only the continuation on both sides of the bang was measured.
    public async Task InvalidMemberAccessIsRefusedAtLoad(string statement)
    {
        Func<Task> run = () => RunMain(statement);

        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Parser:*");
    }

    private Task RunMain(string statement) =>
        new BasicInterpreter(new MockStdLib(debug), context, rootEnv, $"""
            Sub Main()
                Dim c As New Collection, x As Variant
                c.Add 1
                c.Add 2, "k"
                {statement}
            End Sub

            Private Sub L(v As Variant)
                Debug.Print v
            End Sub
            """).RunStartupSubMain();
}
