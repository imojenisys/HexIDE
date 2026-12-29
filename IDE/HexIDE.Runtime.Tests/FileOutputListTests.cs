using System.IO;
using System.Text;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// VB6 SP6, native and p-code, #9195. Read back the bytes even on error: the next statement may start on the same line.
public class FileOutputListTests : BaseVBTestFixture, IDisposable
{
    private readonly string path = Path.GetTempFileName();
    public void Dispose() => File.Delete(path);

    private const string Money = """
        Private amount As Currency
        Public Property Get Value() As Currency
        Attribute Value.VB_UserMemId = 0
            Value = amount
        End Property
        Public Property Let Value(ByVal n As Currency)
            amount = n
        End Property
        """;

    private const string Setup = """
        Dim m As New Money, v As Variant, p As New Plain, o As Object, c As New Collection, z As Long
        m.Value = 12.5
        Set v = m
        """;

    private async Task Check(string statement, string expected, long error, string member = Money, string functions = "", string setup = Setup)
    {
        await RunClasses($$"""
            {{functions}}
            {{setup}}
            Open "{{path}}" For Output As #1
            On Error Resume Next
            {{statement}}
            Debug.Print Err.Number
            Close #1
            """, ("Money", member), ("Plain", "Public N As Long"));

        AssertDebugLog([new Vb6Value(error)]);
        File.ReadAllBytes(path).Should().Equal(Encoding.ASCII.GetBytes(expected));
    }

    [Theory]
    [InlineData("Print #1, \"a\"; 1 / z; 7", 11)]
    [InlineData("Write #1, \"a\", 1 / z, 7", 11)]
    [InlineData("Print #1, \"a\"; Spc(1 / z); 7", 11)]
    [InlineData("Write #1, \"a\", Spc(1 / z), 7", 11)]
    [InlineData("Print #1, \"a\"; Tab(1 / z); 7", 11)]
    [InlineData("Write #1, \"a\", Tab(1 / z), 7", 11)]
    [InlineData("Print #1, \"a\"; (p); 7", 438)]
    [InlineData("Write #1, 5, (p), 6", 438)]
    // The first error wins, left to right.
    [InlineData("Print #1, \"a\"; 1 / z; (p)", 11)]
    [InlineData("Write #1, 5, (p), 1 / z", 438)]
    public Task A_failed_expression_writes_nothing(string statement, long error) => Check(statement, "", error);

    [Theory]
    [InlineData("Print #1, \"a\"; m; 1 / z")]
    [InlineData("Write #1, \"a\", m, 1 / z")]
    public Task A_later_error_prevents_even_the_read_of_the_default(string statement) =>
        Check(statement, "", 11, Money.Replace("Value = amount", "Debug.Print \"read\": Value = amount"));

    [Fact]
    public Task Print_reads_the_member_after_the_last_call() =>
        Check("Print #1, m; SetTo99(m)", " 99  1 \r\n", 0, functions: """
            Function SetTo99(ByVal item As Money) As Long
                item.Value = 99
                SetTo99 = 1
            End Function
            """);

    [Theory]
    [InlineData("Print #1, \"a\"; PrintsB(); \"c\"", "b\r\na 1 c\r\n")]
    [InlineData("Write #1, \"a\", PrintsB(), \"c\"", "b\r\n\"a\",1,\"c\"\r\n")]
    public Task A_call_in_the_list_writes_before_the_first_item(string statement, string expected) =>
        Check(statement, expected, 0, functions: """
            Function PrintsB() As Long
                Print #1, "b"
                PrintsB = 1
            End Function
            """);

    [Theory]
    [InlineData("Write #1, \"a\", m, 7", "\"a\",\"12.5\",7\r\n")]
    [InlineData("Write #1, \"a\", v, 7", "\"a\",\"12.5\",7\r\n")]
    [InlineData("Write #1, \"a\", Gives(m), 7", "\"a\",\"12.5\",7\r\n")]
    [InlineData("Write #1, m,", "\"12.5\",")]
    [InlineData("Write #1, m;", "\"12.5\",")]
    [InlineData("Write #1, m, Spc(3), m", "\"12.5\",   ,\"12.5\"\r\n")]
    [InlineData("Write #1, Err", "\"0\"\r\n")]
    [InlineData("Write #1, 5, (m), 6", "5,12.5,6\r\n")]
    [InlineData("Write #1, m.Value", "12.5\r\n")]
    public Task Write_distinguishes_an_object_from_its_value(string statement, string expected) =>
        Check(statement, expected, 0, functions: """
            Function Gives(ByVal item As Money) As Money
                Set Gives = item
            End Function
            """);

    [Theory]
    [InlineData("p", 438)]
    [InlineData("o", 91)]
    [InlineData("Nothing", 91)]
    [InlineData("c", 450)]
    public Task An_error_reading_an_object_leaves_the_comma(string item, long error) =>
        Check($"Write #1, \"a\", {item}, 7", "\"a\",", error);

    [Fact]
    public Task The_next_Write_continues_the_line_after_an_error() =>
        Check("Write #1, \"a\", p, 7\nWrite #1, \"z\"", "\"a\",\"z\"\r\n", 438);

    [Theory]
    [InlineData("CByte(5)", "\"5\"")]
    [InlineData("CInt(5)", "\"5\"")]
    [InlineData("CLng(5)", "\"5\"")]
    [InlineData("CSng(2.5)", "\"2.5\"")]
    [InlineData("CDbl(2.5)", "\"2.5\"")]
    [InlineData("0.5", "\".5\"")]
    [InlineData("-0.5", "\"-.5\"")]
    [InlineData("CCur(12.5)", "\"12.5\"")]
    [InlineData("CDec(5)", "\"5\"")]
    [InlineData("1E-20", "\"1E-20\"")]
    [InlineData("1E+20", "\"1E+20\"")]
    [InlineData("\"q\"\"r\"", "\"q\"\"r\"")]
    [InlineData("\"\"", "\"\"")]
    [InlineData("True", "#TRUE#")]
    [InlineData("False", "#FALSE#")]
    [InlineData("Null", "#NULL#")]
    [InlineData("CVErr(5)", "#ERROR 5#")]
    [InlineData("#1/2/2000 3:04:05 AM#", "#2000-01-02 03:04:05#")]
    [InlineData("#1/2/2000#", "#2000-01-02#")]
    [InlineData("Empty", "")]
    public Task Write_formats_each_default_by_its_type(string value, string expected) =>
        CheckDefault("Write #1, \"a\", x, 7", "Value = " + value, $"\"a\",{expected},7\r\n", 0);

    [Theory]
    [InlineData("Err.Raise 1234", 1234)]
    [InlineData("Set Value = Me", 13)]
    [InlineData("Set Value = New Plain", 13)]
    [InlineData("Set Value = Err", 13)]
    [InlineData("Value = Array(1)", 13)]
    [InlineData("Dim b() As Byte: b = \"xy\": Value = b", 13)]
    public Task Write_stops_at_a_default_that_fails_or_gives_an_object_or_array(string body, long error) =>
        CheckDefault("Write #1, \"a\", x, 7", body, "\"a\",", error);

    [Theory]
    [InlineData("Set Value = Me")]
    [InlineData("Set Value = New Plain")]
    [InlineData("Set Value = Err")]
    [InlineData("Value = Array(1)")]
    [InlineData("Dim b() As Byte: b = \"xy\": Value = b")]
    public Task Print_stops_at_a_default_that_gives_an_object_or_array(string body) =>
        CheckDefault("Print #1, \"a\"; x; 7", body, "a", 13);

    private Task CheckDefault(string statement, string body, string expected, long error) =>
        Check(statement, expected, error, $$"""
            Public Property Get Value() As Variant
            Attribute Value.VB_UserMemId = 0
                {{body}}
            End Property
            """, setup: "Dim x As New Money");

    [Theory]
    [InlineData("Print #2, 1 / z", 52)]
    [InlineData("Write #2, 1 / z", 52)]
    [InlineData("Print #1, 1 / z", 54)]
    [InlineData("Write #1, 1 / z", 54)]
    public async Task The_file_is_checked_before_the_list(string statement, long error)
    {
        await Run($$"""
            Dim z As Long
            Open "{{path}}" For Input As #1
            On Error Resume Next
            {{statement}}
            Debug.Print Err.Number
            Close #1
            """);
        AssertDebugLog([new Vb6Value(error)]);
        File.ReadAllBytes(path).Should().BeEmpty();
    }
}
