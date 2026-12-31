// SPDX-License-Identifier: MIT
using HexIDE.VbLspServer;

namespace HexIDE.VbLspServer.Tests;

public class VbFormatterTests
{
    [Fact]
    public void Format_NormalizesKeywordCasing()
    {
        var input = "dim x as integer";
        var result = VbFormatter.Format(input);
        result.Should().Be("Dim x As Integer");
    }

    [Fact]
    public void Format_IndentsSubBody()
    {
        var input = "Sub Test()\nDim x As Integer\nx = 1\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be("Sub Test()\n    Dim x As Integer\n    x = 1\nEnd Sub");
    }

    [Fact]
    public void Format_IndentsNestedBlocks()
    {
        var input = "Sub Test()\nIf True Then\nx = 1\nEnd If\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    If True Then\n        x = 1\n    End If\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesElse()
    {
        var input = "Sub Test()\nIf True Then\nx = 1\nElse\nx = 2\nEnd If\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    If True Then\n        x = 1\n    Else\n        x = 2\n    End If\nEnd Sub");
    }

    // Bug-hunt MED: ElseIf was matched as BOTH a mid-block line and an If opener, adding a second indent level, so
    // the ElseIf body was 8-indented (not 4) and End If pulled in with it. Each ElseIf compounded it.
    [Fact]
    public void Format_HandlesElseIf()
    {
        var input = "Sub Test()\nIf True Then\nx = 1\nElseIf False Then\nx = 2\nEnd If\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    If True Then\n        x = 1\n    ElseIf False Then\n        x = 2\n    End If\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesForLoop()
    {
        var input = "Sub Test()\nFor i = 1 To 10\nDebug.Print i\nNext\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    For i = 1 To 10\n        Debug.Print i\n    Next\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesSelectCase()
    {
        var input = "Sub Test()\nSelect Case x\nCase 1\ny = 1\nCase 2\ny = 2\nEnd Select\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    Select Case x\n    Case 1\n        y = 1\n    Case 2\n        y = 2\n    End Select\nEnd Sub");
    }

    [Fact]
    public void Format_PreservesStringContent()
    {
        var input = "dim x as string\nx = \"hello dim world\"";
        var result = VbFormatter.Format(input);
        result.Should().Be("Dim x As String\nx = \"hello dim world\"");
    }

    [Fact]
    public void Format_PreservesComments()
    {
        var input = "dim x as integer ' this is a dim comment";
        var result = VbFormatter.Format(input);
        result.Should().Be("Dim x As Integer ' this is a dim comment");
    }

    [Fact]
    public void Format_ReturnsNullWhenNoChangesNeeded()
    {
        var input = "Sub Test()\n    Dim x As Integer\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().BeNull();
    }

    [Fact]
    public void Format_HandlesMixedCaseKeywords()
    {
        var input = "PUBLIC SUB test()\nDIM x AS INTEGER\nEND SUB";
        var result = VbFormatter.Format(input);
        result.Should().Be("Public Sub test()\n    Dim x As Integer\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesDoLoop()
    {
        var input = "Sub Test()\nDo While True\nx = 1\nLoop\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    Do While True\n        x = 1\n    Loop\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesWithBlock()
    {
        var input = "Sub Test()\nWith obj\n.Name = \"hi\"\nEnd With\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Sub Test()\n    With obj\n        .Name = \"hi\"\n    End With\nEnd Sub");
    }

    [Fact]
    public void Format_HandlesEnumBlock()
    {
        var input = "Public Enum Colors\nRed\nGreen\nBlue\nEnd Enum";
        var result = VbFormatter.Format(input);
        result.Should().Be(
            "Public Enum Colors\n    Red\n    Green\n    Blue\nEnd Enum");
    }

    [Fact]
    public void Format_PreservesBlankLines()
    {
        var input = "Sub Test()\n\nx = 1\nEnd Sub";
        var result = VbFormatter.Format(input);
        result.Should().Be("Sub Test()\n\n    x = 1\nEnd Sub");
    }

    [Theory]
    [InlineData("For i = 1 To 3: Next")]
    [InlineData("Do While Busy: DoEvents: Loop")]
    [InlineData("While Busy: DoEvents: Wend")]
    [InlineData("With a: .b = 1: End With")]
    [InlineData("Do: DoEvents: Loop")]
    [InlineData("x = 0: For i = 1 To 3: Next: Do: Loop")]
    public void Format_BalancedStatementsLeaveTheRestOfTheModuleAlone(string statements)
    {
        var input = $"Sub T()\n    {statements}\n    x = 1\nEnd Sub\n\nSub U()\n    z = 1\nEnd Sub";
        CheckFormat(input, input);
    }

    [Fact]
    public void Format_OpensAndClosesBlocksAfterSeparators()
    {
        CheckFormat(
            "Sub T()\nx = 0: For i = 1 To 3\nx = 1: Next\nx = 2\nEnd Sub",
            "Sub T()\n    x = 0: For i = 1 To 3\n        x = 1: Next\n    x = 2\nEnd Sub");
    }

    [Theory]
    [InlineData("Next j, i", "    Next j, i")]
    [InlineData("Next j, _\n     i ' a,b", "    Next j, _\n         i ' a,b")]
    public void Format_NextClosesAllNamedLoops(string next, string expectedNext)
    {
        CheckFormat(
            $"Sub T()\nFor i = 1 To 3\nFor j = 1 To 2\nx = 0\n{next}\nx = 1\nEnd Sub",
            $"Sub T()\n    For i = 1 To 3\n        For j = 1 To 2\n            x = 0\n{expectedNext}\n    x = 1\nEnd Sub");
    }

    [Fact]
    public void Format_ContinuedCallKeepsItsAlignment()
    {
        var input = "Sub T()\n    MsgBox \"a\" & _\n           \"b\", _\n           vbOKOnly\nEnd Sub";
        CheckFormat(input, input);
    }

    [Theory]
    [InlineData("MsgBox \"a\" & _\n       \"b\", _\n       vbOKOnly", "    MsgBox \"a\" & _\n           \"b\", _\n           vbOKOnly")]
    [InlineData("        MsgBox \"a\" & _\n   \"b\", _\n          vbOKOnly", "    MsgBox \"a\" & _\n\"b\", _\n      vbOKOnly")]
    public void Format_ContinuedLinesMoveWithTheirFirstLine(string call, string expectedCall)
    {
        CheckFormat($"Sub T()\n{call}\nEnd Sub", $"Sub T()\n{expectedCall}\nEnd Sub");
    }

    [Fact]
    public void Format_ContinuedDeclareKeepsItsAlignment()
    {
        CheckFormat(
            "  Private Declare Function GetTickCount Lib _\n      \"kernel32\" () As Long\n",
            "Private Declare Function GetTickCount Lib _\n    \"kernel32\" () As Long\n");
    }

    [Fact]
    public void Format_ContinuedIfUsesTheWholeStatement()
    {
        CheckFormat(
            "Sub T()\nIf Busy _\n   Then\nx = 1\nEnd If\nIf Busy Then _\n   x = 2\nx = 3\nEnd Sub",
            "Sub T()\n    If Busy _\n       Then\n        x = 1\n    End If\n    If Busy Then _\n       x = 2\n    x = 3\nEnd Sub");
    }

    [Theory]
    [InlineData("    Oops:", "Oops:")]
    [InlineData("    error:", "error:")]
    [InlineData("    Oops: For i = 1 To 3: Next", "Oops: For i = 1 To 3: Next")]
    [InlineData("    Oops _\n    : x = 1", "Oops _\n: x = 1")]
    [InlineData("    10  x = 1", "10  x = 1")]
    [InlineData("    10:  msgbox \"Hi\"  ", "10:  msgbox \"Hi\"  ")]
    [InlineData("    10  For i = 1 To 3", "10  For i = 1 To 3")]
    public void Format_LabelsAndLineNumbersStayAtTheLeftEdge(string labeled, string expectedLabel)
    {
        var body = labeled.EndsWith("To 3", StringComparison.Ordinal) ? "        x = 2\n    Next" : "    x = 2";
        CheckFormat($"Sub T()\n{labeled}\n{body}\nEnd Sub", $"Sub T()\n{expectedLabel}\n{body}\nEnd Sub");
    }

    [Theory]
    [InlineData("    For i = 1 To 3 ' : Next")]
    [InlineData("    For i = 1 To 3: rEm : next dim as")]
    [InlineData("    For i = 1 To UBound(Arr, Dimension:=1)")]
    [InlineData("    For i = 1 To Len(\"a\"\": Next\")")]
    public void Format_IgnoresColonsInsideCommentsLiteralsAndNamedArguments(string line)
    {
        var input = $"Sub T()\n{line}\n        x = 1\n    Next\n    x = 2\nEnd Sub";
        CheckFormat(input, input);
    }

    [Theory]
    [InlineData("Check(Flag:=True)")]
    // The combined date and time row in docs/vb6-fidelity-oracle/file-number-hashes-and-date-literals.md.
    [InlineData("d > #1/2/2003 10:30 PM#")]
    public void Format_OnlyStatementSeparatorsSplitTheIfCondition(string condition)
    {
        var input = $"Sub T()\n    If {condition} Then\n        x = 1\n    End If\nEnd Sub";
        CheckFormat(input, input);
    }

    [Theory]
    [InlineData("If x Then x = 1: x = 2")]
    [InlineData("If x Then: Else: x = 2")]
    public void Format_SingleLineIfDoesNotOpenABlock(string statement)
    {
        var input = $"Sub T()\n    {statement}\n    x = 3\nEnd Sub";
        CheckFormat(input, input);
    }

    [Fact]
    public void Format_DeclaredNamesKeepEachUseAsWritten()
    {
        CheckFormat(
            "sub T()\ndim left as long\nleft = 1\nLEFT = left + len(\"left\") ' left\nend sub",
            "Sub T()\n    Dim left As Long\n    left = 1\n    LEFT = left + Len(\"left\") ' left\nEnd Sub");
    }

    [Theory]
    [InlineData("Sub T(ByVal left As Long, Optional right = 1, ParamArray len())")]
    [InlineData("Private Declare Sub T Lib \"x\" (left As Long, _\n    right As Long, ByRef len As Long)")]
    [InlineData("Event T(left As Long, right, len)")]
    [InlineData("Property Get T(left, right, len)")]
    [InlineData("Private Type T\n    left As Long\n    right(1 To 2) As Long\n    len As String * 4\nEnd Type")]
    public void Format_ParametersAndFieldsKeepEachUseAsWritten(string declaration)
    {
        var uses = declaration.StartsWith("Property", StringComparison.Ordinal) ? "    a = left(b, right) + len(c)\nEnd Property"
            : declaration.StartsWith("Sub", StringComparison.Ordinal) ? "    a = left(b, right) + len(c)\nEnd Sub"
            : "\nSub U()\n    a = left(b, right) + len(c)\nEnd Sub";
        CheckFormat($"{declaration}\n{uses}", $"{declaration}\n{uses}");
        CheckFormat($"{declaration}\n{uses}".Replace("a = left", "a = MID", StringComparison.Ordinal),
            $"{declaration}\n{uses}".Replace("a = left", "a = Mid", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("            If _\n  .b Then c", "        If _\n .b Then c")]
    [InlineData("If _\n.b Then c", "        If _\n.b Then c")]
    [InlineData("            c = d _\n  !e", "        c = d _\n !e")]
    [InlineData("If _\n  .b Then c", "        If _\n          .b Then c")]
    public void Format_ADotOrBangKeepsTheSpaceBeforeItOrItsLack(string statement, string expected)
    {
        CheckFormat($"Sub T()\n    With a\n{statement}\n    End With\nEnd Sub", $"Sub T()\n    With a\n{expected}\n    End With\nEnd Sub");
    }

    [Fact]
    public void Format_StandaloneRemAndBracketedNamesKeepTheirText()
    {
        CheckFormat(
            "Sub T()\nrEm: dim left\ndebug.print [left]\nEnd Sub",
            "Sub T()\n    rEm: dim left\n    Debug.Print [left]\nEnd Sub");
    }

    [Fact]
    public void Format_ContinuedRemDoesNotReadTheNextLineAsCode()
    {
        // VB6's continued Rem row in docs/vb6-fidelity-oracle/line-continuations-and-statement-separators.md.
        var input = "Sub T()\n    For i = 1 To 3\n        Rem : next _\n          next i\n        x = 1\n    Next\nEnd Sub";
        CheckFormat(input, input);
        CheckFormat(input.Replace("        Rem", "Rem", StringComparison.Ordinal), input);
    }

    [Fact]
    public void Format_ContinuedStringKeepsWhitespaceThatMayBePartOfItsValue()
    {
        // The Debug.Print row in docs/vb6-fidelity-oracle/line-continuations-and-statement-separators.md.
        var input = "Sub T()\n    Debug.Print \"A _\nB\"\nEnd Sub";
        CheckFormat(input, input);
    }

    [Fact]
    public void Format_OnlyChangesTheIntendedLinesInALongModule()
    {
        var before = new List<string>
        {
            "Attribute VB_Name = \"Module1\"",
            "Private Declare Function GetTickCount Lib _",
            "    \"kernel32\" () As Long",
            "Dim left As Long",
            "",
            "Sub T()",
            "Attribute T.VB_Description = \"Test\"",
            "    For i = 1 To 3: Next",
            "    Do While Busy: DoEvents: Loop",
            "    While Busy: DoEvents: Wend",
            "    With a: .b = 1: End With",
            "    For i = 1 To 3",
            "        For j = 1 To 2",
            "            left = 1",
            "    Next j, i",
            "    MsgBox \"a\" & _",
            "           \"b\", _",
            "           vbOKOnly",
            "Oops:",
            "10  left = 1",
            "    rEm : next dim as",
            "    Debug.Print [right]",
        };
        for (var i = before.Count; i < 195; i++)
            before.Add("    left = left + 1");
        before.AddRange(["End Sub", "", "Sub U()", "z = 1", "End Sub"]);

        var expected = before.ToArray();
        expected[198] = "    z = 1";
        CheckFormat(string.Join('\n', before), string.Join('\n', expected));
        VbFormatter.Edits(string.Join('\n', before)).Should().Equal(
            new VbFormattingEdit(new LspRange(new LspPosition(198, 0), new LspPosition(198, 5)), "    z = 1"));
    }

    private static void CheckFormat(string input, string expected)
    {
        var once = VbFormatter.Format(input) ?? input;
        once.Should().Be(expected);
        VbFormatter.Format(once).Should().BeNull();
        VbFormatter.Edits(once).Should().BeEmpty();
    }
}
