namespace HexIDE.VbLspServer.Tests;

// Forms accepted by VB6 in https://github.com/hexide-io/HexIDE/issues/7133.
public class CorpusSyntaxTests
{
    [Theory]
    [InlineData("Debug.Print rs![Two Words]")]
    [InlineData("x = rs![Item #]")]
    [InlineData("With rs\nx = ![Two Words]\nEnd With")]
    [InlineData("Open f For Binary As #arr(0)")]
    [InlineData("Get #arr(0), , b")]
    public void Measured_corpus_forms_have_no_diagnostics(string statement)
    {
        VbDiagnosticsProvider.GetDiagnostics("Sub Main()\n" + statement + "\nEnd Sub\n")
            .Should().BeEmpty();
    }
}
