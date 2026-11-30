using HexIDE.VbLspServer;

namespace HexIDE.VbLspServer.Tests;

// VB6 native and p-code measurements: https://github.com/hexide-io/HexIDE/issues/5871.
public class MemberAccessContinuationGrammarTests
{
    [Theory]
    [InlineData("L c. _\n    Count")]
    [InlineData("L c _\n    . _\n    Count")]
    [InlineData("L c _\n    ! _\n    k")]
    [InlineData("Debug.Print c _\n    ! _\n    k")]
    [InlineData("x = c. _\n    Count\n    L x")]
    [InlineData("c. _\n    Add 3\n    L c.Count")]
    [InlineData("L c _\n    .Count")]
    [InlineData("With c\n        L (! _\nk)\n    End With")] // Preserve the existing HexIDE parse.
    public void MemberAccessAcrossAContinuationProducesNoDiagnostic(string statement)
    {
        VbDiagnosticsProvider.GetDiagnostics(ModuleWith(statement)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("L c! _\n    k")]
    [InlineData("L c! _\nk")]
    [InlineData("L c. Count")] // Preserve the existing refusal. VB6 was not measured for this shape.
    [InlineData("L c _\n    !k")] // Only the continuation on both sides of the bang was measured.
    public void InvalidMemberAccessProducesASyntaxDiagnostic(string statement)
    {
        VbDiagnosticsProvider.GetDiagnostics(ModuleWith(statement)).Should().Contain(d => d.Severity == 1);
    }

    private static string ModuleWith(string statement) => $"""
        Sub Main()
            Dim c As New Collection, x As Variant
            c.Add 1
            c.Add 2, "k"
            {statement}
        End Sub

        Private Sub L(v As Variant)
            Debug.Print v
        End Sub
        """;
}
