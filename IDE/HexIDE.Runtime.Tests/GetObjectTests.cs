using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

public class GetObjectTests : BaseVBTestFixture
{
    // VB6 SP6 native and p-code, measured in #9416. Include the statement and argument routes as well as Set.
    public static TheoryData<string, long, string> Errors => new()
    {
        { "Set x = GetObject(, \"Excel.Application\")", 429, "ActiveX component can't create object" },
        { "Set x = GetObject(, \"\")", 429, "ActiveX component can't create object" },
        { "Set x = GetObject(Class:=\"X.Y\")", 429, "ActiveX component can't create object" },
        { "Set x = GetObject(\"\", \"NoSuchClass\")", 429, "ActiveX component can't create object" },
        { """Set x = GetObject("data\absent.hexide")""", 432, "File name or class name not found during Automation operation" },
        { """Set x = GetObject("data\absent.hexide", "X.Y")""", 432, "File name or class name not found during Automation operation" },
        { "Set x = GetObject(\"\")", 5, "Invalid procedure call or argument" },
        { "GetObject Empty", 5, "Invalid procedure call or argument" },
        { "Call GetObject(Empty)", 5, "Invalid procedure call or argument" },
        { "Debug.Print IsObject(GetObject(Null))", 94, "Invalid use of Null" },
        { "Set x = GetObject(12)", -2147221020, "Automation error" },
    };

    [Theory]
    [MemberData(nameof(Errors))]
    public async Task ResumeNextContinuesAfterTheCall(string call, long number, string description)
    {
        await RunInDirectory($"""
            Sub Main()
                Dim x As Object
                On Error Resume Next
                {call}
                Debug.Print Err.Number, Err.Description, x Is Nothing
            End Sub
            Main
            """);
        AssertDebugLog([new(number), new(description), new(true)]);
    }

    [Theory]
    [MemberData(nameof(Errors))]
    public async Task OnErrorGoToReceivesTheErrorAndCanResume(string call, long number, string description)
    {
        await RunInDirectory($"""
            Sub Main()
                Dim x As Object
                On Error GoTo Handler
                {call}
                Debug.Print "resumed"
                Exit Sub
            Handler:
                Debug.Print Err.Number, Err.Description
                Resume Next
            End Sub
            Main
            """);
        AssertDebugLog([new(number), new(description), new("resumed")]);
    }

    [Fact]
    public async Task AByRefVariantIsReadAsThePath()
    {
        await Run("""
            Sub ReadPath(ByRef path As Variant)
                Dim x As Object
                On Error Resume Next
                Set x = GetObject(path)
                Debug.Print Err.Number, Err.Description, path
            End Sub
            Dim p As Variant
            p = 12
            ReadPath p
            """);
        AssertDebugLog([new(-2147221020L), new("Automation error"), new(12)]);
    }

    [Fact]
    public async Task ThePathCanComeFromAnObjectsDefaultMember()
    {
        await RunClasses("""
            Dim path As New PathSource, x As Object
            On Error Resume Next
            Set x = GetObject(Pathname:=path)
            Debug.Print Err.Number, Err.Description
            """, ("PathSource", """
            Public Property Get Value() As String
            Attribute Value.VB_UserMemId = 0
                Value = ""
            End Property
            """));
        AssertDebugLog([new(5L), new("Invalid procedure call or argument")]);
    }

    [Theory]
    [InlineData("""GetObject("winmgmts:root\cimv2")""", """winmgmts:root\cimv2""", "an unread referenced library")]
    [InlineData("""GetObject("new:{00000000-0000-0000-0000-000000000000}")""", "new:{00000000-0000-0000-0000-000000000000}", "an unread referenced library")]
    [InlineData("""GetObject("LDAP://RootDSE")""", "LDAP://RootDSE", "an unread referenced library")]
    [InlineData("""GetObject("data\present.hexide")""", """data\present.hexide""", "an unread referenced library")]
    [InlineData("""GetObject("data\present.hexide", "X.Y")""", """data\present.hexide""", "X")]
    [InlineData("""GetObject("", "ADODB.Connection")""", "ADODB.Connection", "ADODB")]
    public async Task ActivationThatMightSucceedRefusesEvenUnderResumeNext(string expression, string name, string library)
    {
        var run = () => RunInDirectory($"""
            Dim x As Object
            On Error Resume Next
            Debug.Print "before"
            Set x = {expression}
            Debug.Print "after"
            """);
        await run.Should().ThrowAsync<NotImplementedException>()
            .WithMessage($"{name} can't be made yet: HexIDE doesn't create objects from {library} (#7120)");
        AssertDebugLog([new("before")]);
    }

    [Fact]
    public async Task NoArgumentsUsesTheIntrinsicArgumentDiagnostic()
    {
        var run = () => Run("Dim x As Object\nSet x = GetObject()");
        await run.Should().ThrowAsync<VBCompileErrorException>().WithMessage("*Argument not optional*");
    }

    [Fact]
    public async Task TheExcelFallbackReachesCreateObject()
    {
        var run = () => Run("""
            Dim xl As Object
            On Error Resume Next
            Set xl = GetObject(, "Excel.Application")
            If xl Is Nothing Then Set xl = CreateObject("Excel.Application")
            """);
        await run.Should().ThrowAsync<NotImplementedException>()
            .WithMessage("Excel.Application can't be made yet: HexIDE doesn't create objects from Excel (#7120)");
    }

    [Fact]
    public async Task AProjectFunctionNamedGetObjectWins()
    {
        await Run("""
            Function GetObject(ByVal path As String) As String
                GetObject = path
            End Function
            Debug.Print GetObject("project function")
            """);
        AssertDebugLog([new("project function")]);
    }

    private async Task RunInDirectory(string code)
    {
        var directory = Directory.CreateTempSubdirectory("hexide-getobject-");
        try
        {
            Directory.CreateDirectory(Path.Combine(directory.FullName, "data"));
            await File.WriteAllTextAsync(Path.Combine(directory.FullName, "data", "present.hexide"), "test file",
                TestContext.Current.CancellationToken);
            await Run($"ChDir \"{directory.FullName.Replace("\"", "\"\"")}\"\n" + code);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
