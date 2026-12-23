using Antlr4.Runtime.Tree;

namespace HexIDE.VbLspServer.Tests;

// VB6 SP6 native and p-code measurements (2026-12-22): https://github.com/hexide-io/HexIDE/issues/7884
public class IndexedForTests
{
    [Theory]
    [InlineData("k(1)", "", "3")]
    [InlineData("k(1)", "k(1)", "3")]
    [InlineData("k%(1)", "k%(1)", "3")]
    [InlineData("k(1, 2)", "k(1, 2)", "3")]
    [InlineData("k(1)", "", "2 Step 0.5")]
    [InlineData("k(i)", "", "3")]
    [InlineData("k(i)", "k(i)", "3")]
    [InlineData("k(ZqF())", "", "3")]
    [InlineData("k(ZqF())", "k(ZqF())", "3")]
    [InlineData("k(1)", "k(2)", "3")]
    [InlineData("k(1)", "k(j)", "3")]
    [InlineData("k(1)", "k(0 + 1)", "3")]
    [InlineData("k(5)", "", "3")]
    [InlineData("c.K(1)", "", "3")]
    [InlineData("c.K(1)", "c.K(1)", "3")]
    [InlineData("a(1).N", "", "3")]
    [InlineData("a(1).N", "a(1).N", "3")]
    [InlineData("a(1).K(2)", "", "3")]
    [InlineData("a(1).K(2)", "a(1).K(2)", "3")]
    public void Array_counter_and_optional_Next_parse(string counter, string next, string limit)
    {
        VbDiagnosticsProvider.GetDiagnostics($"""
            Sub Main()
                For {counter} = 1 To {limit}
                Next {next}
            End Sub
            """).Should().BeEmpty();
    }

    [Fact]
    public void Indexed_For_inside_With_has_a_hint_at_Next()
    {
        const string source = """
            Sub Main()
                With h
                    For k(1) = 1 To .N
                        total = total + k(1)
                    Next k(1)
                End With
            End Sub
            """;
        var (diagnostics, tree) = VbDiagnosticsProvider.GetDiagnosticsAndTree(source);
        diagnostics.Should().BeEmpty();
        VbInlayHintProvider.GetHints(tree, source).Should().Contain(new LspInlayHint(new LspPosition(4, 17), "' For k(1)"));
    }

    [Theory]
    [InlineData("Next")]
    [InlineData("")]
    public void An_incomplete_For_limit_reports_one_error_and_recovers_the_following_statements(string next)
    {
        var source = $"""
            Sub Main()
                For k(1) = 1 To
                    total = total + k(1)
                {next}
                total = 42
            End Sub
            """;
        var (diagnostics, tree) = VbDiagnosticsProvider.GetDiagnosticsAndTree(source);
        diagnostics.Should().ContainSingle().Which.Range.Start.Line.Should().Be(1);
        Trees.FindAllRuleNodes(tree!, VisualBasic6Parser.RULE_letStmt).Select(node => node.GetText())
            .Should().Equal("total = total + k(1)", "total = 42");
    }
}
