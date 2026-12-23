using System.Globalization;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.Tests;

// SP6 native and p-code measurements in the final comment on hexide-io/HexIDE#7986.
public class DateLiteralTests : BaseVBTestFixture
{
    [Theory]
    [InlineData("#10.30#", 10, 30, 0)]
    [InlineData("#10.30.15#", 10, 30, 15)]
    [InlineData("#10:30 A#", 10, 30, 0)]
    [InlineData("#10:30 P#", 22, 30, 0)]
    [InlineData("#10 PM#", 22, 0, 0)]
    [InlineData("#10.30 PM#", 22, 30, 0)]
    public async Task TimeLiteralUsesTheZeroDate(string literal, int hour, int minute, int second)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        await RunAssignment(literal);

        AssertDebugLog([new Vb6Value(VbDate.FromDateTime(new DateTime(1899, 12, 30, hour, minute, second)))]);
    }

    [Theory]
    [InlineData("#2 Sept 2003#", 2003, 9, 2)]
    [InlineData("#Sept 2, 2003#", 2003, 9, 2)]
    [InlineData("#2 Jan. 2003#", 2003, 1, 2)]
    [InlineData("#1-2-2003#", 2003, 1, 2)]
    [InlineData("#2/29/2004#", 2004, 2, 29)]
    [InlineData("#1/2/29#", 2029, 1, 2)]
    [InlineData("#1/2/30#", 2030, 1, 2)]
    [InlineData("#1/1/0099#", 1999, 1, 1)]
    public async Task DateLiteralUsesInvariantDateOrder(string literal, int year, int month, int day)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        await RunAssignment(literal);

        AssertDebugLog([new Vb6Value(VbDate.FromDateTime(new DateTime(year, month, day)))]);
    }

    public static TheoryData<string, int> MonthNames => new()
    {
        { "Jan", 1 }, { "Janu", 1 }, { "Janua", 1 }, { "Januar", 1 }, { "January", 1 },
        { "Feb", 2 }, { "Febr", 2 }, { "Febru", 2 }, { "Februa", 2 }, { "Februar", 2 }, { "February", 2 },
        { "Mar", 3 }, { "Marc", 3 }, { "March", 3 },
        { "Apr", 4 }, { "Apri", 4 }, { "April", 4 },
        { "May", 5 },
        { "Jun", 6 }, { "June", 6 },
        { "Jul", 7 }, { "July", 7 },
        { "Aug", 8 }, { "Augu", 8 }, { "Augus", 8 }, { "August", 8 },
        { "Sep", 9 }, { "Septe", 9 }, { "Septem", 9 }, { "Septemb", 9 }, { "Septembe", 9 }, { "September", 9 },
        { "Oct", 10 }, { "Octo", 10 }, { "Octob", 10 }, { "Octobe", 10 }, { "October", 10 },
        { "Nov", 11 }, { "Nove", 11 }, { "Novem", 11 }, { "Novemb", 11 }, { "Novembe", 11 }, { "November", 11 },
        { "Dec", 12 }, { "Dece", 12 }, { "Decem", 12 }, { "Decemb", 12 }, { "Decembe", 12 }, { "December", 12 }
    };

    [Theory]
    [MemberData(nameof(MonthNames))]
    public async Task NamedMonthLiteralReadsTheSecondOfThatMonth(string name, int month)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        await RunAssignment($"#2 {name} 2003#");

        AssertDebugLog([new Vb6Value(VbDate.FromDateTime(new DateTime(2003, month, 2)))]);
    }

    [Fact]
    public async Task ShortenedMonthLiteralCanIncludeATime()
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        await RunAssignment("#2 Janu 2003 10:30#");

        AssertDebugLog([new Vb6Value(VbDate.FromDateTime(new DateTime(2003, 1, 2, 10, 30, 0)))]);
    }

    [Theory]
    [InlineData("2 Jan.", 2026, 1, 2)]
    [InlineData("2 Octob", 2026, 10, 2)]
    [InlineData("1, 2", 2026, 1, 2)]
    [InlineData("1/2", 2026, 1, 2)]
    [InlineData("2/28", 2026, 2, 28)]
    [InlineData("13/1", 2026, 1, 13)]
    [InlineData("2/29", 2029, 2, 1)]
    [InlineData("29/2", 2029, 2, 1)]
    [InlineData("2/30", 2030, 2, 1)]
    [InlineData("2/32", 2032, 2, 1)]
    public void YearlessLiteralUsesTheSuppliedDate(string inner, int year, int month, int day)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        ExpressionExecutor.ReadDateLiteral(inner, new DateTime(2026, 12, 23)).Should().Be(new DateTime(year, month, day));
    }

    [Theory]
    [InlineData("#Tue, Jan 2, 2001#")]
    [InlineData("#Tuesday, Jan 2, 2001#")]
    [InlineData("#Tuesday, January 2, 2001#")]
    [InlineData("#Tue Jan 2 2001#")]
    [InlineData("#Jan 2, 2001 Tue#")]
    [InlineData("#Mon, Jan 1, 2001#")]
    [InlineData("#2/29/2003#")]
    [InlineData("#13/29#")]
    [InlineData("#Tues, Jan 2, 2001#")]
    [InlineData("#Thurs, Jan 4, 2001#")]
    [InlineData("#Weds, Jan 3, 2001#")]
    [InlineData("#Mon, Jan 2, 2001#")]
    public async Task InvalidDateLiteralIsASyntaxError(string literal)
    {
        using var locale = VbLocale.Use(CultureInfo.GetCultureInfo("en-GB"));
        var run = () => RunAssignment(literal);

        (await run.Should().ThrowAsync<VBCompileErrorException>()).Which.Message.Should().Contain("Syntax error");
    }

    private Task RunAssignment(string literal) => Run($"""
        Dim d As Date
        d = {literal}
        Debug.Print d
        """);
}
