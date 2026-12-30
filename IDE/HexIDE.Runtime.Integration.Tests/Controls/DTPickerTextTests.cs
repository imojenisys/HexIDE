using System.Globalization;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Interpreter;
using static HexIDE.Runtime.BuiltinControls.VBDTPicker.FieldKind;

namespace HexIDE.Runtime.Integration.Tests.Controls;

public class DTPickerTextTests
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-GB");
    private static readonly DateTime Morning = new(2001, 2, 3, 4, 5, 6);
    private static readonly DateTime Afternoon = new(2026, 12, 31, 15, 4, 5);

    // The format table in #1094's 30 December measurements, against both of its dates.
    [AvaloniaTheory]
    [InlineData("d|dd|ddd|dddd|ddddd", "3|03|Sat|Saturday|Saturday", "31|31|Thu|Thursday|Thursday")]
    [InlineData("M|MM|MMM|MMMM", "2|02|Feb|February", "12|12|Dec|December")]
    [InlineData("y|yy|yyy|yyyy", "1|01|2001|2001", "26|26|2026|2026")]
    [InlineData("h|hh|H|HH", "4|04|4|04", "3|03|15|15")]
    [InlineData("m|mm|s|ss", "5|05|6|06", "4|04|5|05")]
    [InlineData("t|tt", "A|AM", "P|PM")]
    [InlineData("gg", "A.D.", "A.D.")]
    [InlineData("'at ''home''' HH", "at 'home' 04", "at 'home' 15")]
    [InlineData("D|Y|S|n|q|c|/|-|[|\"|%|\\|f|X", "D|Y|S|n|q|c|/|-|[|\"|%|\\|f|X", "D|Y|S|n|q|c|/|-|[|\"|%|\\|f|X")]
    [InlineData("DD/MM/YYYY", "DD/02/YYYY", "DD/12/YYYY")]
    [InlineData("mm/dd/yyyy", "05/03/2001", "04/31/2026")]
    [InlineData("%d|\\d|\"d\"", "%3|\\3|\"3\"", "%31|\\31|\"31\"")]
    public void Custom_codes_and_literals(string format, string morning, string afternoon)
    {
        Text(Picker(Morning, 3, format)).Should().Be(morning);
        Text(Picker(Afternoon, 3, format)).Should().Be(afternoon);
    }

    [AvaloniaTheory]
    [InlineData(0, "Saturday, 3 February 2001")]
    [InlineData(1, "03/02/2001")]
    [InlineData(2, "04:05:06")]
    [InlineData(3, "03/02/2001")]
    public void Built_in_formats_and_empty_custom(int format, string text) =>
        Text(Picker(Morning, format, "")).Should().Be(text);

    [AvaloniaTheory]
    [InlineData(false, 5)]
    [InlineData(true, 23)]
    public void Places_and_widths_reserve_the_widest_value_in_each_field(bool checkBox, int left)
    {
        var picker = Picker(Morning, 3, "d MMMM yyyy dddd");
        picker.TrySetProperty("CheckBox", new Vb6Value(checkBox));
        picker.TextFields(Culture, text => text.Length).Should().Equal(
            new VBDTPicker.TextField(Day, "3", left, 2),
            new VBDTPicker.TextField(Literal, " ", left + 2, 1),
            new VBDTPicker.TextField(Month, "February", left + 3, 9),
            new VBDTPicker.TextField(Literal, " ", left + 12, 1),
            new VBDTPicker.TextField(Year, "2001", left + 13, 4),
            new VBDTPicker.TextField(Literal, " ", left + 17, 1),
            new VBDTPicker.TextField(Weekday, "Saturday", left + 18, 9));
    }

    // Clicks at every second pixel from 1 on, each selecting the field it's on, in MS Sans Serif 8.25 (#1094, 30 December). They count from 3 pixels in.
    [AvaloniaTheory]
    [InlineData("dd/MM/yyyy", 1, 19, 37)]
    [InlineData("dd MMMM yyyy", 1, 17, 71)]
    [InlineData("HH:mm:ss", 1, 17, 33)]
    public void Fields_begin_where_VB6s_clicks_find_them(string format, params int[] clicks)
    {
        var fields = Picker(Morning, 3, format).TextFields(Culture, text => CaptionWidths.Of(BuiltinTypes.VBFont.Default, text))
            .Where(field => field.Kind != Literal).ToArray();
        for (var i = 1; i < clicks.Length; i++)
            (fields[i].Left - 3).Should().BeInRange(clicks[i] - 1, clicks[i], $"field {i} of {format}");
    }

    private static VBDTPicker Picker(DateTime date, int format, string custom)
    {
        var picker = new VBDTPicker();
        picker.TrySetProperty("Value", new Vb6Value(VbDate.FromDateTime(date)));
        picker.TrySetProperty("Format", new Vb6Value(format));
        picker.TrySetProperty("CustomFormat", new Vb6Value(custom));
        return picker;
    }

    private static string Text(VBDTPicker picker) => string.Concat(picker.TextFields(Culture, text => text.Length).Select(field => field.Text));
}
