using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// vb6.exe SP6, native and p-code, measured 2026-11-18: https://github.com/hexide-io/HexIDE/issues/4681.
// Error 91 text: docs/vb6-fidelity-oracle/a-member-used-on-something-that-is-not-an-object.md.
public class ClockStatementTests : BaseVBTestFixture
{
    public static IEnumerable<object[]> MeasuredRows()
    {
        foreach (var statement in new[] { "Date", "Time", "Date$", "Time$" })
        {
            foreach (var (setup, value, error) in new (string, string, int)[]
            {
                ("", "Date", 70),
                ("", "CStr(Date)", 70),
                ("", "Now", 70),
                ("Dim v As Variant\nv = Date\n", "v", 70),
                ("Dim v As Variant\nv = CStr(Date)\n", "v", 70),
                ("", "CDbl(Date)", 13),
                ("", "\"garbage\"", 13),
                ("", "\"\"", 13),
                ("", "Null", 13),
                ("Dim a(1) As Integer\n", "a", 13),
                ("Dim o As Object\n", "o", 91)
            })
                yield return [statement, setup, value, error];
        }
    }

    // SP6 native and p-code, Basic User: https://github.com/hexide-io/HexIDE/issues/4733
    // Measurement: https://github.com/hexide-io/HexIDE/pull/4777.
    public static IEnumerable<object[]> AdditionalMeasuredRows()
    {
        foreach (var statement in new[] { "Date", "Time", "Date$", "Time$" })
            foreach (var (value, error) in new (string, int)[]
            {
                ("CInt(5)", 13), ("CLng(5)", 13), ("CByte(5)", 13), ("CSng(5)", 13),
                ("CLng(Date)", 13), ("CCur(CLng(Date))", 13), ("CDec(CLng(Date))", 13),
                ("-1", 13), ("True", 13), ("Empty", 13), ("CVErr(5)", 13),
                ("CInt(0)", 13), ("CSng(0.5)", 13), ("CCur(0.5)", 13),
                ("\"12/31/9999\"", 70), ("\"1/1/100\"", 70), ("\"1/1/99\"", 70),
                ("CDate(-1)", 70), ("\"1/1/10000\"", 13), ("\"25:00\"", 13)
            })
                yield return [statement, value, error];
    }

    [Theory]
    [MemberData(nameof(AdditionalMeasuredRows))]
    public async Task AdditionalMeasuredConversionBeforePermission(string statement, string value, int error)
    {
        await Run($"On Error Resume Next\n{statement} = {value}\nDebug.Print Err.Number");
        AssertDebugLog([new Vb6Value((long)error)]);
    }

    [Theory]
    [InlineData("Date", "ClockValue")]
    [InlineData("Date", "Object")]
    [InlineData("Time", "ClockValue")]
    [InlineData("Time", "Object")]
    [InlineData("Date$", "ClockValue")]
    [InlineData("Date$", "Object")]
    [InlineData("Time$", "ClockValue")]
    [InlineData("Time$", "Object")]
    public async Task DateDefaultMemberIsRead(string statement, string declaredType)
    {
        await RunClasses($"Dim c As {declaredType}\nSet c = New ClockValue\nOn Error Resume Next\n{statement} = c\nDebug.Print Err.Number",
            ("ClockValue", "Public Function Value() As Date\nAttribute Value.VB_UserMemId = 0\nValue = Date\nEnd Function\n"));
        AssertDebugLog([new Vb6Value(70L)]);
    }

    // SP6 native and p-code, unelevated: https://github.com/hexide-io/HexIDE/issues/7557
    // Measurement: https://github.com/hexide-io/HexIDE/pull/7682.
    [Theory]
    [InlineData("Date")]
    [InlineData("Time")]
    [InlineData("Date$")]
    [InlineData("Time$")]
    public async Task ObjectWithoutDefaultMemberRaises438(string statement)
    {
        await RunClasses($"Dim c As ClockValue\nSet c = New ClockValue\nOn Error Resume Next\n{statement} = c\nDebug.Print Err.Number",
            ("ClockValue", "Public Tag As Long\n"));
        AssertDebugLog([new Vb6Value(438L)]);
    }

    public static IEnumerable<object[]> NonDateDefaultRows()
    {
        foreach (var statement in new[] { "Date", "Time" })
            foreach (var (type, value) in new[] { ("Integer", "5"), ("Double", "5#"), ("Boolean", "True"),
                ("Variant", "Empty"), ("Variant", "Null") })
                yield return [statement, type, value];
        foreach (var statement in new[] { "Date", "Time", "Date$", "Time$" })
            yield return [statement, "Long", "5"];
    }

    [Theory]
    [MemberData(nameof(NonDateDefaultRows))]
    public async Task NonDateOrStringDefaultRaises13(string statement, string type, string value)
    {
        await RunClasses($"Dim c As ClockValue\nSet c = New ClockValue\nOn Error Resume Next\n{statement} = c\nDebug.Print Err.Number",
            ("ClockValue", $"Public Function Value() As {type}\nAttribute Value.VB_UserMemId = 0\nValue = {value}\nEnd Function\n"));
        AssertDebugLog([new Vb6Value(13L)]);
    }

    [Theory]
    [InlineData("Date", "Nothing")]
    [InlineData("Time", "Nothing")]
    [InlineData("Date$", "Nothing")]
    [InlineData("Time$", "Nothing")]
    [InlineData("Date", "New ClockDate")]
    [InlineData("Time", "New ClockDate")]
    public async Task ObjectDefaultRaises13WithoutReadingASecondDefault(string statement, string value)
    {
        await RunClasses($"Dim c As ClockValue\nSet c = New ClockValue\nOn Error Resume Next\n{statement} = c\nDebug.Print Err.Number",
            ("ClockValue", $"Public Function Value() As Object\nAttribute Value.VB_UserMemId = 0\nSet Value = {value}\nEnd Function\n"),
            ("ClockDate", "Public Function Value() As Date\nAttribute Value.VB_UserMemId = 0\nDebug.Print \"Second default read\"\nValue = Date\nEnd Function\n"));
        AssertDebugLog([new Vb6Value(13L)]);
    }

    [Theory]
    [InlineData("Date", "ClockValue")]
    [InlineData("Date", "Object")]
    [InlineData("Time", "ClockValue")]
    [InlineData("Time", "Object")]
    public async Task StringDefaultMemberIsRead(string statement, string declaredType)
    {
        await RunClasses($"Dim c As {declaredType}\nSet c = New ClockValue\nOn Error Resume Next\n{statement} = c\nDebug.Print Err.Number",
            ("ClockValue", "Public Function Value() As String\nAttribute Value.VB_UserMemId = 0\nValue = CStr(Date)\nEnd Function\n"));
        AssertDebugLog([new Vb6Value(70L)]);
    }

    [Theory]
    [InlineData("Date", "Text1")]
    [InlineData("Date", "o")]
    [InlineData("Time", "Text1")]
    [InlineData("Time", "o")]
    public async Task TextBoxDefaultMemberIsRead(string statement, string value)
    {
        context.AllocVariable(rootEnv, "Text1", new Vb6Value(new VBTextBox()));
        await Run($"""
            Text1.Text = CStr(Date)
            Dim o As Object
            Set o = Text1
            On Error Resume Next
            {statement} = {value}
            Debug.Print Err.Number
            """);
        AssertDebugLog([new Vb6Value(70L)]);
    }

    [Theory]
    [MemberData(nameof(MeasuredRows))]
    public async Task MeasuredConversionBeforePermission(string statement, string setup, string value, int error)
    {
        var before = DateTime.Now;
        await Run(setup + $"""
            On Error Resume Next
            {statement} = {value}
            Debug.Print Err.Number
            Debug.Print Err.Description
            Debug.Print CDbl(Date)
            Debug.Print CDbl(Time)
            """);
        var after = DateTime.Now;
        debug[0].Should().Be(new Vb6Value((long)error));
        debug[1].Should().Be(new Vb6Value(error == 70 ? "Permission denied" : error == 13 ? "Type mismatch" : "Object variable or With block variable not set"));
        ((double)debug[2].Value!).Should().BeOneOf(before.Date.ToOADate(), after.Date.ToOADate());
        var time = (double)debug[3].Value!;
        // Time reads whole seconds; allow the second containing either end, including midnight.
        var start = Math.Floor(before.TimeOfDay.TotalSeconds) / 86400;
        var end = Math.Floor(after.TimeOfDay.TotalSeconds) / 86400;
        (start <= end ? time >= start && time <= end : time >= start || time <= end).Should().BeTrue();
    }
}
