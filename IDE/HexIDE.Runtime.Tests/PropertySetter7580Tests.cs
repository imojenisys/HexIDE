using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6, native and p-code: docs/vb6-fidelity-oracle/indexed-property-get-let-and-set-on-a-class.md (#7580, #7723).
public class PropertySetter7580Tests : BaseVBTestFixture
{
    private const string InterfaceGet = """
        Public Property Get V() As Variant
        Attribute V.VB_UserMemId = 0
        End Property
        """;

    private const string InterfaceLet = """
        Public Property Let V(ByVal v As Variant)
        End Property
        """;

    private const string ImplementationGet = """
        Private Property Get IFoo_V() As Variant
            IFoo_V = "iget"
        End Property
        Public Property Get Own() As Variant
        Attribute Own.VB_UserMemId = 0
            Own = "own"
        End Property
        Public Property Let Own(ByVal v As Variant)
            Debug.Print "OwnLet" & TypeName(v) & v
        End Property
        """;

    private const string ImplementationLet = """
        Private Property Let IFoo_V(ByVal v As Variant)
            Debug.Print "ILet" & TypeName(v) & v
        End Property
        """;

    [Theory]
    [InlineData("f = 5", "ILetInteger5")]
    [InlineData("f = \"a\"", "ILetStringa")]
    [InlineData("v = f\nDebug.Print TypeName(v) & \" \" & v", "String iget")]
    [InlineData("f = f & \"!\"", "ILetStringiget!")]
    [InlineData("Let f = 5", "ILetInteger5")]
    [InlineData("c = 5", "OwnLetInteger5")]
    [InlineData("Set o = f\no = 5", "ILetInteger5")]
    [InlineData("f = c", "ILetC1own")]
    public async Task InterfaceDefault(string statement, string expected)
    {
        await RunInterface(statement);
        AssertDebugLog([expected]);
    }

    [Theory]
    [InlineData("f = k1", true)]
    [InlineData("f = 5", false)]
    [InlineData("v = f", false)]
    public async Task InterfaceDefaultRequiresADefault(string statement, bool hasDefault)
    {
        await RunInterface($"On Error Resume Next\n{statement}\nDebug.Print CStr(Err.Number)", hasDefault);
        AssertDebugLog(["438"]);
    }

    [Fact]
    public async Task InterfaceDefaultGetWithoutLet()
    {
        var run = () => RunInterface("f = 5", writable: false);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Invalid use of property");
        AssertDebugLog([]);
    }

    private Task RunInterface(string statement, bool hasDefault = true, bool writable = true)
    {
        var declaration = hasDefault ? InterfaceGet : InterfaceGet.Replace("Attribute V.VB_UserMemId = 0", "");
        return RunClasses($$"""
            Dim f As IFoo, c As New C1, k1 As New NoDefault, o As Object, v As Variant
            Set f = c
            {{statement}}
            """, ("IFoo", declaration + (writable ? "\n" + InterfaceLet : "")),
            ("C1", "Implements IFoo\n" + ImplementationGet + (writable ? "\n" + ImplementationLet : "")),
            ("NoDefault", "Public x As Long"));
    }

    private const string Indexed = """
        Public Property Get O2(ByVal a, Optional ByVal b = 7) As Variant
        End Property
        Public Property Let O2(ByVal a, Optional ByVal b = 7, ByVal v)
            Debug.Print "let" & a & "," & b & "=" & v
        End Property
        Public Property Set O2(ByVal a, Optional ByVal b = 7, ByVal v As Object)
            Debug.Print "set" & a & "," & b & "=" & TypeName(v)
        End Property
        Public Property Let OV(Optional ByVal a, Optional ByVal b, ByVal v)
            Debug.Print "let" & IsMissing(a) & IsMissing(b) & v
        End Property
        Public Property Get S1(Optional ByVal a = 9) As Object
            Debug.Print "get" & a
        End Property
        Public Property Set S1(Optional ByVal a = 9, ByVal v As Object)
            Debug.Print "set" & a & "=" & TypeName(v)
        End Property
        """;

    public static TheoryData<string, string, string> OptionalIndexes => ForBothBindings(
        ("k.O2(1) = 5", "let1,7=5"),
        ("k.O2(1, 2) = 5", "let1,2=5"),
        ("Set k.O2(1) = c", "set1,7=C1"),
        ("Set k.O2(1, 2) = c", "set1,2=C1"),
        ("k.OV = 5", "letTrueTrue5"),
        ("k.OV(1) = 5", "letFalseTrue5"),
        ("k.OV(1, 2) = 5", "letFalseFalse5"),
        ("k.OV(, 2) = 5", "letTrueFalse5"),
        ("Set k.S1 = c", "set9=C1"),
        ("Set k.S1(3) = c", "set3=C1"),
        ("Set o = k.S1", "get9"),
        ("Set o = k.S1(3)", "get3"));

    [Theory]
    [MemberData(nameof(OptionalIndexes))]
    public async Task ClassOptionalIndex(string type, string statement, string expected)
    {
        await RunClass(type, statement, Indexed);
        AssertDebugLog([expected]);
    }

    [Theory]
    [InlineData("k.O2 = 5", "Argument not optional")]
    [InlineData("k.O2(1, 2, 3) = 5", "Wrong number of arguments or invalid property assignment")]
    public async Task ClassOptionalIndexEarlyError(string statement, string message)
    {
        var run = () => RunClass("C1", "On Error Resume Next\n" + statement, Indexed);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain(message);
        AssertDebugLog([]);
    }

    [Theory]
    [InlineData("k.O2 = 5", "449", "Argument not optional")]
    [InlineData("k.O2(1, 2, 3) = 5", "450", "Wrong number of arguments or invalid property assignment")]
    public async Task ClassOptionalIndexLateError(string statement, string code, string description)
    {
        await RunClass("Object", Trap(statement), Indexed);
        AssertDebugLog([code, description]);
    }

    private const string PrivateSetters = """
        Public Property Get PG() As Variant
        End Property
        Private Property Let PG(ByVal v As Variant)
            Debug.Print "private Let"
        End Property
        Public Property Get PS() As Object
        End Property
        Private Property Set PS(ByVal v As Object)
            Debug.Print "private Set"
        End Property
        """;

    [Theory]
    [InlineData("k.PG = 5")]
    [InlineData("Set k.PS = c")]
    public async Task ClassPrivateSetterEarlyError(string statement)
    {
        var run = () => RunClass("C1", "On Error Resume Next\n" + statement, PrivateSetters);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Method or data member not found");
        AssertDebugLog([]);
    }

    [Theory]
    [InlineData("k.PG = 5", "451", "Property let procedure not defined and property get procedure did not return an object")]
    [InlineData("Set k.PS = c", "450", "Wrong number of arguments or invalid property assignment")]
    public async Task ClassPrivateSetterLateError(string statement, string code, string description)
    {
        await RunClass("Object", Trap(statement), PrivateSetters);
        AssertDebugLog([code, description]);
    }

    [Fact]
    public async Task ClassParamArrayGet()
    {
        await RunClass("C1", "v = k.P(1, 2)", """
            Public Property Get P(ParamArray a()) As Variant
                Debug.Print CStr(UBound(a))
            End Property
            """);
        AssertDebugLog(["1"]);
    }

    [Fact]
    public async Task ClassParamArrayLet()
    {
        await RunClass("C1", "k.P(1, 2) = 5", """
            Public Property Let P(ParamArray a(), ByVal v)
                Debug.Print CStr(UBound(a)) & ":" & a(0) & "," & a(1) & "=" & v
            End Property
            """);
        AssertDebugLog(["1:1,2=5"]);
    }

    [Fact]
    public async Task ClassParamArrayAfterTheValueIsAnInvalidDeclaration()
    {
        var run = () => RunClass("C1", "Debug.Print \"ran\"", """
            Public Property Let P(ByVal v, ParamArray a())
            End Property
            """);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Argument not optional");
        AssertDebugLog([]);
    }

    private const string ModuleProperties = """
        Public Property Get IX(ByVal i) As Object
            Debug.Print "ixget" & i
            Set IX = New NoDefault
        End Property
        Public Property Set IX(ByVal i, ByVal v As Object)
            Debug.Print "ixset" & i & TypeName(v)
        End Property
        Public Property Get I2(ByVal i, Optional ByVal j = 4) As Object
        End Property
        Public Property Set I2(ByVal i, Optional ByVal j = 4, ByVal v As Object)
            Debug.Print "i2set" & i & "," & j & TypeName(v)
        End Property
        Public Property Get MG() As Variant
        End Property
        Private Property Let MG(ByVal v As Variant)
            Debug.Print "private Let"
        End Property
        Public Property Get MS() As Object
        End Property
        Private Property Set MS(ByVal v As Object)
            Debug.Print "private Set"
        End Property
        """;

    [Theory]
    [InlineData("Set IX(1) = c", "ixset1C1")]
    [InlineData("Set M2.IX(2) = c", "ixset2C1")]
    [InlineData("Set o = IX(3)", "ixget3")]
    [InlineData("Set I2(1) = c", "i2set1,4C1")]
    [InlineData("Set I2(1, 2) = c", "i2set1,2C1")]
    [InlineData("Set IX(1) = Nothing", "ixset1Nothing")]
    public async Task ModuleIndexedSet(string statement, string expected)
    {
        await RunModule(statement);
        AssertDebugLog([expected]);
    }

    [Fact]
    public async Task ModuleIndexedLetThroughGetterWithoutDefault()
    {
        await RunModule(Trap("IX(1) = 5"));
        AssertDebugLog(["ixget1", "438", "Object doesn't support this property or method"]);
    }

    [Fact]
    public async Task ModuleIndexedSetRequiresAnIndex()
    {
        var run = () => RunModule("Set IX = c");
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Argument not optional");
        AssertDebugLog([]);
    }

    [Theory]
    [InlineData("MG = 5", "Variable not defined")]
    [InlineData("M2.MG = 5", "Method or data member not found")]
    [InlineData("Set MS = c", "Variable not defined")]
    public async Task ModulePrivateSetterIsHidden(string statement, string message)
    {
        var run = () => RunModule(statement, PrivateSetters.Replace("PG", "MG").Replace("PS", "MS"));
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain(message);
        AssertDebugLog([]);
    }

    private Task RunModule(string statement, string module = ModuleProperties) => RunModulesAndClasses(
        "Dim c As New C1, o As Object\n" + statement, [("M2", module)], [("C1", ""), ("NoDefault", "")]);

    private const string NamedIndexes = """
        Public Property Get Two(ByVal a, Optional ByVal b = 7) As Variant
            Debug.Print "get" & a & "," & b
        End Property
        Public Property Let Two(ByVal a, Optional ByVal b = 7, ByVal v)
            Debug.Print "let" & a & "," & b & "=" & v
        End Property
        Public Property Set Two(ByVal a, Optional ByVal b = 7, ByVal v As Object)
            Debug.Print "set" & a & "," & b & "=" & TypeName(v)
        End Property
        """;

    public static TheoryData<string, string, string> NamedIndexCases => ForBothBindings(
        ("k.Two(a:=1, b:=2) = 5", "let1,2=5"),
        ("k.Two(b:=2, a:=1) = 5", "let1,2=5"),
        ("k.Two(a:=1) = 5", "let1,7=5"),
        ("Set k.Two(b:=2, a:=1) = c", "set1,2=C1"),
        ("v = k.Two(b:=2, a:=1)", "get1,2"));

    [Theory]
    [MemberData(nameof(NamedIndexCases))]
    public async Task ClassNamedIndex(string type, string statement, string expected)
    {
        await RunClass(type, statement, NamedIndexes);
        AssertDebugLog([expected]);
    }

    [Fact]
    public async Task ClassNamedIndexEarlyError()
    {
        var run = () => RunClass("C1", "On Error Resume Next\nk.Two(zz:=1) = 5", NamedIndexes);
        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Named argument not found");
        AssertDebugLog([]);
    }

    [Fact]
    public async Task ClassNamedIndexLateError()
    {
        await RunClass("Object", Trap("k.Two(zz:=1) = 5"), NamedIndexes);
        AssertDebugLog(["448", "Named argument not found"]);
    }

    [Theory]
    [InlineData("C1")]
    [InlineData("Object")]
    public async Task ClassParamArraySet(string type)
    {
        await RunClass(type, "Set k.PA(1, 2) = c", """
            Public Property Set PA(ParamArray a(), ByVal v As Object)
                Debug.Print CStr(UBound(a)) & ":" & a(0) & "," & a(1) & "=" & TypeName(v)
            End Property
            """);
        AssertDebugLog(["1:1,2=C1"]);
    }

    private const string FriendAccessors = """
        Friend Property Get Fr() As Variant
            Debug.Print "get"
        End Property
        Friend Property Let Fr(ByVal v As Variant)
            Debug.Print "let" & v
        End Property
        Friend Property Set FrS(ByVal v As Object)
            Debug.Print "set" & TypeName(v)
        End Property
        """;

    [Theory]
    [InlineData("k.Fr = 5", "let5")]
    [InlineData("Set k.FrS = c", "setC1")]
    [InlineData("v = k.Fr", "get")]
    public async Task FriendEarlyAccess(string statement, string expected)
    {
        await RunClass("C1", statement, FriendAccessors);
        AssertDebugLog([expected]);
    }

    [Theory]
    [InlineData("k.Fr = 5")]
    [InlineData("Set k.FrS = c")]
    [InlineData("v = k.Fr")]
    public async Task FriendLateAccess(string statement)
    {
        await RunClass("Object", Trap(statement), FriendAccessors);
        AssertDebugLog(["438", "Object doesn't support this property or method"]);
    }

    private Task RunClass(string type, string statement, string properties) => RunClasses($$"""
        Dim c As New C1, k As {{type}}, v As Variant, o As Object
        Set k = c
        {{statement}}
        """, ("C1", properties));

    private static TheoryData<string, string, string> ForBothBindings(params (string Statement, string Expected)[] cases)
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var (statement, expected) in cases)
        {
            rows.Add("C1", statement, expected);
            rows.Add("Object", statement, expected);
        }
        return rows;
    }

    private static string Trap(string statement) => $"On Error Resume Next\n{statement}\nDebug.Print CStr(Err.Number)\nDebug.Print Err.Description";
}
