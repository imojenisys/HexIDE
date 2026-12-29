namespace HexIDE.Runtime.Tests;

// Measured native and p-code logs: https://github.com/hexide-io/HexIDE/issues/4599;
// lifetime also recorded in docs/vb6-fidelity-oracle/class_terminate-lifecycle.md.
public class WithNewTests : BaseVBTestFixture
{
    private const string Class1 =
        "Public X As Long\n" +
        "Private Sub Class_Initialize()\nDebug.Print \"initialize\"\nEnd Sub\n" +
        "Private Sub Class_Terminate()\nDebug.Print \"terminate\"\nEnd Sub\n" +
        "Public Property Get Self() As Class1\nSet Self = Me\nEnd Property\n";

    [Fact]
    public async Task WithNewClass_TerminatesAtEndWith()
    {
        await RunClasses(
            "Test\nSub Test()\nWith New Class1\n.X = 5\n" +
            "Debug.Print \"inside, X \" & .X\nEnd With\nDebug.Print \"after\"\nEnd Sub\n",
            ("Class1", Class1));
        AssertDebugLog(["initialize", "inside, X 5", "terminate", "after"]);
    }

    // The object goes at End With, as measured above. That a single-line If changes nothing is reasoned, not measured.
    [Theory]
    [InlineData("If True Then With New Class1: .X = 5: End With: Debug.Print \"after\"")]
    [InlineData("If False Then Else With New Class1: .X = 5: End With: Debug.Print \"after\"")]
    public async Task WithNewClass_InASingleLineIf_TerminatesAtEndWith(string statement)
    {
        await RunClasses($"Test\nSub Test()\n{statement}\nEnd Sub\n", ("Class1", Class1));
        AssertDebugLog(["initialize", "terminate", "after"]);
    }

    [Fact]
    public async Task WithNewClass_RetainedReferenceSurvivesEndWith()
    {
        await RunClasses(
            "Test\nSub Test()\nDim keep As Class1\nWith New Class1\n" +
            "Set keep = .Self\nEnd With\nDebug.Print \"\" & keep.X\nSet keep = Nothing\nEnd Sub\n",
            ("Class1", Class1));
        AssertDebugLog(["initialize", "0", "terminate"]);
    }

    [Fact]
    public async Task WithNewClass_ResumeNextEntersTheBodyWhenInitializeRaises()
    {
        // #9204, VB6 SP6 native and p-code. Class_Terminate on this path wasn't measured.
        await RunClasses("""
            Sub Test()
                On Error GoTo H
                With New K
                    Debug.Print "in"
                End With
                Debug.Print "after"
                Exit Sub
            H:
                Debug.Print "h" & Err.Number
                Resume Next
            End Sub
            Test
            """, ("K", "Private Sub Class_Initialize()\nErr.Raise 5\nEnd Sub\n"));
        AssertDebugLog(["h5", "in", "after"]);
    }

    [Fact]
    public async Task WithNewCollection_AddsItem()
    {
        await RunClasses("Test\nSub Test()\nWith New Collection\n.Add 1\nDebug.Print \"\" & .Count\nEnd With\nEnd Sub\n");
        AssertDebugLog(["1"]);
    }
}
