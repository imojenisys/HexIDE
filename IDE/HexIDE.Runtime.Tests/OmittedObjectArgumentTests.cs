using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary>
/// An optional parameter declared as an object type, with the caller leaving it out, is Nothing and not missing (#8198). Every row
/// was run on VB6 SP6, native and p-code agreeing, on 2026-12-23.
/// </summary>
public class OmittedObjectArgumentTests : BaseVBTestFixture
{
    private static readonly string[] Types = ["Object", "Collection", "Thing", "Form", "Control", "TextBox", "StdFont"];

    private static readonly (string Use, string Expected)[] Uses =
    [
        ("r = TypeName(p)", "0 Nothing"), ("r = VarType(p)", "0 9"), ("r = IsMissing(p)", "0 False"), ("r = p Is Nothing", "0 True"),
        ("Set q = p: r = q Is Nothing", "0 True"), ("Set v = p: r = TypeName(v)", "0 Nothing"), ("v = p: r = TypeName(v)", "91 Empty"),
        ("r = p.Name", "91 "), ("r = IsObject(p)", "0 True"), ("r = IsEmpty(p)", "0 False"), ("r = Take(p)", "0 Nothing"),
        ("r = TakeV(p)", "0 Nothing False"), ("Set p = Nothing: r = TypeName(p)", "0 Nothing"),
    ];

    public static TheoryData<string, string, string> EveryType()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var type in Types)
            foreach (var (use, expected) in Uses)
                if (type != "Collection" || use != "r = p.Name")   // VB6's compile error: a Collection has no Name
                    rows.Add(type, use, expected);
        return rows;
    }

    [Theory]
    [MemberData(nameof(EveryType))]
    public async Task An_omitted_object_argument_is_Nothing(string type, string use, string expected)
    {
        await Omitting($"Optional p As {type}", use);
        AssertDebugLog([new Vb6Value(expected)]);
    }

    // ByVal and ByRef are the same, and so is a type named through its library or the project.
    [Theory]
    [InlineData("Optional ByVal p As Object")]
    [InlineData("Optional ByVal p As Thing")]
    [InlineData("Optional p As VBA.Collection")]
    [InlineData("Optional p As VB.TextBox")]
    public async Task However_the_type_is_written(string parameter)
    {
        await Omitting(parameter, "Set q = p: r = q Is Nothing");
        AssertDebugLog([new Vb6Value("0 True")]);
    }

    // What isn't an object type keeps what it had: a Variant is missing, and a scalar or an Enum is its zero.
    [Theory]
    [InlineData("Optional p", "0 Error True")]
    [InlineData("Optional p As Variant", "0 Error True")]
    [InlineData("Optional p As Long", "0 Long False")]
    [InlineData("Optional p As Colours", "0 Long False")]
    public async Task Other_types_are_unchanged(string parameter, string expected)
    {
        await Omitting(parameter, "r = TypeName(p) & \" \" & IsMissing(p)");
        AssertDebugLog([new Vb6Value(expected)]);
    }

    // A library's scalar name or Enum isn't an object. It's still missing here, where VB6 gives its zero (#7994).
    [Theory]
    [InlineData("OLE_COLOR")]
    [InlineData("stdole.OLE_COLOR")]
    [InlineData("VbCompareMethod")]
    public async Task A_library_name_that_is_a_number_is_no_object(string type)
    {
        await Omitting($"Optional p As {type}", "r = IsObject(p)");
        AssertDebugLog([new Vb6Value("0 False")]);
    }

    // What the procedure sets the parameter to is released as it returns, or as the next Set replaces it.
    [Theory]
    [InlineData("Optional p As Object")]
    [InlineData("Optional ByVal p As Object")]
    [InlineData("Optional p As Noisy")]
    [InlineData("Optional ByVal p As Noisy")]
    [InlineData("Optional p")]
    [InlineData("Optional p As Variant")]
    [InlineData("Optional ByVal p As Variant")]
    [InlineData("Optional p As Variant = 5")]
    public async Task An_object_set_into_an_omitted_argument_goes_when_the_procedure_ends(string parameter)
    {
        await RunClasses($"""
            Public keep As Object
            Sub Once({parameter})
                Set p = New Noisy
                p.Name = "once"
                Debug.Print "end of sub"
            End Sub
            Sub Twice({parameter})
                Set p = New Noisy
                p.Name = "first"
                Set p = New Noisy
                p.Name = "second"
                Set keep = p
                Debug.Print "end of sub"
            End Sub
            Sub Fails({parameter})
                Set p = New Noisy
                p.Name = "failed"
                Err.Raise 5
            End Sub
            Function Gives({parameter}) As Object
                Set p = New Noisy
                p.Name = "given"
                Set Gives = p
            End Function
            Sub Probe()
                Dim r As Object
                Once
                Debug.Print "after"
                Twice
                Debug.Print "kept"
                Set keep = Nothing
                On Error Resume Next
                Fails
                Debug.Print "error " & Err.Number
                On Error GoTo 0
                Set r = Gives()
                Debug.Print "returned " & r.Name
                Set r = Nothing
                Debug.Print "done"
            End Sub
            Probe

            """, ("Noisy", """
            Public Name As String
            Private Sub Class_Terminate()
                Debug.Print "terminate " & Name
            End Sub

            """));

        debug.Select(line => line.Value).Should().Equal("end of sub", "terminate once", "after",
            "terminate first", "end of sub", "kept", "terminate second",
            "terminate failed", "error 5", "returned given", "terminate given", "done");
    }

    private Task Omitting(string parameter, string use) => RunClasses($"""
        Enum Colours
            Red = 1
        End Enum
        Function Take(ByVal a As Object) As String
            Take = TypeName(a)
        End Function
        Function TakeV(a As Variant) As String
            TakeV = TypeName(a) & " " & IsMissing(a)
        End Function
        Sub P1({parameter})
            Dim r As Variant, q As Object, v As Variant
            On Error Resume Next
            {use}
            Debug.Print Err.Number & " " & r
        End Sub
        P1

        """, ("Thing", "Public Name As String\n"));
}
