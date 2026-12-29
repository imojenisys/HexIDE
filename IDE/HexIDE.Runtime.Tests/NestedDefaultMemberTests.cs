using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6, native and p-code, #9227 (2026-12-29). The later table supersedes the first probe's Variant assignment.
public class NestedDefaultMemberTests : BaseVBTestFixture
{
    private const string Holder = """
        Public Inner As Object
        Public Property Get Value() As Object
        Attribute Value.VB_UserMemId = 0
            Set Value = Inner
        End Property

        """;

    private const string Amount = """
        Public Property Get Value() As Integer
        Attribute Value.VB_UserMemId = 0
            Value = 5
        End Property

        """;

    private static readonly (string, string)[] Classes =
    [
        ("Amount", Amount), ("Holder", Holder), ("Plain", "Public N As Long\n"),
        ("Target", """
            Public Item As Variant
            Public N As Long
            Public Property Let P(ByVal x As Long)
                N = x
            End Property
            Public Function ReadNumber(ByVal x As Long) As Long
                ReadNumber = x
            End Function

            """),
    ];

    // In order: 5 at reads 1-4, Nothing at 1-3, a class without a default at 1 and 2, a Collection at 1 and 2.
    // 'ok' checks the result as well as Err. The last row names the object retained, without reading its value.
    private const string Typed = "ok ok ok 13 91 13 13 438 13 450 13";
    private const string Two = "ok ok 13 13 13 13 13 13 13 13 13";
    private const string Conversion = "ok ok ok ok 91 91 13 438 438 450 450";
    private const string Comparison = "ok ok ok ok 91 91 91 438 438 450 450";
    private const string One = "ok 13 13 13 13 13 13 13 13 13 13";
    private const string Arithmetic = "ok ok 13 13 13 13 13 438 13 438 13";
    private const string Refused = "13 13 13 13 13 13 13 13 13 13 13";
    private const string Stored = "Integer Amount Holder Holder Nothing Holder Holder Plain Holder Collection Holder";

    public static TheoryData<string, string, string, string, string> Uses()
    {
        var rows = new TheoryData<string, string, string, string, string>();
        void Add(string statement, string result, string declared, string variant)
        {
            string[] chains = ["5", ">5", ">>5", ">>>5", ">Nothing", ">>Nothing", ">>>Nothing", ">Plain", ">>Plain", ">Collection", ">>Collection"];
            foreach (var (type, answers) in new[] { ("Object", declared), ("Variant", variant) })
            {
                var expected = answers.Split(' ');
                for (var i = 0; i < chains.Length; i++)
                    rows.Add(statement, result, type, chains[i], expected[i]);
            }
        }

        // a. A typed destination or argument, including a declared array's subscript.
        Add("s = b", "s", Typed, Two);
        Add("n = ByNumber(b)", "n", Typed, Two);
        Add("ReDim z(b)", "UBound(z)", Typed, Two);
        Add("ReDim z(1 To b)", "UBound(z)", Typed, Two);
        Add("a(b) = 5", "a(5)", Typed, Two);
        Add("s = UCase$(b)", "s", Typed, Two);
        Add("s = Left$(b, 1)", "s", Typed, Two);
        Add("If b Like \"5\" Then n = 5", "n", Typed, Two);
        Add("t.P = b", "t.N", Typed, Two);
        Add("Select Case 5\nCase b\nn = 5\nEnd Select", "n", Typed, Two);
        // b. Conversions.
        Add("s = CStr(b)", "s", Conversion, Typed);
        Add("n = CLng(b)", "n", Conversion, Typed);
        Add("n = CInt(b)", "n", Conversion, Typed);
        // c. Comparisons, the selector and Hex/Oct.
        Add("If b = 5 Then n = 5", "n", Comparison, Comparison);
        Add("If 4 < b Then n = 5", "n", Comparison, Comparison);
        Add("Select Case b\nCase 5\nn = 5\nEnd Select", "n", Comparison, Comparison);
        Add("s = Hex$(b)", "s", Comparison, Comparison);
        Add("s = Oct(b)", "s", Comparison, Comparison);
        // d. Three reads even in a Variant.
        Add("s = Trim$(Str(b))", "s", Typed, Typed);
        Add("s = Trim$(Str$(b))", "s", Typed, Typed);
        Add("n = Asc(String$(1, b))", "n", Typed, Typed);
        // e. A condition, a Variant argument, or a Variant's array.
        Add("If b Then n = 5", "n", Two, Two);
        Add("s = UCase(b)", "s", Two, Two);
        Add("n = IIf(b, 5, 0)", "n", Two, Two);
        Add("n = Array(0, 1, 2, 3, 4, 5)(b)", "n", Two, Two);
        Add("v = Array(0, 1, 2, 3, 4, 5)\nn = v(b)", "n", Two, Two);
        // f. Just one read.
        Add("s = Format$(b)", "s", One, One);
        Add("n = Round(b)", "n", One, One);
        Add("n = CallByName(t, \"ReadNumber\", vbMethod, b)", "n", One, One);
        // Dir$ and CurDir$ take no object, not even one whose first read gives a value.
        Add("s = Dir$(b)", "s", Refused, Refused);
        Add("s = CurDir$(b)", "s", Refused, Refused);
        // g. Operators and the functions that read like them.
        Add("n = b + 1", "n - 1", Arithmetic, One);
        Add("n = -b", "-n", Arithmetic, One);
        Add("n = Abs(b)", "n", Arithmetic, One);
        Add("n = Fix(b)", "n", Arithmetic, One);
        // h. A Variant keeps what the first read gives.
        Add("v = b", "TypeName(v)", Stored, Stored);
        Add("r.Item = b", "TypeName(r.Item)", Stored, Stored);
        Add("items(0) = b", "TypeName(items(0))", Stored, Stored);
        Add("t.Item = b", "TypeName(t.Item)", Stored, Stored);
        Add("s = TypeName(FromObject(b))", "s", Stored, Stored);
        return rows;
    }

    [Theory]
    [MemberData(nameof(Uses))]
    public async Task The_use_decides_how_far_to_read(string statement, string result, string type, string chain, string expected)
    {
        var end = chain.TrimStart('>');
        var setup = end == "Nothing" ? "Set b = Nothing" : "Set b = New " + (end == "5" ? "Amount" : end);
        foreach (var step in chain.TakeWhile(c => c == '>'))
            setup += "\nSet h = New Holder: Set h.Inner = b: Set b = h";
        await RunClasses($"""
            Private Type Record
                Item As Variant
            End Type
            Sub Probe()
                Dim b As {type}, h As Holder, t As New Target, r As Record
                Dim s As String, n As Long, v As Variant, items(0) As Variant, z() As Long, a(5) As Long
                {setup}
                On Error GoTo Failed
                {statement}
                Debug.Print CStr({result})
                Exit Sub
            Failed:
                Debug.Print CStr(Err.Number)
            End Sub
            Function ByNumber(ByVal x As Long) As Long
                ByNumber = x
            End Function
            Function FromObject(ByVal x As {type}) As Variant
                FromObject = x
            End Function
            Probe

            """, Classes);
        AssertDebugLog([new Vb6Value(expected == "ok" ? "5" : expected)]);
    }

    [Theory]
    [InlineData("c(1)", 13)]
    [InlineData("GetObjectBack(h)", 0)]
    [InlineData("GetVariantBack(h)", 13)]
    [InlineData("objects(0)", 0)]
    [InlineData("variants(0)", 13)]
    [InlineData("t.Item", 13)]
    [InlineData("q.Item", 13)]
    public async Task Where_the_object_came_from_counts(string expression, int error)
    {
        await RunClasses($"""
            Dim h As New Holder, x As New Holder, c As New Collection, s As String
            Dim objects(0) As Object, variants(0) As Variant, t As New Target, q As Object
            Set x.Inner = New Amount: Set h.Inner = x
            c.Add h: Set objects(0) = h: Set variants(0) = h
            Set t.Item = h: Set q = t
            On Error Resume Next
            s = {expression}
            Debug.Print Err.Number, s
            Function GetObjectBack(ByVal o As Object) As Object
                Set GetObjectBack = o
            End Function
            Function GetVariantBack(ByVal o As Object) As Variant
                Set GetVariantBack = o
            End Function

            """, Classes);
        AssertDebugLog([new Vb6Value((long)error), new Vb6Value(error == 0 ? "5" : "")]);
    }

    // #9227 row h and docs/vb6-fidelity-oracle/class_terminate-lifecycle.md: the last reference releases the object.
    [Theory]
    [InlineData("v")]
    [InlineData("items(0)")]
    [InlineData("t.Item")]
    [InlineData("r.Item")]
    public async Task A_Variant_keeps_its_reference_after_the_statement(string target)
    {
        await RunClasses($"""
            Private Type Record
                Item As Variant
            End Type
            Sub Probe()
                Dim h As New Holder, v As Variant, items(0) As Variant, t As New Target, r As Record
                Set h.Inner = New Tracked
                {target} = h
                Set h.Inner = Nothing
                Debug.Print "held"
                Set {target} = Nothing
                Debug.Print "cleared"
            End Sub
            Probe

            """, [.. Classes, ("Tracked", "Private Sub Class_Terminate()\nDebug.Print \"gone\"\nEnd Sub\n")]);
        AssertDebugLog([new Vb6Value("held"), new Vb6Value("gone"), new Vb6Value("cleared")]);
    }

    [Fact]
    public async Task Print_to_a_file_reads_once()
    {
        var path = Path.GetTempFileName();
        try
        {
            await RunClasses($"""
                Dim h As New Holder
                Set h.Inner = New Amount
                Open "{path}" For Output As #1
                On Error Resume Next
                Print #1, h
                Debug.Print Err.Number
                Close #1

                """, Classes);
            AssertDebugLog([new Vb6Value(13L)]);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("Err", 0, "0")]
    [InlineData("App", 438, "")]
    public async Task A_library_object_at_the_end_of_the_chain(string name, int error, string expected)
    {
        await RunClasses($"Dim h As New Holder, s As String\nSet h.Inner = {name}\nOn Error Resume Next\ns = h\nDebug.Print Err.Number, s\n", Classes);
        AssertDebugLog([new Vb6Value((long)error), new Vb6Value(expected)]);
    }

    [Fact]
    public async Task Parentheses_read_once_before_the_assignment()
    {
        // #8106 and #9227: the parentheses take the first Holder, leaving three reads for the String.
        await RunClasses("""
            Dim h As New Holder, x As New Holder, y As New Holder, s As String
            Set h.Inner = x: Set x.Inner = y: Set y.Inner = New Amount
            s = (h)
            Debug.Print s

            """, Classes);
        AssertDebugLog([new Vb6Value("5")]);
    }

    private const string Self = """
        Public Reads As Long
        Public Property Get Value() As Object
        Attribute Value.VB_UserMemId = 0
            Reads = Reads + 1
            If Reads = 1000 Then Debug.Print Reads
            If Reads <= 1000 Then Set Value = Me
        End Property

        """;

    [Theory]
    [InlineData("s = b", 3, 2)]
    [InlineData("s = CStr(b)", 4, 3)]
    [InlineData("s = Str$(b)", 3, 3)]
    [InlineData("s = Environ$(b)", 3, 3)]
    [InlineData("s = CDate(b)", 3, 2)]
    [InlineData("s = CVErr(b)", 4, 3)]
    [InlineData("s = Mid(b, 1)", 2, 2)]
    [InlineData("s = Mid(\"abc\", b)", 3, 2)]
    [InlineData("s = Mid(\"abc\", 1, b)", 2, 2)]
    [InlineData("s = InStr(1, b, \"x\")", 2, 2)]
    [InlineData("s = InStr(\"xyz\", b)", 2, 2)]
    [InlineData("s = StrComp(b, \"xyz\")", 2, 2)]
    [InlineData("s = Split(\"xyz\", b)(0)", 2, 2)]
    [InlineData("s = CDec(b)", 2, 2)]
    [InlineData("s = Year(b)", 2, 2)]
    [InlineData("s = DateAdd(\"d\", 1, b)", 2, 2)]
    [InlineData("s = DateDiff(\"d\", 1, b)", 2, 2)]
    [InlineData("s = DatePart(\"d\", b)", 2, 2)]
    [InlineData("s = Error$(b)", 2, 2)]
    [InlineData("s = Switch(b, 1)", 2, 2)]
    [InlineData("s = Rnd(b)", 2, 2)]
    [InlineData("s = FormatNumber(b)", 1, 1)]
    [InlineData("s = Left(\"xyz\", b)", 3, 2)]
    [InlineData("s = VBA.Left$(b, 1)", 3, 2)]
    [InlineData("Randomize b", 2, 2)]
    [InlineData("If b Then s = \"yes\"", 2, 2)]
    [InlineData("s = Format$(b)", 1, 1)]
    [InlineData("s = b + 1", 2, 1)]
    public async Task Each_read_runs_the_member(string use, int declared, int variant)
    {
        await RunClasses($"""
            Dim b As Object, v As Variant, s As String
            Set b = New Counter: Set v = New Counter
            On Error Resume Next
            {use}
            Debug.Print Err.Number, b.Reads
            Err.Clear
            {System.Text.RegularExpressions.Regex.Replace(use, @"\bb\b", "v")}
            Debug.Print Err.Number, v.Reads

            """, ("Counter", Self));
        AssertDebugLog([new Vb6Value(13L), new Vb6Value((long)declared), new Vb6Value(13L), new Vb6Value((long)variant)]);
    }

    [Theory]
    [InlineData("b = 5")]
    [InlineData("Hex(b)")]
    public async Task A_member_that_never_gives_a_value_stops_after_a_thousand_reads(string expression)
    {
        var run = () => RunClasses($"Dim b As New Counter, r\nOn Error Resume Next\nr = {expression}\n", ("Counter", Self));
        (await run.Should().ThrowAsync<NotImplementedException>()).WithMessage("*1000*#9227*");
        AssertDebugLog([new Vb6Value(1000L)]);
    }
}
