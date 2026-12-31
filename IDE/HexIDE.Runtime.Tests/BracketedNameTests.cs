using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Debugging;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 measurements in https://github.com/hexide-io/HexIDE/issues/9176, including the 2026-12-29 binding table.
public class BracketedNameTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("x = [n]", 2)]
    [InlineData("[n] = 7: x = n", 7)]
    [InlineData("ReDim [dyn](5): x = UBound(dyn)", 5)]
    [InlineData("x = [fx](1)", 12)]
    [InlineData("x = [localArray](1)", 13)]
    [InlineData("x = [variantArray](1)", 14)]
    [InlineData("x = [dyn](1)", 15)]
    [InlineData("x = [Abs](-3)", 3)]
    [InlineData("x = [F](1)", 12)]
    [InlineData("[P1] 4: x = n", 4)]
    [InlineData("Call [P1](4): x = n", 4)]
    [InlineData("x = [r].A", 16)]
    [InlineData("x = [h].A", 17)]
    [InlineData("x = r.[A]", 16)]
    [InlineData("x = [N]", 2)]
    public async Task OrdinaryNames(string statement, int expected)
    {
        await RunClasses($"""
            Private Type RecordType
                A As Long
            End Type

            Private n As Long, fx(1) As Long

            Private Function F(ByVal arg As Long) As Long
                F = fx(arg)
            End Function

            Private Sub P1(ByVal arg As Long)
                n = arg
            End Sub

            Sub Main()
                Dim localArray(1) As Long, variantArray As Variant, dyn() As Long
                Dim r As RecordType, h As Holder, x As Variant
                ReDim dyn(3)
                n = 2
                fx(1) = 12
                localArray(1) = 13
                variantArray = Array(0, 14)
                dyn(1) = 15
                r.A = 16
                Set h = New Holder
                h.A = 17
                On Error Resume Next
                {statement}
                Debug.Print x
                Debug.Print Err.Number
            End Sub
            Main
            """, ("Holder", "Public A As Long"));
        written.ToString().TrimEnd().ReplaceLineEndings("\n").Split('\n', StringSplitOptions.TrimEntries)
            .Should().Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), "0");
    }

    [Fact]
    public async Task ControlName()
    {
        context.AllocVariable(rootEnv, "Text1", new Vb6Value(new VBTextBox { Text = "ready" }));
        await Run("""
            Option Explicit
            Dim x As String
            x = [Text1].Text
            Debug.Print x
            """);
        AssertDebugLog([new("ready")]);
    }

    private const string Members = """
        Public V As Long
        Private stored As Long

        Private Sub Class_Initialize()
            V = 1
            stored = 2
        End Sub

        Public Property Get P() As Long
            P = stored
        End Property

        Public Property Let P(ByVal arg As Long)
            stored = arg
        End Property

        Public Function F(Optional ByVal arg As Long = 5) As Long
            V = arg
            F = arg
        End Function
        """;

    public static TheoryData<string, string, string> ProjectClassMembers()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var (statement, observed) in new (string, string)[]
        {
            ("x = q.[V]", "x"),
            ("q.[V] = 3", "k0.V"),
            ("x = q.[P]", "x"),
            ("q.[P] = 4", "k0.P"),
            ("x = q.[F]", "x"),
            ("x = q.[F](2)", "x"),
            ("q.[F] 3", "k0.V"),
            ("With q\n    x = .[V]\nEnd With", "x"),
            ("x = CallByName(q, \"[V]\", VbGet)", "x"),
        })
            foreach (var type in new[] { "K", "Object", "Variant" })
                rows.Add(type, statement, observed);
        return rows;
    }

    [Theory]
    [MemberData(nameof(ProjectClassMembers))]
    public async Task ProjectClassBinding(string type, string statement, string observed)
    {
        await RunClasses($"""
            Sub Main()
                Dim q As {type}, k0 As K, x As Long
                Set k0 = New K
                Set q = k0
                On Error Resume Next
                {statement}
                Debug.Print Err.Number, {observed}
            End Sub
            Main
            """, ("K", Members));
        var expected = type != "K" || statement.Contains("CallByName", StringComparison.Ordinal)
            ? (438L, observed == "k0.V" ? 1L : observed == "k0.P" ? 2L : 0L)
            : (0L, statement switch
            {
                "q.[V] = 3" or "q.[F] 3" => 3L,
                "q.[P] = 4" => 4L,
                "x = q.[P]" or "x = q.[F](2)" => 2L,
                "x = q.[F]" => 5L,
                _ => 1L,
            });
        AssertDebugLog([new(expected.Item1), new(expected.Item2)]);
    }

    [Theory]
    [InlineData("x = q.[Count]")]
    [InlineData("q.[Add] 6")]
    [InlineData("x = q.[Item](1)")]
    public async Task LateBoundCollectionMembers(string statement)
    {
        await Run($"""
            Sub Main()
                Dim q As Object, x As Long
                Set q = New Collection
                q.Add 8
                On Error Resume Next
                {statement}
                Debug.Print Err.Number, x, q.Count
            End Sub
            Main
            """);
        AssertDebugLog([new(438L), new(0L), new(1L)]);
    }

    public static TheoryData<string, string, string, string> DeclarationSpellings()
    {
        var rows = new TheoryData<string, string, string, string>();
        foreach (var (declarations, body, name) in new (string, string, string)[]
        {
            ("", "Dim {0} As Long: {0} = 7: x = {1}", "n"),
            ("Private {0} As Long", "{0} = 7: x = {1}", "n"),
            ("Private Sub {0}(ByRef n As Long)\nn = 7\nEnd Sub", "{1} x", "P1"),
            ("Private Function {0}() As Long\n{1} = 7\nEnd Function", "x = {1}()", "F1"),
            ("Private Function F1(ByVal {0} As Long) As Long\nF1 = {1}\nEnd Function", "x = F1(7)", "n"),
            ("Private Function F1(ByVal {0} As Long) As Long\nF1 = {0}\nEnd Function", "x = F1({1}:=7)", "n"),
            ("", "GoTo {1}\nExit Sub\n{0}: x = 7", "Finish"),
            ("Private Const {0} As Long = 7", "x = {1}", "Value"),
            // A constant supplies the width in docs/vb6-fidelity-oracle/fixed-length-strings.md.
            ("Private Const {0} As Long = 7", "Dim s As String * {1}: x = Len(s)", "Width"),
            ("Private Enum {0}\nSeven = 7\nEnd Enum", "x = {1}.Seven", "NumberKind"),
            ("Private Enum NumberKind\n{0} = 7\nEnd Enum", "x = NumberKind.{1}", "Seven"),
            ("Private Type RecordType\n{0} As Long\nEnd Type", "Dim r As RecordType: r.{0} = 7: x = r.{1}", "Value"),
        })
        {
            rows.Add(declarations, body, $"[{name}]", name);
            rows.Add(declarations, body, name, $"[{name}]");
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(DeclarationSpellings))]
    public async Task DeclarationAndUseInBothSpellings(string declarations, string body, string declaration, string use)
    {
        await Run($"""
            Option Explicit
            {string.Format(declarations, declaration, use)}
            Sub Main()
                Dim x As Long
                {string.Format(body, declaration, use)}
                Debug.Print x
            End Sub
            Main
            """);
        AssertDebugLog([new(7L)]);
    }

    [Theory]
    [InlineData("RecordType")]
    [InlineData("[RecordType]")]
    [InlineData("[RecordType]", "RecordType")]
    public async Task BracketedTypeDeclaration(string type, string declared = "[RecordType]")
    {
        await Run($"""
            Option Explicit
            Private Type {declared}
                Value As Long
            End Type
            Sub Main()
                Dim r As {type}
                r.Value = 7
                Debug.Print r.Value
            End Sub
            Main
            """);
        AssertDebugLog([new(7L)]);
    }

    [Theory]
    [InlineData("[NativeProbe]", "NativeProbe")]
    [InlineData("NativeProbe", "[NativeProbe]")]
    public async Task DeclareBindsBeforeTheNativeCallRefusal(string declaration, string use)
    {
        // The name binds as for a Sub in #9176. The native call still reaches HexIDE's #6383 refusal.
        Func<Task> run = () => Run($"""
            Private Declare Sub {declaration} Lib "unused.so" ()
            Sub Main()
                Call {use}()
            End Sub
            Main
            """);
        await run.Should().ThrowAsync<NotImplementedException>()
            .WithMessage($"*Calling {declaration} in unused.so*#6383*");
    }

    [Theory]
    [InlineData("[P]", "P")]
    [InlineData("P", "[P]")]
    public async Task PropertyDeclarationAndUse(string declaration, string use)
    {
        await RunClasses($"""
            Option Explicit
            Sub Main()
                Dim q As New K
                q.{use} = 7
                Debug.Print q.{use}
            End Sub
            Main
            """, ("K", $"""
            Private stored As Long

            Public Property Get {declaration}() As Long
                {use} = stored
            End Property

            Public Property Let {declaration}(ByVal arg As Long)
                stored = arg
            End Property
            """));
        AssertDebugLog([new(7L)]);
    }

    [Theory]
    [InlineData("[Tick]", "Tick")]
    [InlineData("Tick", "[Tick]")]
    public async Task EventDeclarationAndUse(string declaration, string use)
    {
        await RunClasses("""
            Dim q As New Listener
            q.Start
            """,
            ("Clock", $"""
                Public Event {declaration}(ByVal n As Long)
                Public Sub Fire()
                    RaiseEvent {use}(7)
                End Sub
                """),
            ("Listener", """
                Private WithEvents src As Clock
                Public Sub Start()
                    Set src = New Clock
                    src.Fire
                End Sub
                Private Sub src_Tick(ByVal n As Long)
                    Debug.Print n
                End Sub
                """));
        AssertDebugLog([new(7L)]);
    }

    [Theory]
    [InlineData("Dim [Next] As Long: [Next] = 7", "[Next]", "7")]
    [InlineData("Dim c As New Collection: c.Add 7, \"a key\"", "c![a key]", "7")]
    [InlineData("Dim c As New Collection", "TypeName(c.[_NewEnum])", "Unknown")]
    public async Task NamesThatRequireBrackets(string setup, string read, string expected)
    {
        // The Collection cases are also recorded in docs/vb6-fidelity-oracle/collection.md.
        await Run($"""
            Option Explicit
            Sub Main()
                {setup}
                Debug.Print {read}
            End Sub
            Main
            """);
        written.ToString().Trim().Should().Be(expected);
    }

    [Fact]
    public async Task LocalsKeepsTheDeclarationSpelling()
    {
        var (interpreter, debugger) = NewDebuggable("""
            Sub [Work]()
                Dim [n] As Long
                n = 7
                Debug.Print [n]
            End Sub
            Call [Work]()
            """);
        debugger.SetBreakpoints("Module1", [4]);
        var stopped = new TaskCompletionSource<StoppedInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        debugger.Stopped += info => stopped.TrySetResult(info);

        var run = interpreter.Execute();
        try
        {
            await stopped.Task.Guarded();
            var locals = debugger.GetLocals()!;
            locals.Context.Should().Be("Module1.[Work]");
            locals.Locals.Should().ContainSingle(node => node.Name == "[n]").Which.Value.Should().Be("7");
            debugger.GetCallStack()[0].ProcName.Should().Be("[Work]");
        }
        finally
        {
            debugger.Stop();
            await run.Guarded();
        }
    }

    [Fact]
    public async Task ErrorPlaceKeepsTheProcedureSpelling()
    {
        Func<Task> run = () => Run("""
            Sub [Work]()
                Err.Raise 5
            End Sub
            Call [Work]()
            """);

        var error = (await run.Should().ThrowAsync<VBRunTimeException>()).Which;
        var place = ErrorPlace.Of(error)!.Value;
        place.Procedure.Should().Be("[Work]");
        place.Location.Line.Should().Be(2);
    }

    [Theory]
    [InlineData("[_First]")]
    [InlineData("[a b]")]
    public async Task EnumNamesThatRequireBrackets(string member)
    {
        // See docs/vb6-fidelity-oracle/enums.md and the underscore-led names measured for #5831.
        await Run($"""
            Option Explicit
            Private Enum E1
                {member} = 7
            End Enum
            Sub Main()
                Debug.Print {member}, E1.{member}
            End Sub
            Main
            """);
        AssertDebugLog([new(7L), new(7L)]);
    }

    // The places that VB6 was asked about on 31 December and that weren't in the tables above.
    [Theory]
    [InlineData("Dim g As [K]: Set g = New K: Debug.Print g.V", 9)]
    [InlineData("Dim g As K: Set g = New [K]: Debug.Print g.V", 9)]
    [InlineData("Dim g As New [K]: Debug.Print g.V", 9)]
    [InlineData("Dim g As Object: Set g = New K: Debug.Print TypeOf g Is [K]", true)]
    [InlineData("Dim c As [Collection]: Set c = New [Collection]: c.Add 1: Debug.Print c.Count", 1)]
    [InlineData("Debug.Print [VBA].Len(\"abc\")", 3)]
    [InlineData("Debug.Print VBA.[Len](\"abc\")", 3)]
    [InlineData("Debug.Print [M1].Total", 5)]
    [InlineData("[M1].Total = 6: Debug.Print M1.Total", 6)]
    [InlineData("Debug.Print Read(New K)", 9)]
    public async Task Types_classes_and_what_stands_before_a_dot(string statements, object expected)
    {
        await RunModulesAndClasses($"""
            Private Function Read(ByVal x As [K]) As Long
                Read = x.V
            End Function
            Sub Main()
                M1.Total = 5
                {statements}
            End Sub
            Main
            """, [("M1", "Public Total As Long")], [("K", "Public Property Get V() As Long\nV = 9\nEnd Property")]);
        AssertDebugLog([expected is int whole ? new Vb6Value((long)whole) : new Vb6Value((bool)expected)]);
    }
}
