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
    [InlineData("CVar(h)", 13)]
    [InlineData("CVar(o)", 13)] // declared As Object, and in a Variant after CVar
    [InlineData("Trim$(CVar(o))", 13)]
    [InlineData("CVar(p) + 1 - 1", 13)] // one read, and it gives an object
    [InlineData("CVar(p)", 0)]
    [InlineData("(v)", 13)]
    [InlineData("Trim$((v))", 13)]
    [InlineData("VBA.Left$((v), 1)", 13)]
    [InlineData("CStr((v))", 0)] // three reads, and none by the parentheses
    [InlineData("CStr((w))", 13)]
    [InlineData("CLng((w))", 13)]
    [InlineData("Left(\"55555\", (v))", 13)]
    [InlineData("Space((v))", 13)]
    [InlineData("String$((v), \"x\")", 13)]
    [InlineData("Val((v))", 13)]
    [InlineData("InStr(\"xxxx5\", (v))", 13)]
    [InlineData("Replace(\"x\", \"x\", (v))", 13)]
    [InlineData("Trim((v))", 0)] // these take a Variant, so the parentheses read once and they twice
    [InlineData("IIf((v), 5, 0)", 0)]
    [InlineData("Mid$(\"xxxx5\", 5, (v))", 0)]
    [InlineData("Trim$((h))", 0)]
    [InlineData("Trim$((o))", 0)]
    public async Task Where_the_object_came_from_counts(string expression, int error)
    {
        await RunClasses($"""
            Dim h As New Holder, x As New Holder, c As New Collection, s As String
            Dim objects(0) As Object, variants(0) As Variant, t As New Target, q As Object, v As Variant, w As Variant, y As New Holder, o As Object, p As Object
            Set x.Inner = New Amount: Set h.Inner = x
            c.Add h: Set objects(0) = h: Set variants(0) = h
            Set t.Item = h: Set q = t: Set v = h: Set o = h: Set p = x
            Set y.Inner = h: Set w = y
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

    // #9227, round 3. The last Box counts its reads even where the function would give the same
    // answer for an object as for 5. Each chain is just long enough, or one too long.
    private Task ParenthesizedVariant(int length, string code) => RunClasses(VariantChain(length, code), ("Box", Box));

    internal static string VariantChain(int length, string code) => $"""
        Dim tail As New Box, h As Box, v As Variant, i As Integer, r As Variant, a(5) As Long
        tail.Item = 5: Set v = tail
        For i = 2 To {length}
            Set h = New Box: Set h.Item = v: Set v = h
        Next
        {code}

        """;

    [Theory]
    [InlineData("Trim((v))", 3)]
    [InlineData("LTrim((v))", 3)]
    [InlineData("RTrim((v))", 3)]
    [InlineData("UCase((v))", 3)]
    [InlineData("LCase((v))", 3)]
    [InlineData("Left((v), 1)", 3)]
    [InlineData("Right((v), 1)", 3)]
    [InlineData("Mid((v), 1)", 3)]
    [InlineData("Mid(\"abcdef\", 1, (v))", 3)]
    [InlineData("Mid$(\"abcdef\", 1, (v))", 3)]
    [InlineData("Str((v))", 4)]
    [InlineData("Str$((v))", 4)]
    [InlineData("Format((v))", 2)]
    [InlineData("Format$((v))", 2)]
    [InlineData("Format(7, (v))", 1)]
    [InlineData("Format$(7, (v))", 1)]
    [InlineData("FormatNumber((v))", 2)]
    [InlineData("FormatPercent((v))", 2)]
    [InlineData("FormatCurrency((v))", 2)]
    [InlineData("FormatDateTime((v))", 2)]
    [InlineData("Round((v))", 2)]
    [InlineData("StrConv((v), 1)", 3)]
    [InlineData("Split(\"a5b\", (v))(0)", 3)]
    [InlineData("String$(1, (v))", 4)]
    [InlineData("Error((v))", 3)]
    [InlineData("Error$((v))", 3)]
    [InlineData("Environ$((v))", 4)]
    [InlineData("CDec((v))", 3)]
    [InlineData("CVDate((v))", 3)]
    [InlineData("Year((v))", 3)]
    [InlineData("Month((v))", 3)]
    [InlineData("Day((v))", 3)]
    [InlineData("Hour((v))", 3)]
    [InlineData("Weekday((v))", 3)]
    [InlineData("DateAdd(\"d\", 1, (v))", 3)]
    [InlineData("DateAdd(Date:=(v), Number:=1, Interval:=\"d\")", 3)]
    [InlineData("DateDiff(\"d\", (v), 1)", 3)]
    [InlineData("DateDiff(\"d\", 1, (v))", 3)]
    [InlineData("DatePart(\"d\", (v))", 3)]
    [InlineData("Partition((v), 0, 9, 1)", 3)]
    [InlineData("Rnd((v))", 3)]
    [InlineData("IIf((v), 5, 0)", 3)]
    [InlineData("TypeName(IIf(True, (v), 1))", 1)] // what-parentheses-give-of-an-object.md, #8155
    [InlineData("Switch((v), 5)", 3)]
    [InlineData("TypeName(Switch(True, (v)))", 1)]
    [InlineData("IsNull((v))", 2)]
    [InlineData("IsNumeric((v))", 2)]
    [InlineData("VarType((v))", 2)]
    [InlineData("TypeName((v))", 1)]
    // These weren't asked in round 3. Keep the reads they already share with their neighbours.
    [InlineData("Minute((v))", 3)]
    [InlineData("Second((v))", 3)]
    [InlineData("String(1, (v))", 3)]
    [InlineData("Environ((v))", 4)]
    [InlineData("IsEmpty((v))", 2)]
    [InlineData("IsError((v))", 2)]
    [InlineData("IsDate((v))", 2)]
    [InlineData("IsArray((v))", 2)]
    [InlineData("IsObject((v))", 1)]
    [InlineData("IsMissing((v))", 1)]
    public async Task Parentheses_read_once_before_the_function(string call, int length)
    {
        // Rnd(0) repeats the last number (docs/vb6-fidelity-oracle/verified-findings.md).
        var expected = call == "Rnd((v))" ? "Rnd(0)" : call.Replace("(v)", "5");
        await ParenthesizedVariant(length, $"Debug.Print {call} = {expected}, tail.Reads");
        AssertDebugLog([new Vb6Value(true), new Vb6Value(1L)]);
    }

    [Theory]
    [InlineData("r = LenB((v))", 3)]
    [InlineData("r = StrComp((v), \"5\")", 3)]
    [InlineData("r = StrComp(\"5\", (v))", 3)]
    [InlineData("r = Split((v))(0)", 3)]
    [InlineData("r = Log((v))", 3)]
    [InlineData("r = Sin((v))", 3)]
    [InlineData("r = Atn((v))", 3)]
    [InlineData("r = DateAdd(\"d\", (v), 1)", 3)]
    [InlineData("r = DateAdd(Interval:=\"d\", Date:=1, Number:=(v))", 3)]
    [InlineData("r = DateSerial(2000, (v), 1)", 3)]
    [InlineData("r = TimeSerial(1, (v), 1)", 3)]
    [InlineData("r = MonthName((v))", 3)]
    [InlineData("r = WeekdayName((v))", 3)]
    [InlineData("r = Choose((v), 1, 2, 3, 4, 5)", 3)]
    [InlineData("r = CVErr((v))", 4)]
    [InlineData("r = Abs((v))", 2)]
    [InlineData("r = Int((v))", 2)]
    [InlineData("r = Fix((v))", 2)]
    [InlineData("r = Mid(\"abcdef\", (v))", 3)]
    [InlineData("r = Round(1, (v))", 3)]
    [InlineData("r = a((v))", 3)]
    [InlineData("a((v)) = 5", 3)]
    [InlineData("r = Array(0, 1, 2, 3, 4, 5)\nr((v)) = 5", 3)]
    [InlineData("r = Array(0, 1, 2, 3, 4, 5)((v))", 3)]
    [InlineData("Array(0, 1, 2, 3, 4, 5)((v)) = 5", 3)]
    [InlineData("r = Split(\"a b c d e f\")((v))", 3)]
    public async Task Parentheses_leave_the_object_for_the_function_or_subscript(string statement, int length)
    {
        await ParenthesizedVariant(length, $"""
            On Error Resume Next
            {statement}
            Debug.Print Err.Number, tail.Reads
            """);
        AssertDebugLog([new Vb6Value(13L), new Vb6Value(0L)]);
    }

    // With `VBA.` in front, VB6 calls the library's function, whose parameter is a Variant, where it converts the argument of a bare CLng, Abs or
    // Len itself. So the parentheses read once more, and an object As Object reads like one in a Variant (measured in 104 uses, #9227).
    [Theory]
    [MemberData(nameof(LibraryConversions))]
    [InlineData("VBA.CDate(o)", 2, 0)]
    [InlineData("VBA.CDate(o)", 3, 13)]
    [InlineData("VBA.CDate((v))", 3, 0)]
    [InlineData("VBA.CDate((v))", 4, 13)]
    [InlineData("VBA.Len(o)", 3, 13)]
    [InlineData("VBA.Len((v))", 3, 0)]
    [InlineData("VBA.LenB(o)", 3, 13)]
    [InlineData("VBA.LenB((v))", 3, 0)]
    [InlineData("VBA.StrComp((v), \"5\")", 3, 0)]
    [InlineData("VBA.StrComp(\"5\", (v))", 3, 0)]
    [InlineData("VBA.InStr((v), \"5\")", 3, 0)]
    [InlineData("VBA.InStr(\"15\", (v))", 3, 0)]
    [InlineData("VBA.Abs(v)", 2, 0)]
    [InlineData("VBA.Abs(v)", 3, 13)]
    [InlineData("VBA.Abs((v))", 3, 0)]
    [InlineData("VBA.Abs((v))", 4, 13)]
    [InlineData("VBA.Int(v)", 2, 0)]
    [InlineData("VBA.Int((v))", 3, 0)]
    [InlineData("VBA.Fix(v)", 2, 0)]
    [InlineData("VBA.Fix((v))", 3, 0)]
    [InlineData("VBA.Sgn(o)", 1, 0)]
    [InlineData("VBA.Sgn(o)", 2, 13)]
    [InlineData("VBA.Sgn(v)", 2, 13)]
    [InlineData("VBA.Sgn((v))", 2, 0)]
    [InlineData("VBA.Sgn((v))", 3, 13)]
    // Declared with a type of its own there too, so nothing is read by the parentheses.
    [InlineData("VBA.Space((v))", 2, 0)]
    [InlineData("VBA.Space((v))", 3, 13)]
    [InlineData("VBA.Trim$((v))", 3, 13)]
    [InlineData("VBA.Trim((v))", 3, 0)]
    [InlineData("String(2, v)", 3, 0)]
    [InlineData("String(2, v)", 4, 13)]
    [InlineData("String(2, (v))", 4, 0)]
    // The library's module in between changes nothing.
    [InlineData("VBA.Strings.Space((v))", 3, 13)]
    [InlineData("VBA.Strings.Trim$((v))", 3, 13)]
    [InlineData("VBA.Strings.Len((v))", 3, 0)]
    [InlineData("VBA.Conversion.CLng(o)", 4, 13)]
    [InlineData("VBA.Math.Abs(v)", 2, 0)]
    public async Task The_library_in_front_takes_a_Variant(string expression, int length, int error)
    {
        await ParenthesizedVariant(length, $"""
            Dim o As Object
            Set o = v
            On Error Resume Next
            r = {expression}
            Debug.Print Err.Number
            """);
        AssertDebugLog([new Vb6Value((long)error)]);
    }

    public static TheoryData<string, int, int> LibraryConversions()
    {
        var rows = new TheoryData<string, int, int>();
        foreach (var name in new[] { "CBool", "CByte", "CCur", "CDbl", "CInt", "CSng", "CVErr", "CStr", "CLng" })
        {
            rows.Add($"VBA.{name}(o)", 3, 0);
            rows.Add($"VBA.{name}(o)", 4, 13);
            rows.Add($"VBA.{name}((v))", 4, 0);
            rows.Add($"{name}(o)", 4, 0);
            rows.Add($"{name}((v))", 4, 13);
        }
        return rows;
    }

    // What the parentheses read is Nothing: 91 with the library in front, and 13 for a bare Abs (measured, #9227).
    [Theory]
    [InlineData("VBA.Abs((v))", 91)]
    [InlineData("VBA.Int((v))", 91)]
    [InlineData("VBA.Fix((v))", 91)]
    [InlineData("VBA.Sgn((v))", 91)]
    [InlineData("VBA.CLng((v))", 91)]
    [InlineData("VBA.Abs(v)", 13)]
    [InlineData("VBA.Sgn(v)", 13)]
    [InlineData("VBA.CLng(v)", 91)]
    [InlineData("Abs((v))", 13)]
    [InlineData("VBA.Round((v))", 13)]
    [InlineData("FormatNumber((v))", 13)]
    [InlineData("FormatPercent((v))", 13)]
    [InlineData("FormatCurrency((v))", 13)]
    [InlineData("FormatDateTime((v))", 13)]
    [InlineData("String(2, (v))", 91)]
    public async Task The_library_in_front_and_an_object_that_gives_Nothing(string expression, int error)
    {
        await RunClasses($"""
            Dim h As New Box, v As Variant, r As Variant
            Set h.Item = Nothing: Set v = h
            On Error Resume Next
            r = {expression}
            Debug.Print Err.Number
            """, ("Box", Box));
        AssertDebugLog([new Vb6Value((long)error)]);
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

    // #9227, round 2. Count even a read whose result the operator discards.
    internal const string Box = """
        Public Item As Variant
        Public Reads As Long
        Public Property Get Value() As Variant
        Attribute Value.VB_UserMemId = 0
            Reads = Reads + 1
            If IsObject(Item) Then Set Value = Item Else Value = Item
        End Property

        """;

    public static TheoryData<string, string, string, int> DirectoryArguments()
    {
        var rows = new TheoryData<string, string, string, int>();
        foreach (var name in new[] { "Dir", "Dir$", "CurDir", "CurDir$" })
        {
            foreach (var type in new[] { "Box", "Object", "Variant" })
            {
                rows.Add(name, type, name.StartsWith("Cur", StringComparison.Ordinal) ? "x.Item = \"\"" : "x.Item = \"a.txt\"", 0);
                rows.Add(name, type, "x.Item = 5", 13);
                rows.Add(name, type, "x.Item = Empty", 13);
                rows.Add(name, type, "x.Item = Null", 13);
                rows.Add(name, type, "Set x.Item = Nothing", 13);
                rows.Add(name, type, "Set x.Item = New Amount", 13);
            }
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(DirectoryArguments))]
    public async Task A_directory_argument_reads_once_and_needs_text(string name, string type, string setup, int error)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Join(folder.FullName, "a.txt"), "");
            await RunClasses($"""
                ChDir "{folder.FullName}"
                Dim x As New Box, b As {type}, s As String
                {setup}
                Set b = x
                On Error Resume Next
                s = {name}(b)
                Debug.Print Err.Number, x.Reads, s

                """, ("Box", Box), ("Amount", Amount));
            var expected = name.StartsWith("Cur", StringComparison.Ordinal) ? folder.FullName : "a.txt";
            AssertDebugLog([new Vb6Value((long)error), new Vb6Value(1L), new Vb6Value(error == 0 ? expected : "")]);
        }
        finally { folder.Delete(recursive: true); }
    }

    [Theory]
    [InlineData("Dir(5)")]
    [InlineData("Dir(Null)")]
    [InlineData("Dir$(n)")]
    [InlineData("Dir(v)")]
    [InlineData("Dir$(e)")]
    [InlineData("CurDir(5)")]
    [InlineData("CurDir$(n)")]
    [InlineData("CurDir(v)")]
    [InlineData("CurDir$(e)")]
    [InlineData("CurDir(Null)")]
    public async Task A_directory_argument_needs_text_even_without_an_object(string call)
    {
        await Run($"""
            Dim n As Long, v, e, s As String
            n = 5: v = 5
            On Error Resume Next
            s = {call}
            Debug.Print Err.Number
            """);
        AssertDebugLog([new Vb6Value(13L)]);
    }

    public static TheoryData<string, string, string, int, int> BesideNull()
    {
        var rows = new TheoryData<string, string, string, int, int>();
        foreach (var op in new[] { "+", "-", "*", "/" })
        {
            void Add(string setup, int error, int reads, bool asClass = true)
            {
                if (asClass) rows.Add(op, "Box", setup, error, reads);
                rows.Add(op, "Object", setup, error, reads);
                rows.Add(op, "Variant", setup, 0, 0);
            }
            Add("x.Item = 5", 0, 1);
            Add("Set x.Item = Nothing", 0, 1);
            Add("Set x.Item = New Plain", 0, 1);
            Add("Set x.Item = New Counter", 0, 1);
            Add("x.Item = CVErr(5)", 13, 1);
            Add("x.Item = Array(5)", 13, 1);
            Add("x.Item = \"x\"", op == "+" ? 0 : 13, 1);
            Add("Set b = Nothing", 91, 0, asClass: false);
            Add("Set b = New Plain", 438, 0, asClass: false);
            Add("Set b = New Collection", 450, 0, asClass: false);
            Add("Set b = New Fails", 1000, 0, asClass: false);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(BesideNull))]
    public async Task Beside_Null_only_a_declared_object_is_read(string op, string type, string setup, int error, int reads)
    {
        await RunClasses($"""
            Dim x As New Box, b As {type}, r
            Set b = x
            {setup}
            On Error Resume Next
            r = b {op} Null
            Debug.Print Err.Number, IsNull(r), x.Reads
            Err.Clear: r = 7: x.Reads = 0
            r = Null {op} b
            Debug.Print Err.Number, IsNull(r), x.Reads

            """, ("Box", Box), ("Counter", Self), ("Plain", "Public N As Long\n"), ("Fails", """
                Public Property Get Value() As Variant
                Attribute Value.VB_UserMemId = 0
                    Err.Raise 1000
                End Property

                """));
        Vb6Value[] answer = [new((long)error), new(error == 0), new((long)reads)];
        AssertDebugLog([.. answer, .. answer]);
    }

    [Theory]
    [InlineData("b + CVErr(5)")]
    [InlineData("CVErr(5) + b")]
    public async Task Beside_an_Error_value_the_object_in_a_Variant_is_skipped(string expression)
    {
        await RunClasses($"""
            Dim b As Variant, r
            Set b = New Counter
            On Error Resume Next
            r = {expression}
            Debug.Print Err.Number, b.Reads

            """, ("Counter", Self));
        AssertDebugLog([new Vb6Value(13L), new Vb6Value(0L)]);
    }

    [Theory]
    [InlineData("Null", true, 0)]
    [InlineData("1", false, 1)]
    public async Task Deciding_whether_to_read_the_object_evaluates_the_other_operand_once(string result, bool isNull, int reads)
    {
        await RunClasses($"""
            Dim x As New Box, b, r
            x.Item = 5: Set b = x
            r = b + Other()
            Debug.Print IsNull(r), x.Reads
            Function Other() As Variant
                Debug.Print "other"
                Other = {result}
            End Function

            """, ("Box", Box));
        AssertDebugLog([new Vb6Value("other"), new Vb6Value(isNull), new Vb6Value((long)reads)]);
    }

    // Compare with the same call on the value itself, including results that depend on the program's locale.
    [Theory]
    [InlineData("Space(@)", "5")]
    [InlineData("Chr(@)", "65")]
    [InlineData("Asc(@)", "\"abc\"")]
    [InlineData("AscW(@)", "\"abc\"")]
    [InlineData("LenB(@)", "\"abc\"")]
    [InlineData("StrReverse(@)", "\"abc\"")]
    [InlineData("InStrRev(@, \"b\")", "\"abc\"")]
    [InlineData("Replace(@, \"a\", \"x\")", "\"abc\"")]
    [InlineData("Split(@, \",\")(0)", "\"a,b\"")]
    [InlineData("RGB(@, 2, 3)", "5")]
    [InlineData("QBColor(@)", "5")]
    [InlineData("Sgn(@)", "-5")]
    [InlineData("Exp(@)", "5")]
    [InlineData("MonthName(@)", "5")]
    [InlineData("WeekdayName(@)", "5")]
    [InlineData("DateValue(@)", "\"1/1/2000\"")]
    [InlineData("TimeValue(@)", "\"12:34\"")]
    [InlineData("Environ(@)", "\"PATH\"")]
    [InlineData("LTrim(@)", "\"  abc\"")]
    [InlineData("Mid$(\"abcdef\", 1, @)", "5")]
    public async Task A_function_reads_the_value_at_the_end_of_the_chain(string call, string value)
    {
        await RunClasses($"""
            Dim x As New Box, h As New Holder, b As Object, v
            x.Item = {value}
            Set h.Inner = x: Set b = h: Set v = h
            Debug.Print {call.Replace("@", "b")} = {call.Replace("@", value)}
            Debug.Print {call.Replace("@", "v")} = {call.Replace("@", value)}

            """, ("Box", Box), ("Holder", Holder));
        AssertDebugLog([new Vb6Value(true), new Vb6Value(true)]);
    }

    [Theory]
    [InlineData("Object")]
    [InlineData("Variant")]
    public async Task File_names_and_Dir_attributes_read_through_a_chain(string type)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            File.WriteAllText(Path.Join(folder.FullName, "a.txt"), "abc");
            await RunClasses($"""
                Dim x As New Box, h As New Holder, b As {type}
                Set h.Inner = x: Set b = h
                x.Item = "{folder.FullName}"
                ChDir b
                x.Item = "a.txt"
                Debug.Print FileLen(b), GetAttr(b) = GetAttr("a.txt"), FileDateTime(b) = FileDateTime("a.txt")
                Open b For Input As #1
                Debug.Print LOF(1)
                Close #1
                Name b As "b.txt"
                x.Item = 0
                Debug.Print Dir$("b.txt", b)

                """, ("Box", Box), ("Holder", Holder));
            AssertDebugLog([new Vb6Value(3L), new Vb6Value(true), new Vb6Value(true), new Vb6Value(3L), new Vb6Value("b.txt")]);
        }
        finally { folder.Delete(recursive: true); }
    }

    // docs/vb6-fidelity-oracle/loadpicture-file-kinds-and-file-errors.md, "Every way of naming no file".
    [Fact]
    public async Task LoadPicture_reads_a_text_name_once()
    {
        await RunClasses("""
            Dim x As New Box, p As Object
            x.Item = ""
            Set p = LoadPicture(x)
            Debug.Print p.Type, x.Reads

            """, ("Box", Box));
        AssertDebugLog([new Vb6Value((short)0), new Vb6Value(1L)]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("b")]
    [InlineData("v")]
    public async Task LoadPicture_takes_a_number_as_a_file_name(string argument)
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            await RunClasses($"""
                ChDir "{folder.FullName}"
                Dim x As New Box, b As Object, v, p As Object
                x.Item = 0: Set b = x: Set v = x
                On Error Resume Next
                Set p = LoadPicture({argument})
                Debug.Print Err.Number, Err.Description

                """, ("Box", Box));
            AssertDebugLog([new Vb6Value(53L), new Vb6Value("File not found: '0'")]);
        }
        finally { folder.Delete(); }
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
    [InlineData("s = Environ(b)", 3, 3)]
    [InlineData("s = LTrim(b)", 2, 2)]
    [InlineData("s = Mid$(\"abc\", 1, b)", 2, 2)]
    [InlineData("s = Dir(b)", 1, 1)]
    [InlineData("s = Dir$(b)", 1, 1)]
    [InlineData("s = CurDir(b)", 1, 1)]
    [InlineData("s = CurDir$(b)", 1, 1)]
    [InlineData("s = Dir(\"a.txt\", b)", 3, 2)]
    [InlineData("s = Dir$(\"a.txt\", b)", 3, 2)]
    [InlineData("s = FileLen(b)", 3, 2)]
    [InlineData("s = GetAttr(b)", 3, 2)]
    [InlineData("s = FileDateTime(b)", 3, 2)]
    [InlineData("Open b For Input As #1", 3, 2)]
    [InlineData("ChDir b", 3, 2)]
    [InlineData("Name b As \"b.txt\"", 3, 2)]
    [InlineData("s = Space(b)", 3, 2)]
    [InlineData("s = Chr(b)", 3, 2)]
    [InlineData("s = Asc(b)", 3, 2)]
    [InlineData("s = AscW(b)", 3, 2)]
    [InlineData("s = LenB(b)", 3, 2)]
    [InlineData("s = StrReverse(b)", 3, 2)]
    [InlineData("s = InStrRev(b, \"x\")", 3, 2)]
    [InlineData("s = Replace(b, \"a\", \"x\")", 3, 2)]
    [InlineData("s = Split(b)(0)", 3, 2)]
    [InlineData("s = RGB(b, 2, 3)", 3, 2)]
    [InlineData("s = QBColor(b)", 3, 2)]
    [InlineData("s = Sgn(b)", 3, 2)]
    [InlineData("s = Exp(b)", 3, 2)]
    [InlineData("s = MonthName(b)", 3, 2)]
    [InlineData("s = WeekdayName(b)", 3, 2)]
    [InlineData("s = DateValue(b)", 3, 2)]
    [InlineData("s = TimeValue(b)", 3, 2)]
    [InlineData("Set p = LoadPicture(b)", 1, 1)]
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
    [InlineData("s = Error(b)", 2, 2)]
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
            Dim b As Object, v As Variant, s As String, p As Object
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
