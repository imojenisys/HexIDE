using System.IO;
using System.Linq;
using System.Text;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/2554.
public class WidthTests : BaseVBTestFixture, IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("hexide-width-").FullName;
    public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
    private string PathOf(string name) => Path.Combine(dir, name);

    [Theory]
    [InlineData("5", 0)]
    [InlineData("0", 0)]
    [InlineData("255", 0)]
    [InlineData("256", 5)]
    [InlineData("-1", 5)]
    [InlineData("3.6", 0)]
    [InlineData("\"4\"", 0)]
    public async Task Width_validates_the_measured_values(string width, int error)
    {
        await Run($$"""
            Open "{{PathOf("out")}}" For Output As #1
            On Error Resume Next
            Width #1, {{width}}
            Debug.Print Err.Number
            Close #1
            """);
        AssertDebugLog([new Vb6Value((long)error)]);
    }

    [Fact]
    public async Task An_unopened_number_is_52()
    {
        await Run("On Error Resume Next: Width #9, 5: Debug.Print Err.Number");
        AssertDebugLog([new Vb6Value(52L)]);
    }

    [Theory]
    [InlineData("Binary")]
    [InlineData("Input")]
    public async Task Width_is_accepted_on_the_measured_modes(string mode)
    {
        File.WriteAllText(PathOf("in"), "");
        await Run($$"""
            Open "{{PathOf("in")}}" For {{mode}} As #1
            On Error Resume Next
            Width #1, 5
            Debug.Print Err.Number
            Close #1
            """);
        AssertDebugLog([new Vb6Value(0L)]);
    }

    [Theory]
    [InlineData("5", "Print #1, \"ab\"; \"cd\"; \"ef\"", "abcd\r\nef\r\n")]
    [InlineData("5", "Print #1, \"abcdefghijkl\"", "abcdefghijkl\r\n")]
    [InlineData("5", "Print #1, \"abcdefg\"; \"h\"", "abcdefg\r\nh\r\n")]
    [InlineData("5", "Print #1, 1; 2; 3", " 1 \r\n 2 \r\n 3 \r\n")]
    [InlineData("5", "Print #1, \"abc\", \"de\"", "abc\r\nde\r\n")]
    [InlineData("5", "Print #1, \"a\"; Tab(4); \"b\"", "a  b\r\n")]
    [InlineData("5", "Print #1, \"abc\";: Print #1, \"de\"", "abcde\r\n")]
    [InlineData("5", "Print #1, \"abcde\"; \"f\"", "abcde\r\nf\r\n")]
    [InlineData("5", "Write #1, \"abcdefghij\", 123", "\"abcdefghij\",123\r\n")]
    [InlineData("0", "Print #1, \"abcdefghijkl\"", "abcdefghijkl\r\n")]
    [InlineData("3.6", "Print #1, \"ab\"; \"cd\"", "abcd\r\n")]
    [InlineData("3.4", "Print #1, \"ab\"; \"c\"", "abc\r\n")]
    [InlineData("4.5", "Print #1, \"ab\"; \"cde\"", "ab\r\ncde\r\n")]
    [InlineData("5.5", "Print #1, \"abc\"; \"def\"", "abcdef\r\n")]
    public async Task Print_wraps_as_measured_and_Write_does_not(string width, string statement, string expected)
    {
        (await PrintToFile(width, statement)).Should().Be(expected);
    }

    // vb6.exe SP6, native and p-code: https://github.com/hexide-io/HexIDE/issues/9314.
    [Theory]
    [InlineData("20", "\"e\"; Tab(110); \"f\"", "e........f/")]
    [InlineData("20", "\"abc\", \"x\"", "abc/x/")]
    [InlineData("5", "\"abcdef\", \"x\"", "abcdef/x/")]
    [InlineData("5", "\"abcdef\"; Tab; \"x\"", "abcdef/............../x/")]
    [InlineData("5", "Tab", "..............//")]
    public async Task Print_zones_and_oversized_lines_as_measured(string width, string list, string expected)
    {
        (await PrintToFile(width, $"Print #1, {list}")).Should().Be(ExpandOutput(expected));
    }

    [Theory]
    [InlineData("Tab(1)", "aaa/x/")]
    [InlineData("Tab(2)", "aaa/.x/")]
    [InlineData("Tab(4)", "aaax/")]
    [InlineData("Tab(5)", "aaa.x/")]
    [InlineData("Tab(6)", "aaa/x/")]
    [InlineData("Tab(13)", "aaa/..x/")]
    [InlineData("Tab(27)", "aaa/.x/")]
    [InlineData("Tab(124)", "aaax/")]
    [InlineData("Tab(300)", "aaa.x/")]
    [InlineData("Spc(0)", "aaax/")]
    [InlineData("Spc(1)", "aaa.x/")]
    [InlineData("Spc(2)", "aaa../x/")]
    [InlineData("Spc(4)", "aaa/..x/")]
    [InlineData("Spc(5)", "aaax/")]
    [InlineData("Spc(7)", "aaa../x/")]
    [InlineData("Spc(13)", "aaa/.x/")]
    [InlineData("Spc(124)", "aaa/..x/")]
    public async Task Print_numbered_positions_as_measured(string position, string expected)
    {
        (await PrintToFile("5", $"Print #1, String$(3, \"a\"); {position}; \"x\"")).Should().Be(ExpandOutput(expected));
    }

    public static TheoryData<int, string, string> PositionChains()
    {
        var rows = new TheoryData<int, string, string>();
        foreach (var width in new[] { 1, 5, 13, 14, 15, 20, 80, 255 })
        {
            var longText = $"\"{new string('a', width + 1)}\"";
            Add(["\"aa\"", ";", $"Tab({width + 2})", ";", "\"x\"", ",", $"Spc({width - 1})", ";", "\"end\""]);
            Add([$"Spc({width + 1})", ";", "\"abc\"", ";", $"Spc({width - 1})", ";", $"Tab({2 * width + 1})", ";", "\"end\""]);
            Add(["\"abcdef\"", ",", "\"x\"", ";", "Tab", ";", "\"y\"", ",", $"Tab({width})", ";", "\"z\""]);
            Add([longText, ";", "Tab", ";", $"Spc({width + 4})", ";", "\"x\"", ",", $"Spc({width - 1})"]);
            Add(["\"a\"", ";", $"Tab({width})", ";", "\"b\"", ",", "Tab", ";"], ["\"x\"", ";", "\"y\""]);
            Add(["Tab", ",", "\"x\"", ";", $"Spc({2 * width})", ";", "\"y\""]);
            Add([longText, ";"], [",", "\"x\""]);
            Add([longText, ";"], []);

            void Add(params string[][] statements)
            {
                var source = string.Join("\n", statements.Select(items => "Print #1, " + string.Join(' ', items)));
                rows.Add(width, source, OutputByWidthRule(width, statements));
            }
        }
        return rows;
    }

    [Theory]
    [MemberData(nameof(PositionChains))]
    public async Task Print_chains_follow_the_measured_width_rule(int width, string source, string expected)
    {
        (await PrintToFile(width.ToString(System.Globalization.CultureInfo.InvariantCulture), source)).Should().Be(expected);
    }

    // An output model for the four items and the overlong-line rule in #9314. Each buffer entry is one line.
    private static string OutputByWidthRule(int width, string[][] statements)
    {
        var lines = new List<StringBuilder> { new() };
        foreach (var items in statements)
        {
            var previous = "";
            foreach (var item in items)
            {
                var column = lines[^1].Length;
                switch (item)
                {
                    case ";":
                        break;
                    case "," or "Tab":
                        if (column > width && (item == "Tab" || !previous.StartsWith('"')))
                            lines.Add(new());
                        column = lines[^1].Length;
                        var spaces = 14 - column % 14;
                        if (column == 0 || column + spaces + 14 <= width)
                            lines[^1].Append(' ', spaces);
                        else
                            lines.Add(new());
                        break;
                    case var text when text.StartsWith('"'):
                        if (column != 0 && column + text.Length - 2 > width)
                            lines.Add(new());
                        lines[^1].Append(text.AsSpan(1, text.Length - 2));
                        break;
                    default:
                        var count = int.Parse(item.AsSpan(4, item.Length - 5), System.Globalization.CultureInfo.InvariantCulture);
                        if (item.StartsWith("Tab(", StringComparison.Ordinal))
                        {
                            var stop = (Math.Max(count, 1) - 1) % width;
                            if (column > stop)
                                lines.Add(new());
                            lines[^1].Append(' ', stop - lines[^1].Length);
                        }
                        else
                        {
                            var end = column + count % width;
                            if (end > width)
                                lines.Add(new());
                            lines[^1].Append(' ', end > width ? end - width : end - column);
                        }
                        break;
                }
                previous = item;
            }
            if (previous is not (";" or ","))
            {
                if (lines[^1].Length > width && !previous.StartsWith('"'))
                    lines.Add(new());
                lines.Add(new());
            }
        }
        return string.Join("\r\n", lines);
    }

    private static string ExpandOutput(string text) => text.Replace('.', ' ').Replace("/", "\r\n");

    private async Task<string> PrintToFile(string width, string statement)
    {
        await Run($$"""
            Open "{{PathOf("out")}}" For Output As #1
            Width #1, {{width}}
            {{statement}}
            Close #1
            """);
        return File.ReadAllText(PathOf("out"));
    }
}
