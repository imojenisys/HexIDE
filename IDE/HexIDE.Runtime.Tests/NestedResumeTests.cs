using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class NestedResumeTests : BaseVBTestFixture
{
    [Fact]
    public async Task ResumeNext_ReportsTheOwnerOfABlockWithoutAReentryPath()
    {
        var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, """
            Sub Work()
                Dim handled As Boolean
                On Error GoTo Handler
                Do
                    If handled Then Exit Do
                    Err.Raise 11
                Loop
                Exit Sub
            Handler:
                handled = True
                Resume Next
            End Sub
            """);
        var body = vb.PrimaryModule.PrePass.Procedures["Work"].Body!;
        var loop = body.blockStmt().Select(stmt => stmt.doLoopStmt()).OfType<VB6Parser.DoBlockLoopContext>().Single();
        // #6007: give the loop body an unexpected owner and let the interpreter record and replay the path.
        loop.block().Parent = body.Parent;

        var act = () => vb.ExecuteSub("Work");
        (await act.Should().ThrowExactlyAsync<InvalidOperationException>()).Which.Message.Should()
            .Be("Cannot resume inside a block whose owner SubStmtContext recorded no way back (#6007).");
    }

    [Fact]
    public async Task Resume_RetriesTheRaiseInsideAnInlineIf()
    {
        // #877 (when-err-is-cleared-and-what-a-running-handler-traps.md): changing tries leaves the
        // Err.Raise resumable. Stop after the second raise to observe the retry without waiting for overflow.
        await Run("""
            Sub GoProc()
                Dim tries As Integer
                On Error GoTo H
                If tries = 0 Then Err.Raise 11
                Exit Sub
            H:
                tries = tries + 1
                Debug.Print CStr(Err.Number)
                If tries = 2 Then Exit Sub
                Resume
            End Sub
            GoProc
            """);
        AssertDebugLog(["11", "11"]);
    }

    // resume-next-into-a-block.md (#839), "On Error GoTo, then Resume Next in the handler" and the For Each table.
    [Theory]
    [InlineData("""
        If Boom() > 0 Then
            path = "Then"
        Else
            path = "Else"
        End If
        """, "Then|11;")]
    [InlineData("""
        Select Case 5
        Case Boom()
            path = "raising Case"
        Case 5
            path = "later Case"
        End Select
        """, "raising Case|11;")]
    [InlineData("""
        Do While Boom()
            n = n + 1
            If n = 3 Then Exit Do
        Loop
        path = n
        """, "3|11;11;11;")]
    [InlineData("""
        i = 7
        For i = 1 To Boom()
            n = n + 1
        Next
        path = n & ";" & i
        """, "1;8|11;")]
    [InlineData("""
        Dim dyn() As Long
        Dim element
        element = "pre"
        For Each element In dyn
            path = element
        Next
        path = path & ";" & element
        """, "pre;pre|92;92;")]
    public async Task ResumeNext_EntersTheBodyAfterAHeaderFault(string body, string expected)
    {
        await Run($$"""
            Sub GoProc()
                Dim n As Long, i As Long, path As String, errors As String
                On Error GoTo H
                {{body}}
                Debug.Print path & "|" & errors
                Exit Sub
            H:
                errors = errors & Err.Number & ";"
                Resume Next
            End Sub
            Function Boom() As Long
                Boom = 1 / 0
            End Function
            GoProc
            """);
        AssertDebugLog([expected]);
    }

    // #9204, VB6 SP6 native and p-code. For the subscript and Nothing errors see also
    // what-a-with-holds.md and a-member-used-on-something-that-is-not-an-object.md in docs/vb6-fidelity-oracle.
    [Theory]
    [InlineData("With col(\"nope\")\nDebug.Print \"in\"\nEnd With", "h5", "in", "after")]
    [InlineData("With col(\"nope\")\n.V = 3\nDebug.Print \"in\"\nEnd With", "h5", "h91", "in", "after")]
    [InlineData("With col(\"nope\")\nWith o\nDebug.Print .V\nEnd With\nEnd With", "h5", "in", "after")]
    [InlineData("With o\nWith col(\"nope\")\nEnd With\nDebug.Print .V\nEnd With", "h5", "in", "after")]
    [InlineData("""
        With col("nope")
            With col("nope")
                Debug.Print "in"
            End With
            Debug.Print "mid"
        End With
        """, "h5", "h5", "in", "mid", "after")]
    [InlineData("""
        col.Add o, "ok"
        For i = 1 To 3
            With col(IIf(i = 2, "nope", "ok"))
                Debug.Print "in" & i
            End With
        Next
        """, "in1", "h5", "in2", "in3", "after")]
    [InlineData("For i = 1 To 2\nWith col(\"nope\")\nExit For\nEnd With\nNext", "h5", "after")]
    [InlineData("With col(\"nope\")\nGoTo lb\nEnd With\nDebug.Print \"skipped\"\nlb: Debug.Print \"lb\"", "h5", "lb", "after")]
    [InlineData("If True Then\nWith col(\"nope\")\nDebug.Print \"in\"\nEnd With\nDebug.Print \"mid\"\nEnd If", "h5", "in", "mid", "after")]
    [InlineData("Select Case 1\nCase 1\nWith col(\"nope\")\nDebug.Print \"in\"\nEnd With\nDebug.Print \"mid\"\nEnd Select", "h5", "in", "mid", "after")]
    [InlineData("Do\nWith col(\"nope\")\nDebug.Print \"in\"\nEnd With\nDebug.Print \"mid\"\nLoop Until True", "h5", "in", "mid", "after")]
    [InlineData("With col(\"nope\"): Debug.Print \"in\": End With", "h5", "in", "after")]
    [InlineData("Dim c As Object\nSet c = col\nWith c(\"nope\")\nDebug.Print \"in\"\nEnd With", "h5", "in", "after")]
    [InlineData("Dim a(1) As K\nWith a(9)\nDebug.Print \"in\"\nEnd With", "h9", "in", "after")]
    [InlineData("Dim u(1) As Rec\nWith u(9)\nDebug.Print \"in\"\nEnd With", "h9", "in", "after")]
    [InlineData("Dim a As Variant\na = Array(o)\nWith a(9)\nDebug.Print \"in\"\nEnd With", "h9", "in", "after")]
    [InlineData("With o.Fail()\nDebug.Print \"in\"\nEnd With", "h5", "in", "after")]
    [InlineData("Dim np As K\nWith np.F\nDebug.Print \"in\"\nEnd With", "h91", "in", "after")]
    [InlineData("With o.F.F\nDebug.Print \"in\"\nEnd With", "h91", "in", "after")]
    public async Task ResumeNext_EntersTheWithBodyAfterAHeaderFault(string body, params string[] expected)
    {
        await RunClasses($$"""
            Private Type Rec
                V As Long
            End Type
            Sub GoProc()
                Dim col As New Collection, o As New K, i As Long
                o.V = "in"
                On Error GoTo H
                {{body}}
                Debug.Print "after"
                Exit Sub
            H:
                Debug.Print "h" & Err.Number
                Resume Next
            End Sub
            GoProc
            """, ("K", """
            Public V As String
            Public F As K
            Public Function Fail() As K
                Err.Raise 5
            End Function
            """));
        AssertDebugLog([.. expected.Select(line => new Vb6Value(line))]);
    }

    // #9204: only Resume retries the header, using the object the handler supplied.
    [Theory]
    [InlineData("col.Add o, \"nope\"\nResume", "h5", "fixed", "after", "lb")]
    [InlineData("Resume lb", "h5", "lb")]
    [InlineData("Exit Sub", "h5")]
    public async Task WithHeaderFault_RespectsTheHandlersExit(string handler, params string[] expected)
    {
        await RunClasses($$"""
            Sub GoProc()
                Dim col As New Collection, o As New K
                o.V = "fixed"
                On Error GoTo H
                With col("nope")
                    Debug.Print .V
                End With
                Debug.Print "after"
            lb:
                Debug.Print "lb"
                Exit Sub
            H:
                Debug.Print "h" & Err.Number
                {{handler}}
            End Sub
            GoProc
            """, ("K", "Public V As String\n"));
        AssertDebugLog([.. expected.Select(line => new Vb6Value(line))]);
    }

    [Fact]
    public async Task WithHeaderFault_InACalleeResumesAfterTheCall()
    {
        await Run("""
            Sub Work()
                Dim col As New Collection
                With col("nope")
                    Debug.Print "in"
                End With
                Debug.Print "still in Work"
            End Sub
            Sub GoProc()
                On Error GoTo H
                Work
                Debug.Print "after"
                Exit Sub
            H:
                Debug.Print "h" & Err.Number
                Resume Next
            End Sub
            GoProc
            """);
        AssertDebugLog(["h5", "after"]);
    }

    // R1–R7 and N1–N2: rows-the-1368-rerun-overturned.md, "Resume and Resume Next for a fault inside a block"
    // (oracle PR #5976, native and p-code).
    internal const string IfBody = """
        If Cond(True) Then
            x = 10 / d
        End If
        """;

    internal static string RetryAssignment(string body, string result = "x & \"|\" & calls") => $$"""
        Dim calls As Long
        Sub GoProc()
            Dim x, d, n As Long, faults As Long
            d = 0
            On Error GoTo H
            {{body}}
            Debug.Print {{result}}
            Exit Sub
        H:
            faults = faults + 1
            d = 2
            Resume
        End Sub
        {{Counters}}
        GoProc
        """;

    private const string Counters = """
        Function Cond(ByVal r As Boolean) As Boolean
            calls = calls + 1
            Cond = r
        End Function
        Function Sel(ByVal k As Long) As Long
            calls = calls + 1
            Sel = k
        End Function
        Function Obj() As Collection
            calls = calls + 1
            Set Obj = New Collection
        End Function
        """;

    [Theory]
    [InlineData("R1", IfBody, "5|1")]
    [InlineData("R2", """
        If Cond(False) Then
        Else
            x = 10 / d
        End If
        """, "5|1")]
    [InlineData("R3", """
        If Cond(True) Then
            If Cond(True) Then
                x = 10 / d
            End If
        End If
        """, "5|2")]
    [InlineData("R5", """
        Select Case Sel(1)
        Case 1
            x = 10 / d
        End Select
        """, "5|1")]
    [InlineData("R7", """
        With Obj()
            x = 10 / d + .Count
        End With
        """, "5|1")]
    public async Task Resume_RetriesInsideTheSelectedBlock(string row, string body, string expected)
    {
        await Run(RetryAssignment(body));
        debug.Select(value => value.Value).Should().Equal([expected], $"oracle row {row}");
    }

    [Fact]
    public async Task Resume_RetainsTheDoIteration_R6()
    {
        await Run(RetryAssignment("""
            Do While Cond(n < 2)
                n = n + 1
                x = 10 / d
            Loop
            """, "x & \"|\" & n & \"|\" & calls & \"|\" & faults"));
        AssertDebugLog(["5|2|3|1"]);
    }

    [Fact]
    public async Task ResumeNext_ContinuesInsideTheIf_N1()
    {
        await Run($$"""
            Dim calls As Long
            Sub GoProc()
                Dim x, d, y
                d = 0
                On Error GoTo H
                If Cond(True) Then
                    x = 10 / d
                    y = "after"
                End If
                Debug.Print y & "|" & IsEmpty(x) & "|" & calls
                Exit Sub
            H:
                Resume Next
            End Sub
            {{Counters}}
            GoProc
            """);
        AssertDebugLog(["after|True|1"]);
    }

    // The oracle leaves R4/N2's accumulated Double unexplained. Assert the loop path and R4's handler count.
    [Theory]
    [InlineData("R4", "s = s & i & \";\"\nx = x + 10 / dd(i)", "Resume", "s & \"|\" & faults", "1;2;3;|1")]
    [InlineData("N2", "x = x + 10 / dd(i)\ns = s & i & \";\"", "Resume Next", "s", "1;2;3;")]
    public async Task Resume_RetainsTheForIteration(string row, string body, string resume, string result, string expected)
    {
        await Run($$"""
            Sub GoProc()
                Dim i As Long, s As String, x, faults As Long, dd(1 To 3) As Double
                dd(1) = 2
                dd(3) = 2
                On Error GoTo H
                For i = 1 To 3
                    {{body}}
                Next
                Debug.Print {{result}}
                Exit Sub
            H:
                faults = faults + 1
                dd(2) = 5
                {{resume}}
            End Sub
            GoProc
            """);
        debug.Select(value => value.Value).Should().Equal([expected], $"oracle row {row}");
    }
}
