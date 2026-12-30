using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// #9233, VB6 SP6 native and p-code, and rows a and e of a-default-member-that-gives-an-object-where-a-value-is-wanted.md.
public class DefaultMemberInMorePlacesTests : BaseVBTestFixture
{
    private const string Amount = """
        Public Given As Variant
        Public Property Get Value() As Variant
        Attribute Value.VB_UserMemId = 0
            Module1.Reads = Module1.Reads + 1
            If IsObject(Given) Then Set Value = Given Else Value = Given
        End Property

        """;

    private static readonly (string, string)[] Classes = [("Amount", Amount), ("Plain", "Public Tag As Long\n")];

    private const string GoTo = "On @ GoTo Done, Done, Done, Done, Fifth\nGoTo Done\nFifth:\nr = 5\nDone:";
    private const string GoSub = "On @ GoSub Other, Other, Other, Other, Fifth\nGoTo Done\nOther:\nReturn\nFifth:\nr = 5\nReturn\nDone:";

    public static TheoryData<string, string, string, int, string, int, int> ValueUses()
    {
        var rows = new TheoryData<string, string, string, int, string, int, int>();
        foreach (var (use, result, reads) in new[]
        {
            ("r = Join(Array(@, 1), \",\")", "5,1", 2),
            ("r = Format(7, @)", "5", 2),
            ("r = Format$(7, @)", "5", 2),
            (GoTo, "5", 3), (GoSub, "5", 3),
            ("Seek #1, @\nr = Seek(1)", "5", 3),
            ("Print #2, Tab(@); 1", "     1 ", 3),
            ("Print #2, Spc(@); 1", "      1 ", 3),
            ("r = Printer.TextWidth(@) > 0", "True", 3),
            ("r = Printer.TextHeight(@) > 0", "True", 3),
        })
        foreach (var holder in new[] { "Object", "Variant", "Amount", "Collection item" })
        {
            var limit = holder is "Variant" or "Collection item" ? 2 : reads;
            var firstError = limit == 2 ? 13 : 91;
            for (var depth = 1; depth <= 3; depth++)
                rows.Add(use, result, holder, depth, "5", depth <= limit ? 0 : 13, Math.Min(depth, limit));
            rows.Add(use, result, holder, 1, "Nothing", firstError, 1);
            rows.Add(use, result, holder, 1, "New Plain", limit == 2 ? 13 : 438, 1);
            rows.Add(use, result, holder, 1, "New Collection", limit == 2 ? 13 : 450, 1);
            rows.Add(use, result, holder, 2, "Nothing", 13, 2);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(ValueUses))]
    public async Task Value_uses_read_the_measured_chain(string use, string result, string holder, int depth, string given, int error, int reads)
    {
        var file = use.StartsWith("Seek", StringComparison.Ordinal) || use.StartsWith("Print #", StringComparison.Ordinal)
            ? Path.GetTempFileName() : null;
        try
        {
            if (file is not null)
                File.WriteAllText(file, "123456789");
            var prints = use.StartsWith("Print #", StringComparison.Ordinal);
            var (opening, closing) = prints ? ($"Open \"{file}\" For Output As #2", $"""
                Close #2
                Open "{file}" For Input As #2
                If Not EOF(2) Then Line Input #2, r
                Close #2
                """) : file is not null ? ($"Open \"{file}\" For Input As #1", "Close #1") : ("", "");
            await RunClasses($"""
                Public Reads As Long
                Dim a As {HolderType(holder)}, h As Amount, inner As Amount, held As New Collection
                Dim r As String, e As Long
                {MakeChain("inner", depth, given)}
                Set a = inner
                held.Add inner
                {opening}
                On Error Resume Next
                {use.Replace("@", Reference(holder))}
                e = Err.Number
                {closing}
                Debug.Print e, Reads, r

                """, Classes);

            debug.Select(v => v.Value).Take(2).Should().Equal((long)error, (long)reads);
            if (error == 0)
                debug[2].Value.Should().Be(result);
        }
        finally
        {
            if (file is not null)
                File.Delete(file);
        }
    }

    public static TheoryData<string, string, string> CollectionUses()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var holder in new[] { "Object", "Variant", "Amount", "Collection item" })
        foreach (var (use, result) in new[] { ("r = c(@)", "4"), ("r = c.Item(@)", "4"), ("c.Remove @\nr = c(5) & \":\" & c.Count", "5:9") })
            rows.Add(holder, use, result);
        return rows;
    }

    [Theory]
    [MemberData(nameof(CollectionUses))]
    public async Task A_Collection_index_reads_once(string holder, string use, string result)
    {
        await RunCollection(holder, use, "5");
        AssertDebugLog([new(0L), new(1L), new(result)]);
    }

    [Theory]
    [InlineData("r = c(@)")]
    [InlineData("r = c.Item(@)")]
    [InlineData("c.Remove @")]
    public async Task A_Collection_index_rejects_objects_that_have_no_value(string use)
    {
        await RunClasses($"""
            Public Reads As Long
            Dim c As New Collection, a As Object, r
            c.Add 1
            On Error Resume Next
            Set a = Nothing
            {use.Replace("@", "a")}
            Debug.Print Err.Number
            Err.Clear
            Set a = New Plain
            {use.Replace("@", "a")}
            Debug.Print Err.Number
            Err.Clear
            Set a = New Collection
            {use.Replace("@", "a")}
            Debug.Print Err.Number, c.Count
            """, Classes);

        AssertDebugLog([new(13L), new(13L), new(13L), new(1L)]);
    }

    [Theory]
    [InlineData("r = c(@)")]
    [InlineData("r = c.Item(@)")]
    [InlineData("c.Remove @")]
    public async Task A_nested_Collection_index_has_no_measured_answer(string use)
    {
        var run = () => RunCollection("Variant", use, "New Amount");
        (await run.Should().ThrowAsync<NotImplementedException>()).WithMessage("*#9233*");
    }

    [Fact]
    public async Task A_Collection_reads_an_index_that_gives_a_key_or_Nothing()
    {
        // #9233 specifies the key conversion by analogy with a TextBox (#8112), and 13 where VB6 crashes on Nothing.
        await RunClasses("""
            Public Reads As Long
            Dim c As New Collection, a As New Amount, r As String
            c.Add 4, "k"
            On Error Resume Next
            a.Given = "k"
            r = c(a)
            Debug.Print r, Reads
            Set a.Given = Nothing
            r = c(a)
            Debug.Print Err.Number, Reads, r
            Err.Clear
            c.Remove "k"
            Set a = New Amount
            a.Given = 1
            r = c(a)
            Debug.Print Err.Number, Reads
            """, Classes);

        AssertDebugLog([new("4"), new(1L), new(13L), new(2L), new("4"), new(5L), new(3L)]);
    }

    private Task RunCollection(string holder, string use, string given) => RunClasses($"""
        Public Reads As Long
        Dim a As {HolderType(holder)}, inner As Amount, h As Amount, held As New Collection, c As New Collection
        Dim r As String, i As Long
        For i = 0 To 9
            c.Add i
        Next
        {MakeChain("inner", 1, given)}
        Set a = inner
        held.Add inner
        On Error Resume Next
        {use.Replace("@", Reference(holder))}
        Debug.Print Err.Number, Reads, r

        """, Classes);

    [Fact]
    public async Task Join_reads_each_original_element_in_order_and_leaves_the_array_alone()
    {
        // The snapshot and evaluation order are the #9233 design decision. The changing getter replaces a later slot.
        await RunClasses("""
            Public Reads As Long, Values(0 To 2) As Variant
            Dim a As New Amount, change As New ChangesArray, plain As New Plain, r As String
            a.Given = 5
            Set Values(0) = change: Set Values(1) = a: Set Values(2) = a
            r = Join(Values, ",")
            Debug.Print r, Reads, IsObject(Values(0)), Values(1), IsObject(Values(2))
            Reads = 0
            Set Values(0) = a: Set Values(1) = a: Set Values(2) = plain
            On Error Resume Next
            r = Join(Values, ",")
            Debug.Print Err.Number, Reads, r
            """, [.. Classes, ("ChangesArray", """
                Public Property Get Value() As Integer
                Attribute Value.VB_UserMemId = 0
                    Module1.Values(1) = 8
                    Value = 5
                End Property
                """)]);

        AssertDebugLog([new("5,5,5"), new(2L), new(true), new((short)8), new(true), new(438L), new(2L), new("5,5,5")]);
    }

    public static TheoryData<string, string, string, int> Comparisons()
    {
        var rows = new TheoryData<string, string, string, int>();
        foreach (var op in new[] { "=", "<>", "<", ">", "<=", ">=" })
        {
            rows.Add(op, "5", "Nothing", 13);
            rows.Add(op, "\"five\"", "Nothing", 13);
            rows.Add(op, "Null", "Nothing", 13);
            rows.Add(op, "Nothing", "New Collection", 450);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(Comparisons))]
    public async Task Comparing_two_default_members_raises_the_measured_error(string op, string left, string right, int error)
    {
        await RunComparison(op, left, right);
        AssertDebugLog([new((long)error), new(2L), Vb6Value.Variant]);
    }

    public static TheoryData<string, string, string> OtherComparisons()
    {
        // Not measured in #9233's table. These are regression guards for the interpreter's existing answers.
        string[] values = ["5", "\"five\"", "Null", "Nothing", "New Collection", "New Plain"];
        string[] answers =
        [
            "True False Null - refused refused",
            "False True Null - refused refused",
            "Null Null Null - refused refused",
            "91 91 91 91 - 91",
            "refused refused refused refused refused refused",
            "refused refused refused refused refused refused",
        ];
        var rows = new TheoryData<string, string, string>();
        for (var left = 0; left < values.Length; left++)
        {
            var expected = answers[left].Split(' ');
            for (var right = 0; right < values.Length; right++)
                if (expected[right] != "-")
                    rows.Add(values[left], values[right], expected[right]);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(OtherComparisons))]
    public async Task Other_comparison_pairs_keep_their_existing_answers(string left, string right, string expected)
    {
        if (expected == "refused")
        {
            var compare = () => RunComparison("=", left, right);
            (await compare.Should().ThrowAsync<NotImplementedException>()).WithMessage("*#174*");
            return;
        }

        await RunComparison("=", left, right);
        var (error, result) = expected switch
        {
            "True" => (0L, new Vb6Value(true)),
            "False" => (0L, new Vb6Value(false)),
            "Null" => (0L, Vb6Value.Null),
            _ => (91L, Vb6Value.Variant),
        };
        AssertDebugLog([new(error), new(2L), result]);
    }

    private Task RunComparison(string op, string left, string right) => RunClasses($"""
        Public Reads As Long
        Dim a As Amount, b As Amount, r As Variant
        {MakeChain("a", 1, left)}
        {MakeChain("b", 1, right)}
        On Error Resume Next
        r = a {op} b
        Debug.Print Err.Number, Reads, r
        """, Classes);

    private static string HolderType(string holder) => holder == "Collection item" ? "Variant" : holder;

    private static string Reference(string holder) => holder == "Collection item" ? "held(1)" : "a";

    private static string MakeChain(string name, int depth, string given)
    {
        var set = given == "Nothing" || given.StartsWith("New ", StringComparison.Ordinal) ? "Set " : "";
        return $"Set {name} = New Amount\n{set}{name}.Given = {given}\n"
            + string.Concat(Enumerable.Repeat($"Set h = New Amount\nSet h.Given = {name}\nSet {name} = h\n", depth - 1));
    }
}
