using System.IO;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 /make and run measurements: https://github.com/hexide-io/HexIDE/issues/6602.
public class KeywordStatementCallTests : BaseVBTestFixture
{
    // All of these calls and labels were measured in docs/vb6-fidelity-oracle/which-words-can-be-names.md (#9149).
    public static TheoryData<string> BareCallNames => new()
    {
        "Alias", "Begin", "BeginProperty", "Binary", "Class", "Collection", "DefLngLng", "DefLngPtr",
        "EndProperty", "Lib", "Object", "Output", "Random", "Read", "Step", "Time", "Version"
    };

    public static TheoryData<string> LabelNames => new()
    {
        "Access", "Alias", "App", "AppActivate", "Append", "Asc", "Assert", "Base", "Beep", "Begin",
        "BeginProperty", "Binary", "ChDir", "ChDrive", "Chr", "Class", "Clipboard", "Cls", "Collection",
        "Command", "Compare", "Control", "CVDate", "DefLngLng", "DefLngPtr", "DeleteSetting", "Dir",
        "EndProperty", "EOF", "Explicit", "FileCopy", "Form", "Forms", "FreeFile", "Kill", "Left", "Lib",
        "Load", "Loc", "LOF", "MkDir", "Module", "Object", "Output", "Point", "Printer", "PtrSafe",
        "Random", "Read", "Reset", "Right", "RmDir", "Rnd", "SavePicture", "SaveSetting", "Screen",
        "SendKeys", "SetAttr", "Step", "Text", "Time", "Unload", "Version"
    };

    [Theory]
    [MemberData(nameof(BareCallNames))]
    public async Task Bare_keyword_calls_its_Sub(string name)
    {
        await Run($"""
            Private Sub {name}()
                Debug.Print "ran"
            End Sub
            Private Sub Invoke()
                {name}
            End Sub
            Invoke
            """);
        AssertDebugLog(["ran"]);
    }

    [Theory]
    [MemberData(nameof(BareCallNames))]
    public async Task Bare_keyword_passes_the_argument(string name)
    {
        await Run($"""
            Private Sub {name}(ByVal n As Long)
                Debug.Print n
            End Sub
            Private Sub Invoke()
                {name} 6
            End Sub
            Invoke
            """);
        AssertDebugLog([new Vb6Value(6L)]);
    }

    [Theory]
    [InlineData("DefLngLng")]
    [InlineData("DefLngPtr")]
    public void A_module_level_DefType_still_requires_its_range(string name)
    {
        var parse = () => new SyntaxChecker().Run(name + Environment.NewLine);
        parse.Should().Throw<VBCompileErrorException>();
    }

    [Theory]
    [MemberData(nameof(LabelNames))]
    public async Task GoTo_reaches_the_keyword_label(string name)
    {
        await Run($"""
            Private Sub Probe()
                GoTo {name}
                Debug.Print "skipped"
            {name}: Debug.Print "reached"
            End Sub
            Probe
            """);
        AssertDebugLog(["reached"]);
    }

    [Theory]
    [MemberData(nameof(LabelNames))]
    [InlineData("Return")] // HexIDE already accepts these two spellings outside a Type.
    public async Task Keyword_is_still_a_variable_and_an_explicit_Call(string name)
    {
        await RunModules($"""
            Private Sub Probe()
                Dim {name} As Long
                Let {name} = 6
                Debug.Print {name}
            End Sub
            Probe
            Call {name}(7)
            """, ("Calls", $"""
            Public Sub {name}(ByVal n As Long)
                Debug.Print n
            End Sub
            """));
        AssertDebugLog([new Vb6Value(6L), new Vb6Value(7L)]);
    }

    [Fact]
    public async Task Access_CallsTheLocalSub()
    {
        await RunClasses("""
            Dim form As New Form1
            form.LoadForm
            """, ("Form1", """
            Private Sub Access()
                Debug.Print "access ran"
            End Sub

            Public Sub LoadForm()
                Access
            End Sub
            """));
        AssertDebugLog(["access ran"]);
    }

    [Fact]
    public async Task Text_CallsThePublicSubInAnotherModule()
    {
        var path = Path.Combine(Path.GetTempPath(), "hexide-text-" + Guid.NewGuid() + ".txt");
        try
        {
            await RunModules("Text \"text ran\"", ("Writer", $$"""
                Public Sub Text(ByVal s As String)
                    Dim n As Integer
                    n = FreeFile
                    Open "{{path}}" For Output As #n
                    Print #n, s
                    Close #n
                End Sub
                """));
            File.ReadAllLines(path).Should().Equal("text ran");
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task GoTo_ReachesBeginLabel()
    {
        await Run("""
            Sub LoopToBegin()
                Dim n As Integer
            Begin:
                n = n + 1
                If n < 3 Then GoTo Begin
                Debug.Print CStr(n)
            End Sub
            LoopToBegin
            """);
        AssertDebugLog(["3"]);
    }

    [Fact]
    public async Task BeepWithArguments_CallsTheLocalSub()
    {
        await Run("""
            Private Sub Beep(ByVal Hz As Long, ByVal Ms As Long)
                Debug.Print "own beep " & Hz & " " & Ms
            End Sub
            Beep 440, 50
            """);
        AssertDebugLog(["own beep 440 50"]);
    }

    // #7132 updates the native-call refusal and #4820 supplies the off-Windows missing-library result.
    [Theory]
    [InlineData("kernel32")]
    [InlineData("native.so")]
    public async Task BeepWithArguments_UsesTheOrdinaryDeclareOutcome(string library)
    {
        var declaration = $"""
            Private Declare Function Beep Lib "{library}" (ByVal Freq As Long, ByVal Ms As Long) As Long

            """;
        if (OperatingSystem.IsWindows() || library == "native.so")
        {
            var run = () => Run(declaration + "Beep 440, 50");
            await run.Should().ThrowAsync<NotImplementedException>()
                .WithMessage($"Calling Beep in {library} isn't implemented yet: HexIDE doesn't call native code (#6383)");
        }
        else
        {
            await Run(declaration + """
                On Error Resume Next
                Beep 440, 50
                Debug.Print Err.Number
                Debug.Print Err.Description
                """);
            AssertDebugLog([new Vb6Value(53L), new Vb6Value("File not found: kernel32")]);
        }
    }

    [Theory]
    [InlineData("Access", "Syntax error")]
    [InlineData("Text \"text ran\"", "Syntax error")]
    [InlineData("Beep 440, 50", "Wrong number of arguments or invalid property assignment")]
    public async Task KeywordCallWithoutDeclaration_StillRefusesAtLoad(string statement, string message)
    {
        var run = () => Run($"""
            Sub Uncalled()
                {statement}
            End Sub
            Debug.Print "run started"
            """);
        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("Compile error:\n\n" + message);
        AssertDebugLog([]);
    }

    [Fact]
    public async Task BareBeep_CallsTheOwnSub()
    {
        await Run("""
            Private Sub Beep()
                Debug.Print "own beep"
            End Sub
            Beep
            Debug.Print "finished"
            """);
        // Measured since (#8845).
        AssertDebugLog(["own beep", "finished"]);
    }

    [Fact]
    public async Task OpenAccessRead_AndOptionCompareText_StillApply()
    {
        var path = Path.Combine(Path.GetTempPath(), "hexide-access-" + Guid.NewGuid() + ".txt");
        try
        {
            File.WriteAllText(path, "text ran\r\n");
            await Run($$"""
                Option Compare Text
                Open "{{path}}" For Input Access Read As #1
                Dim s As String
                Line Input #1, s
                Close #1
                Debug.Print s
                Debug.Print "text ran" = "TEXT RAN"
                """);
            AssertDebugLog(["text ran", true]);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("$")]
    [InlineData("")]
    public async Task RaiseEvent_ReachesErrorHandler(string suffix)
    {
        await RunClasses("""
            Dim form As New Form1
            form.LoadForm
            """, ("Class1", $$"""
                Public Event Error(ByVal Number As Long)

                Public Sub Fire()
                    RaiseEvent Error{{suffix}}(7)
                End Sub
                """), ("Form1", """
                Private WithEvents mSrc As Class1

                Private Sub mSrc_Error(ByVal Number As Long)
                    Debug.Print "error event " & Number
                End Sub

                Public Sub LoadForm()
                    Set mSrc = New Class1
                    mSrc.Fire
                End Sub
                """));
        AssertDebugLog(["error event 7"]);
    }

    // A guard, not a measurement: the keyword-call alternatives must not take an assignment to, or a read of, a
    // variable spelled like the keyword (#6602's review).
    [Fact]
    public async Task VariablesNamedLikeTheKeywords_AreStillAssigned()
    {
        await Run("""
            Sub UseThem()
                Dim Text As String, Access As Integer
                Text = "t"
                Access = 2
                Debug.Print Text & Access
            End Sub
            UseThem
            """);
        AssertDebugLog(["t2"]);
    }
}
