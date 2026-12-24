using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6, 2026-12-23, native and p-code agree. See the three measurement tables in #8011.
// https://github.com/hexide-io/HexIDE/issues/8011
public class EnumExpressionTests : BaseVBTestFixture
{
    private const string ModeEnum = "Public Enum Mode\n    One = 1\nEnd Enum\n";
    private const string SharedMember = """
        Public Enum A1
            None = 1
        End Enum
        Public Enum A2
            None = 2
        End Enum

        """;

    [Fact]
    public async Task Class_property_shadows_a_project_enum()
    {
        await RunModulesAndClasses("Dim c As New C1\nc.Probe\n", [("Types", ModeEnum)], [("C1", """
            Public Property Get Mode() As Long
                Mode = 21
            End Property

            Public Sub Probe()
                Debug.Print Mode * 2
            End Sub
            """)]);
        AssertDebugLog([new Vb6Value(42L)]);
    }

    [Fact]
    public async Task Property_reads_after_a_bare_Let()
    {
        await RunModulesAndClasses("Dim c As New C1\nc.Probe\nDebug.Print c.Mode\n", [("Types", ModeEnum)], [("C1", """
            Private currentMode As Long

            Public Property Get Mode() As Long
                Mode = currentMode
            End Property

            Public Property Let Mode(ByVal value As Long)
                currentMode = value
            End Property

            Public Sub Probe()
                Mode = 1
                Debug.Print Mode
                Debug.Print Me.Mode
            End Sub
            """)]);
        AssertDebugLog([new Vb6Value(1L), new Vb6Value(1L), new Vb6Value(1L)]);
    }

    [Theory]
    [InlineData("Function", false)]
    [InlineData("Function", true)]
    [InlineData("Property Get", false)]
    public async Task Standard_module_procedure_shadows_a_project_enum(string declaration, bool declaresEnum)
    {
        var end = declaration == "Function" ? "Function" : "Property";
        var code = $"""
            Debug.Print Mode * 2
            Public {declaration} Mode() As Long
                Mode = 21
            End {end}
            """;
        await RunModules(declaresEnum ? ModeEnum + code : code, declaresEnum ? [] : [("Types", ModeEnum)]);
        AssertDebugLog([new Vb6Value(42L)]);
    }

    [Theory]
    [InlineData("Private Mode As Long", "", true)]
    [InlineData("", "Dim Mode", false)]
    public async Task Standard_module_variable_shadows_a_project_enum(string moduleDeclaration, string localDeclaration, bool asLong)
    {
        await RunModules($"""
            {moduleDeclaration}
            Probe
            Sub Probe()
                {localDeclaration}
                Mode = 7
                Debug.Print Mode
            End Sub
            """, ("Types", ModeEnum));
        AssertDebugLog([asLong ? new Vb6Value(7L) : new Vb6Value(7)]);
    }

    [Fact]
    public async Task Class_field_shadows_a_project_enum()
    {
        await RunModulesAndClasses("Dim c As New C1\nc.Probe\n", [("Types", ModeEnum)], [("C1", """
            Public Mode As Long

            Public Sub Probe()
                Mode = 7
                Debug.Print Mode
            End Sub
            """)]);
        AssertDebugLog([new Vb6Value(7L)]);
    }

    [Fact]
    public async Task Bare_enum_type_is_refused()
    {
        var run = () => RunModules("Dim v\nv = Mode\n", ("Types", ModeEnum));
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message
            .Should().EndWith("Expected variable or procedure, not enum type");
    }

    [Theory]
    [InlineData("Probe", "", "Dim None As Long\nNone = 7")]
    [InlineData("Probe", "", "Static None As Long\nNone = 7")]
    [InlineData("Probe 7", "ByVal None As Long", "")]
    public async Task Procedure_variable_shadows_shared_member(string call, string parameter, string locals)
    {
        await Run(SharedMember + $"""
            {call}
            Sub Probe({parameter})
                {locals}
                Debug.Print None
                Debug.Print A1.None
                Debug.Print A2.None
            End Sub
            """);
        AssertDebugLog([new Vb6Value(7L), new Vb6Value(1L), new Vb6Value(2L)]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Sub Other()\nDim None As Long\nEnd Sub\n")]
    public async Task Shared_member_is_ambiguous_without_a_variable_here(string otherProcedure)
    {
        var run = () => Run(SharedMember + otherProcedure + "Probe\nSub Probe()\nDebug.Print None\nEnd Sub\n");
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message
            .Should().EndWith("Ambiguous name detected: None");
    }

    [Theory]
    [InlineData("Not 0", -1L)]
    [InlineData("Not 5", -6L)]
    [InlineData("Not -1", 0L)]
    [InlineData("Not 2.6", -4L)]
    [InlineData("Not True", 0L)]
    [InlineData("Not (1 = 1)", 0L)]
    [InlineData("5 Eqv 5", -1L)]
    [InlineData("5 Eqv 3", -7L)]
    [InlineData("5 Imp 1", -5L)]
    [InlineData("7 And Not 2", 5L)]
    [InlineData("1 < 2 And 3 < 4", -1L)]
    [InlineData("1 < 2", -1L)]
    [InlineData("2 > 1", -1L)]
    [InlineData("1 <= 1", -1L)]
    [InlineData("1 <> 2", -1L)]
    [InlineData("1 = 1.0", -1L)]
    [InlineData("(3 = 3)", -1L)]
    [InlineData("2 < 1", 0L)]
    [InlineData("1 >= 2", 0L)]
    [InlineData("1 <> 1", 0L)]
    [InlineData("3 = 4", 0L)]
    [InlineData("(1 < 2) + 5", 4L)]
    [InlineData("-(1 < 2)", 1L)]
    [InlineData("True", -1L)]
    [InlineData("1 Xor True", -2L)]
    [InlineData("7 / 2", 4L)]
    [InlineData(@"7 \ 2", 3L)]
    [InlineData("7 Mod 4", 3L)]
    [InlineData("2 ^ 3", 8L)]
    public async Task Fold_member_value_as_Long(string expression, long expected)
    {
        await Run($"Public Enum E\n    Item = {expression}\nEnd Enum\nDebug.Print E.Item\nDebug.Print TypeName(E.Item)\n");
        AssertDebugLog([new Vb6Value(expected), new Vb6Value("Long")]);
    }
}
