using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 native and p-code, https://github.com/hexide-io/HexIDE/issues/9348, sections 1, 3 and 4.
public class PictureValueTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("LoadPicture()")]
    [InlineData("LoadPicture(\"\")")]
    [InlineData("Screen.MouseIcon")]
    public async Task EmptyPictureMembers(string source)
    {
        await Run($"""
            Dim p As Object
            Set p = {source}
            Debug.Print p.Handle, p.Type, p.Width, p.Height, TypeName(p), p Is Nothing
            """);
        debug.Select(v => v.Value).Should().Equal(0L, (short)0, 0L, 0L, "Picture", false);
    }

    [Theory]
    [InlineData("If p Then Debug.Print True Else Debug.Print False", false)]
    [InlineData("If Not p Then Debug.Print True Else Debug.Print False", true)]
    [InlineData("Debug.Print p = 0", true)]
    [InlineData("x = p: Debug.Print TypeName(x)", "Long")]
    [InlineData("x = p: Debug.Print x", 0L)]
    [InlineData("Debug.Print VarType(p)", (short)3)]
    [InlineData("Debug.Print CLng(p)", 0L)]
    [InlineData("Debug.Print CStr(p)", "0")]
    [InlineData("Debug.Print p & \"\"", "0")]
    [InlineData("Debug.Print p", 0L)]
    [InlineData("Debug.Print Hex$(p)", "0")]
    [InlineData("Debug.Print Str$(p)", " 0")]
    [InlineData("Debug.Print CBool(p)", false)]
    [InlineData("Debug.Print p + 1", 1L)]
    [InlineData("Debug.Print -p", 0L)]
    [InlineData("Debug.Print p Or 1", 1L)]
    [InlineData("Debug.Print p = \"0\"", true)]
    [InlineData("Debug.Print IIf(p, 1, 2)", (short)2)]
    [InlineData("Debug.Print Format$(p)", "0")]
    [InlineData("Select Case p\nCase 0\nDebug.Print True\nEnd Select", true)]
    [InlineData("Dim a(0) As String: a(0) = \"first\": Debug.Print a(p)", "first")]
    [InlineData("Debug.Print IsNumeric(p)", true)]
    [InlineData("Debug.Print IsObject(p)", true)]
    [InlineData("Debug.Print TypeName(CVar(p))", "Picture")]
    [InlineData("Debug.Print TypeOf p Is StdPicture", true)]
    [InlineData("Debug.Print TypeOf p Is IPicture", true)]
    [InlineData("Debug.Print CallByName(p, \"Handle\", VbGet)", 0L)]
    public async Task EmptyPictureUsedAsValue(string statement, object expected)
    {
        await Run($"Dim p As Object, x\nSet p = LoadPicture()\n{statement}\n");
        debug.Select(v => v.Value).Should().Equal(expected);
    }

    [Theory]
    [InlineData("Debug.Print p.hPal", -2147467259L)]
    [InlineData("p.hPal = 0", -2147467259L)]
    [InlineData("Debug.Print p.Attributes", 438L)]
    [InlineData("Debug.Print p.CurDC", 438L)]
    [InlineData("Debug.Print p.KeepOriginalFormat", 438L)]
    [InlineData("p.Attributes = 0", 438L)]
    [InlineData("p.CurDC = 0", 438L)]
    [InlineData("p.KeepOriginalFormat = True", 438L)]
    [InlineData("p.Handle = 0", 438L)]
    [InlineData("p.Type = 0", 438L)]
    [InlineData("p.Width = 0", 438L)]
    [InlineData("p.Height = 0", 438L)]
    [InlineData("p.Render", 450L)]
    public async Task EmptyPictureMemberErrors(string statement, long number)
    {
        await Run($"Dim p As Object\nSet p = LoadPicture()\nOn Error Resume Next\n{statement}\nDebug.Print Err.Number, Err.Description");
        debug[0].Value.Should().Be(number);
        if (number == -2147467259L)
            debug[1].Value.Should().Be("Method '~' of object '~' failed");
    }

    [Theory]
    [InlineData("Type", (short)-1)]
    [InlineData("Handle", 0L)]
    [InlineData("Width", 0L)]
    public async Task NewStdPictureInitializesAfterTheFirstRead(string member, object first)
    {
        await Run($"""
            Dim p As StdPicture
            Set p = New StdPicture
            Debug.Print p.{member}, p.Type, p.Handle
            """);
        debug.Select(v => v.Value).Should().Equal(first, (short)0, 0L);
    }

    [Fact]
    public async Task TheDefaultMemberInitializesANewStdPicture()
    {
        await Run("""
            Dim p As New StdPicture
            Debug.Print (p = 0), p.Type
            """);
        debug.Select(v => v.Value).Should().Equal(true, (short)0);
    }

    [Theory]
    [InlineData("Debug.Print p.Handle")]
    [InlineData("Debug.Print p = 0")]
    [InlineData("If p Then Debug.Print True")]
    [InlineData("Debug.Print CLng(p)")]
    public async Task AStdPictureVariableThatIsNothingRaises91(string statement)
    {
        await Run($"Dim p As StdPicture\nOn Error GoTo Trap\n{statement}\nExit Sub\nTrap:\nDebug.Print Err.Number");
        debug.Select(v => v.Value).Should().Equal(91L);
    }
}
