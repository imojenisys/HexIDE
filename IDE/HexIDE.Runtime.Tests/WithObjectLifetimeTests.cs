using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class WithObjectLifetimeTests : BaseVBTestFixture
{
    private const string C = "Private Sub Class_Terminate()\nDebug.Print \"gone\"\nEnd Sub\n";

    // VB6 SP6, native and p-code: docs/vb6-fidelity-oracle/class_terminate-lifecycle.md (#8047, #8083).
    [Theory]
    [InlineData("With New C\nDebug.Print \"in\"\nEnd With\nDebug.Print \"after\"", "in", "gone", "after")]
    [InlineData("With New C\nDebug.Print \"in\"\nGoTo H\nEnd With\nH: Debug.Print \"h\"\nDebug.Print \"end\"", "in", "h", "end", "gone")]
    [InlineData("For i = 1 To 2\nWith New C\nDebug.Print \"in\"\nGoTo H\nEnd With\nH: Debug.Print \"h\" & i\nNext\nDebug.Print \"end\"", "in", "h1", "gone", "in", "h2", "end", "gone")]
    [InlineData("For i = 1 To 2\nWith New C\nDebug.Print \"in\"\nExit For\nEnd With\nNext\nDebug.Print \"after\"\nDebug.Print \"end\"", "in", "after", "end", "gone")]
    [InlineData("For i = 1 To 2\nFor j = 1 To 2\nWith New C\nDebug.Print \"in\"\nExit For\nEnd With\nNext\nDebug.Print \"after\" & i\nNext\nDebug.Print \"end\"", "in", "after1", "gone", "in", "after2", "end", "gone")]
    [InlineData("On Error GoTo E\nWith New C\nErr.Raise 5\nEnd With\nH: Debug.Print \"h\"\nDebug.Print \"end\"\nExit Sub\nE: Debug.Print \"e\"\nResume H", "e", "h", "end", "gone")]
    [InlineData("On Error GoTo E\nFor i = 1 To 2\nWith New C\nErr.Raise 5\nEnd With\nH: Debug.Print \"h\" & i\nNext\nDebug.Print \"end\"\nExit Sub\nE: Debug.Print \"e\"\nResume H", "e", "h1", "gone", "e", "h2", "end", "gone")]
    [InlineData("With New C\nGoTo H\nEnd With\nH: Debug.Print \"h\"\nWith New C\nDebug.Print \"in2\"\nEnd With\nDebug.Print \"end\"", "h", "in2", "gone", "end", "gone")]
    public async Task OwnObjectLifetime(string body, params string[] expected)
    {
        await RunClasses($"Sub Main()\nDim i As Long, j As Long\n{body}\nEnd Sub\nMain", ("C", C));
        AssertDebugLog([.. expected.Select(line => new Vb6Value(line))]);
    }

    // These exercise the same early-exit rule through the control paths named in #8083.
    [Theory]
    [InlineData("With New Outer", "End With", "h", "outer gone", "end", "gone")]
    [InlineData("Select Case 1\nCase 1", "End Select", "h", "end", "gone")]
    [InlineData("Do", "Exit Do\nLoop", "h", "end", "gone")]
    public async Task JumpOutOfNestedWith(string outer, string close, params string[] expected)
    {
        await RunClasses($"Sub Main()\n{outer}\nWith New C\nGoTo H\nEnd With\nH: Debug.Print \"h\"\n{close}\nDebug.Print \"end\"\nEnd Sub\nMain",
            ("C", C), ("Outer", C.Replace("gone", "outer gone", StringComparison.Ordinal)));
        AssertDebugLog([.. expected.Select(line => new Vb6Value(line))]);
    }

    [Fact]
    public async Task RecursiveCallsHaveTheirOwnWithObject()
    {
        await RunClasses("""
            Visit 1
            Sub Visit(ByVal depth As Long)
                With New C
                    .Id = depth
                    GoTo H
                End With
            H:  If depth = 1 Then Visit 2
                Debug.Print "end" & depth
            End Sub
            """, ("C", "Public Id As Long\n" + C.Replace("\"gone\"", "\"gone\" & Id", StringComparison.Ordinal)));
        AssertDebugLog(["end2", "gone2", "end1", "gone1"]);
    }

    // #8083 puts the saved With object after local teardown. The relative VB6 order is unmeasured.
    [Theory]
    [InlineData("Sub", "Exit Sub")]
    [InlineData("Function", "Exit Function")]
    [InlineData("Function", "")]
    public async Task LeavingTheProcedureReleasesWithObjectsAfterLocals(string kind, string leave)
    {
        await RunClasses($"""
            Work
            Debug.Print "caller"
            {kind} Work()
                Dim local As LocalClass
                Set local = New LocalClass
                With New C
                    {(leave.Length == 0 ? "GoTo H" : leave)}
                End With
            H:
            End {kind}
            """, ("C", C), ("LocalClass", C.Replace("gone", "local gone", StringComparison.Ordinal)));
        AssertDebugLog(["local gone", "gone", "caller"]);
    }

    [Fact]
    public async Task UnhandledErrorReleasesWithObjectsAfterLocals()
    {
        var run = () => RunClasses("""
            Work
            Sub Work()
                Dim local As LocalClass
                Set local = New LocalClass
                With New C
                    Err.Raise 5
                End With
            End Sub
            """, ("C", C), ("LocalClass", C.Replace("gone", "local gone", StringComparison.Ordinal)));
        await run.Should().ThrowAsync<VBRunTimeException>();
        AssertDebugLog(["local gone", "gone"]);
    }

    [Theory]
    [InlineData("", "Set Make = New C", "h", "gone")]
    [InlineData("Set existing = New C", "Set Make = existing\nSet existing = Nothing", "gone", "h")]
    public async Task OnlyAFreshFunctionResultStaysWithTheWith(string setup, string make, string first, string second)
    {
        await RunClasses($"""
            Dim existing As C
            Main
            Sub Main()
                {setup}
                With Make()
                    GoTo H
                End With
            H:  Debug.Print "h"
            End Sub
            Function Make() As C
                {make}
            End Function
            """, ("C", C));
        AssertDebugLog([first, second]);
    }

    [Theory]
    [InlineData("o")]
    [InlineData("o.Self.Self")]
    public async Task AVariableOrMemberChainKeepsItsCurrentLifetime(string target)
    {
        await RunClasses($"""
            Main
            Sub Main()
                Dim o As C
                Set o = New C
                With {target}
                    GoTo H
                End With
            H:  Set o = Nothing
                Debug.Print "h"
            End Sub
            """, ("C", C + "Public Property Get Self() As C\nSet Self = Me\nEnd Property\n"));
        AssertDebugLog(["gone", "h"]);
    }

    [Fact]
    public async Task GoSubAndResumeNextStillReachEndWith()
    {
        await RunClasses("""
            Main
            Sub Main()
                On Error GoTo E
                With New C
                    GoSub H
                    Err.Raise 5
                    Debug.Print "in"
                End With
                Debug.Print "after"
                Exit Sub
            H:  Debug.Print "h"
                Return
            E:  Debug.Print "e"
                Resume Next
            End Sub
            """, ("C", C));
        AssertDebugLog(["h", "e", "in", "gone", "after"]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EndAndDebuggerStopSuppressTermination(bool stop)
    {
        var (vb, dbg) = NewDebuggable("""
            Main
            Sub Main()
                With New C
                    GoTo H
                End With
            H:  With New C
                    End
                End With
            End Sub
            """, "M", ("C", C));
        dbg.SetBreakpoints("M", [7]);
        var paused = new TaskCompletionSource<StoppedInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        dbg.Stopped += info => paused.TrySetResult(info);
        var run = vb.Execute();
        (await paused.Task.Guarded()).Line.Should().Be(7);
        if (stop)
            dbg.Stop();
        else
            dbg.Continue();
        await run.Guarded();
        AssertDebugLog([]);
    }

    [Fact]
    public async Task MillionEarlyExitsKeepOneLiveObjectPerWith()
    {
        await RunClasses("""
            Public Live As Long, Peak As Long, Pending As Long
            Main
            Debug.Print Live
            Sub Main()
                Dim i As Long, j As Long
                For i = 1 To 1000000
                    For j = 1 To 1
                        With New C
                            Exit For
                        End With
                    Next
                    Pending = Pending + Live
                Next
                Debug.Print Peak
                Debug.Print Pending
            End Sub
            """, ("C", """
            Private Sub Class_Initialize()
                Live = Live + 1
                If Live > Peak Then Peak = Live
            End Sub
            Private Sub Class_Terminate()
                Live = Live - 1
            End Sub
            """));
        AssertDebugLog([new(1L), new(1000000L), new(0L)]);
    }
}
