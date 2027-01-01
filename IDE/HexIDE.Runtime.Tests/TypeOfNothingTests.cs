using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

/// <summary><c>TypeOf x Is T</c> with Nothing in x raises 91, whatever holds it and whatever it's asked for (#8878). VB6 SP6, native and p-code alike:
/// docs/vb6-fidelity-oracle/is-typeof-set-and-for-each-with-nothing-or-no-object.md, and 264 rows of 2026-12-25.</summary>
public class TypeOfNothingTests : BaseVBTestFixture
{
    private const string Thing = "Public N As Long\nPublic Kid As Thing\n";

    private Task Go(string lines) => RunClasses("""
        Go
        Sub Go()
            Dim o As Object, t As Thing, c As Collection, v As Variant, e As Variant, n As Variant, held As New Collection, real As New Thing, r As Variant
            Set v = Nothing
            n = 5
            held.Add Nothing, "a"
            On Error Resume Next

        """ + lines + """

        End Sub
        Function None() As Object
        End Function

        """, ("Thing", Thing));

    public static TheoryData<string, string, int> Asked()
    {
        var rows = new TheoryData<string, string, int>();
        foreach (var type in new[] { "Thing", "Object", "Collection", "TextBox" })
        {
            foreach (var nothing in new[] { "o", "t", "c", "v", "None", "None()", "held(\"a\")", "real.Kid" })
                rows.Add(nothing, type, 91);
            foreach (var none in new[] { "e", "n" })
                rows.Add(none, type, 0);
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(Asked))]
    public async Task It_raises_91_wherever_it_stands(string what, string type, int error)
    {
        // A statement that fails does nothing, and a condition that fails takes the Then part, Not or no Not.
        await Go($"""
            r = "as it was"
            r = (TypeOf {what} Is {type})
            Debug.Print r & " " & Err.Number: Err.Clear
            If TypeOf {what} Is {type} Then Debug.Print "then " & Err.Number Else Debug.Print "else " & Err.Number
            Err.Clear
            If Not TypeOf {what} Is {type} Then Debug.Print "then " & Err.Number Else Debug.Print "else " & Err.Number
            Err.Clear
            If 1 = 2 Then
                Debug.Print "no"
            ElseIf TypeOf {what} Is {type} Then
                Debug.Print "then " & Err.Number
            Else
                Debug.Print "else " & Err.Number
            End If
            Err.Clear
            Select Case True
            Case TypeOf {what} Is {type}
                Debug.Print "then " & Err.Number
            Case Else
                Debug.Print "else " & Err.Number
            End Select
            """);

        AssertDebugLog(error == 91
            ? [new Vb6Value("as it was 91"), new Vb6Value("then 91"), new Vb6Value("then 91"), new Vb6Value("then 91"), new Vb6Value("then 91")]
            : [new Vb6Value("False 0"), new Vb6Value("else 0"), new Vb6Value("then 0"), new Vb6Value("else 0"), new Vb6Value("else 0")]);
    }

    [Theory]
    [InlineData("real", "Thing", true)]
    [InlineData("real", "Object", true)]
    [InlineData("real", "Collection", false)]
    [InlineData("held", "Collection", true)]
    [InlineData("held", "Thing", false)]
    public async Task An_object_is_its_own_class_and_an_Object(string what, string type, bool expected)
    {
        await Go($"r = (TypeOf {what} Is {type})\nDebug.Print r\nDebug.Print Err.Number");

        AssertDebugLog([new Vb6Value(expected), new Vb6Value(0L)]);
    }
}
