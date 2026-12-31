using HexIDE.VbLspServer;

namespace HexIDE.VbLspServer.Tests;

public class ImplementsGrammarTests
{
    // Measured spellings: https://github.com/hexide-io/HexIDE/issues/8300.
    [Theory]
    [InlineData("PQ")]
    [InlineData("MissingLibrary")]
    public void Qualified_Implements_parses(string qualifier)
    {
        var (diagnostics, tree) = VbDiagnosticsProvider.GetDiagnosticsAndTree($"""
            Attribute VB_Name = "Class1"
            Implements {qualifier}.IGet

            Private Property Get IGet_V() As Integer
                IGet_V = 11
            End Property
            """);

        diagnostics.Should().BeEmpty();
        tree!.GetText().Should().Contain($"Implements {qualifier}.IGet");
    }
}
