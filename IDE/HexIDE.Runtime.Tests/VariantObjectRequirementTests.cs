namespace HexIDE.Runtime.Tests;

public class VariantObjectRequirementTests : BaseVBTestFixture
{
    // #9056, #8811 and #9200, VB6 SP6 native and p-code. See is-typeof-set-and-for-each-with-nothing-or-no-object.md,
    // for-each-with-longer-names.md (#9024), and ismissing-and-the-shape-of-an-omitted-argument.md in docs/vb6-fidelity-oracle.
    public static TheoryData<string, string, string> Statements()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var given in new[] { "", "w = fresh", "w = Empty", "w = Null", "w = 5", "w = 0", "w = \"ab\"", "w = Array(5)",
                     "w = CVErr(5)", "Set w = Nothing", "Set w = ob" })
        {
            var nothing = given == "Set w = Nothing";
            var hasObject = given == "Set w = ob";
            var takesObject = nothing || hasObject;
            rows.Add(given, "r = w Is Nothing", takesObject ? $"0|{nothing}" : "424|kept");
            rows.Add(given, "r = Nothing Is w", takesObject ? $"0|{nothing}" : "424|kept");
            rows.Add(given, "r = w Is ob", takesObject ? $"0|{hasObject}" : "424|kept");
            rows.Add(given, "r = ob Is w", takesObject ? $"0|{hasObject}" : "424|kept");
            rows.Add(given, "r = w Is w", takesObject ? "0|True" : "424|kept");
            rows.Add(given, "r = Not w Is Nothing", takesObject ? $"0|{hasObject}" : "424|kept");
            rows.Add(given, "Set v = w", takesObject ? $"0|{(nothing ? "Nothing" : "Collection")}" : "13|String");
            rows.Add(given, "Set o = w", hasObject ? "0|Collection" : nothing ? "0|Nothing" : "424|Nothing");
            rows.Add(given, "TakeObject w", takesObject ? "0|called" : "424|kept");
            rows.Add(given, "TakeCollection w", takesObject ? "0|called" : "424|kept");
            rows.Add(given, "For Each x In w\n  r = CStr(Err.Number) & \"|\" & TypeName(x)\nNext", hasObject ? "0|kept" : "92|424|Collection");
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(Statements))]
    public async Task Each_statement_distinguishes_a_non_object_from_Nothing(string given, string statement, string expected)
    {
        var read = statement switch
        {
            "Set v = w" => "TypeName(v)",
            "Set o = w" => "TypeName(o)",
            _ => "r",
        };
        await Run($"""
            Dim r As Variant
            Sub Probe(Optional w As Variant)
                Dim ob As New Collection, o As Object, x As Object, v As Variant, fresh As Variant
                Set x = New Collection
                r = "kept"
                v = "kept"
                {given}
                On Error Resume Next
                {statement}
                Debug.Print CStr(Err.Number) & "|" & {read}
            End Sub
            Sub TakeObject(ByVal x As Object)
                r = "called"
            End Sub
            Sub TakeCollection(ByVal x As Collection)
                r = "called"
            End Sub
            Probe
            """);
        AssertDebugLog([expected]);
    }

    // The same #9056 measurement through each producer, including an indexed default Property Get.
    [Theory]
    [InlineData("w")]
    [InlineData("u.V")]
    [InlineData("a(0)")]
    [InlineData("Number()")]
    [InlineData("c(1)")]
    [InlineData("b(1)")]
    public async Task The_producer_does_not_change_the_object_check(string source)
    {
        await RunClasses($"""
            Private Type Record
                V As Variant
            End Type
            Function Number() As Variant
                Number = 5
            End Function
            Sub Take(ByVal x As Collection)
                Debug.Print "called"
            End Sub
            Dim w As Variant, u As Record, a(0) As Variant, c As New Collection, b As New Box
            Dim v As Variant, x As Object
            w = 5
            u.V = 5
            a(0) = 5
            c.Add 5
            On Error Resume Next
            v = {source} Is Nothing
            Debug.Print Err.Number
            Err.Clear
            Set v = {source}
            Debug.Print Err.Number
            Err.Clear
            Take {source}
            Debug.Print Err.Number
            Err.Clear
            For Each x In {source}
                Debug.Print Err.Number
            Next
            Debug.Print Err.Number
            """, ("Box", """
            Public Property Get Item(ByVal n As Long) As Variant
            Attribute Item.VB_UserMemId = 0
                Item = 5
            End Property
            """));
        AssertDebugLog([new(424L), new(13L), new(424L), new(424L), new(92L)]);
    }

    // Set uses the declaration of the destination, and leaves the measured Variant targets' values intact (#8811).
    [Theory]
    [InlineData("u.V")]
    [InlineData("u.Items(0)")]
    [InlineData("a(0)")]
    [InlineData("b.V")]
    [InlineData("w")]
    public async Task Variant_destinations_keep_their_value_after_a_refused_Set(string target)
    {
        await RunClasses($"""
            Private Type Record
                V As Variant
                Items(0) As Variant
            End Type
            Dim u As Record, a(0) As Variant, b As New Box, w As Variant
            {target} = 5
            w = 5
            On Error Resume Next
            Set {target} = w
            Debug.Print CStr(Err.Number) & "|" & CStr({target})
            """, ("Box", "Public V As Variant"));
        AssertDebugLog(["13|5"]);
    }

    [Theory]
    [InlineData("w Is Nothing")]
    [InlineData("Not w Is Nothing")]
    public async Task Resume_Next_enters_Then_with_the_error(string condition)
    {
        await Run($"""
            Dim w As Variant
            w = 5
            On Error Resume Next
            If {condition} Then
                Debug.Print "then", Err.Number
            Else
                Debug.Print "else", Err.Number
            End If
            """);
        AssertDebugLog(["then", new(424L)]);
    }

    // #9056 specifies evaluation order. what-parentheses-give-of-an-object.md records 424 when the
    // parenthesised object has a default member that gives a number (#8885).
    [Theory]
    [InlineData("LeftValue()")]
    [InlineData("(o)")]
    public async Task Is_evaluates_both_sides_left_to_right_before_checking_them(string left)
    {
        await RunClasses($"""
            Function LeftValue() As Variant
                Debug.Print "left"
                LeftValue = 5
            End Function
            Function RightValue() As Variant
                Debug.Print "right"
                Set RightValue = Nothing
            End Function
            Dim r As Variant, o As Object
            Set o = New Box
            On Error Resume Next
            r = {left} Is RightValue()
            Debug.Print Err.Number
            """, ("Box", """
            Public Property Get Item() As Long
            Attribute Item.VB_UserMemId = 0
                Debug.Print "left"
                Item = 5
            End Property
            """));
        AssertDebugLog(["left", "right", new(424L)]);
    }
}
