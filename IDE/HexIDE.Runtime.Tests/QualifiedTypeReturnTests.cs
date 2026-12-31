namespace HexIDE.Runtime.Tests;

public class QualifiedTypeReturnTests : BaseVBTestFixture
{
    // https://github.com/hexide-io/HexIDE/issues/9310, as summarized in the #8212 batch brief.
    [Theory]
    [InlineData("Function", "F()", "T")]
    [InlineData("Function", "F()", "Project1.T")]
    [InlineData("Property Get", "F", "T")]
    [InlineData("Property Get", "F", "Project1.T")]
    public async Task The_result_starts_like_a_variable_of_the_projects_type(string declaration, string read, string type)
    {
        var end = declaration == "Function" ? "Function" : "Property";
        await Run($"""
            Public Type T
                N As Long
            End Type
            {declaration} F() As {type}
            End {end}
            Dim baseline As Project1.T
            Debug.Print {read}.N = baseline.N
            """);
        AssertDebugLog([true]);
    }
}
