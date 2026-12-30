using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBDTPicker
{
    internal enum FieldKind { Literal, Day, Weekday, Month, Year, Hour12, Hour24, Minute, Second, AmPm }
    internal readonly record struct TextField(FieldKind Kind, string Text, double Left, double Width);

    private const int Edge = 2, ButtonWidth = 17, TextTop = 4, BoxInset = 4, BoxSize = 15;
    private const string Digits = "0123456789";

    static VBDTPicker() => AffectsRender<VBDTPicker>(AttachedProperties.FontProperty, IsEnabledProperty);

    internal IReadOnlyList<TextField> TextFields(CultureInfo culture, Func<string, double> measure)
    {
        var names = culture.DateTimeFormat;
        var custom = format == 3 && customFormat.Length != 0;
        var pattern = format switch
        {
            0 => names.LongDatePattern,
            2 => names.LongTimePattern,
            _ => custom ? customFormat : names.ShortDatePattern,
        };
        var left = checkBox ? 23d : 5d;
        var fields = new List<TextField>();
        var literal = new StringBuilder();
        for (var i = 0; i < pattern.Length;)
        {
            var code = pattern[i++];
            if (code == '\'' || !custom && code == '"')
            {
                // DTPicker's single quotes enclose literals. Two quotes inside a literal stand for one.
                while (i < pattern.Length)
                {
                    var next = pattern[i++];
                    if (next == code && (i == pattern.Length || pattern[i] != code))
                        break;
                    if (next == code)
                        i++;
                    literal.Append(next);
                }
                continue;
            }
            if (!custom && code == '\\' && i < pattern.Length)
            {
                literal.Append(pattern[i++]);
                continue;
            }
            if (!custom && code == '%' && i < pattern.Length)
                code = pattern[i++];
            var count = 1;
            while (i < pattern.Length && pattern[i] == code)
            {
                i++;
                count++;
            }
            var kind = code switch
            {
                'd' when count <= 5 => count < 3 ? FieldKind.Day : FieldKind.Weekday,
                'M' when count <= 4 => FieldKind.Month,
                'y' when count <= 4 => FieldKind.Year,
                'h' when count <= 2 => FieldKind.Hour12,
                'H' when count <= 2 => FieldKind.Hour24,
                'm' when count <= 2 => FieldKind.Minute,
                's' when count <= 2 => FieldKind.Second,
                't' when count <= 2 => FieldKind.AmPm,
                _ => FieldKind.Literal,
            };
            if (kind == FieldKind.Literal)
            {
                if (code == 'g' && count == 2)
                    literal.Append("A.D.");
                else if (!custom && code is '/' or ':')
                    for (var separator = 0; separator < count; separator++)
                        literal.Append(code == '/' ? names.DateSeparator : names.TimeSeparator);
                else
                    literal.Append(code, count);
                continue;
            }
            AddLiteral();
            var (text, width) = MeasureField(kind, count, names, custom, measure);
            fields.Add(new(kind, text, left, width));
            left += width;
        }
        AddLiteral();
        return fields;

        void AddLiteral()
        {
            if (literal.Length == 0)
                return;
            var text = literal.ToString();
            var width = measure(text);
            fields.Add(new(FieldKind.Literal, text, left, width));
            left += width;
            literal.Clear();
        }
    }

    private (string Text, double Width) MeasureField(FieldKind kind, int count, DateTimeFormatInfo names, bool custom, Func<string, double> measure)
    {
        if (kind == FieldKind.Weekday)
        {
            var days = count == 3 ? names.AbbreviatedDayNames : names.DayNames;
            return (days[(int)current.DayOfWeek], days.Max(measure));
        }
        if (kind == FieldKind.Month && count >= 3)
        {
            var months = count == 3 ? names.AbbreviatedMonthNames : names.MonthNames;
            return (months[current.Month - 1], months.Take(12).Max(measure));
        }
        if (kind == FieldKind.AmPm)
        {
            string Designator(string text) => count == 1 && text.Length > 0 ? text[..1] : text;
            var am = Designator(custom ? "AM" : names.AMDesignator);
            var pm = Designator(custom ? "PM" : names.PMDesignator);
            return (current.Hour < 12 ? am : pm, Math.Max(measure(am), measure(pm)));
        }

        // The custom codes and field widths are measured in #1094 (30 December).
        var value = kind switch
        {
            FieldKind.Day => current.Day,
            FieldKind.Month => current.Month,
            FieldKind.Year => count < 3 ? current.Year % 100 : current.Year,
            FieldKind.Hour12 => (current.Hour + 11) % 12 + 1,
            FieldKind.Hour24 => current.Hour,
            FieldKind.Minute => current.Minute,
            FieldKind.Second => current.Second,
            _ => 0,
        };
        var places = kind == FieldKind.Year && count >= 3 ? 4 : 2;
        var text = value.ToString(count == 1 ? "D" : places == 4 ? "D4" : "D2", CultureInfo.InvariantCulture);
        return (text, Math.Max(measure(text), Digits.Max(digit => measure(new string(digit, places)))));
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width <= 0 || Bounds.Height <= 0)
            return;

        // Like the other windowed controls, a disabled container affects Enabled reads but leaves this drawing alone
        // (a-controls-enabled-inside-a-disabled-container.md, DTPicker row).
        var foreground = Brush(IsEnabled && !isNull ? VbSystemColor.Windowtext : VbSystemColor.Graytext);
        var area = new Rect(Bounds.Size);
        using var clip = context.PushClip(area);
        context.FillRectangle(Brush(IsEnabled ? VbSystemColor.Window : VbSystemColor.Btnface), area);
        VBClientEdge.Draw(context, area.Size, sunken: true, singleBorder: false);
        var inside = area.Deflate(Edge);
        if (inside.Width <= 0 || inside.Height <= 0)
            return;
        var buttonWidth = Math.Min(ButtonWidth, inside.Width);
        var button = new Rect(inside.Right - buttonWidth, inside.Y, buttonWidth, inside.Height);
        var arrow = Brush(IsEnabled ? VbSystemColor.Windowtext : VbSystemColor.Graytext);
        if (upDown || format == 2)
        {
            var topHeight = Math.Ceiling(button.Height / 2);
            // Their arrows are three pixels wide and two high (measured by pictures, #1094).
            DrawButton(context, button.WithHeight(topHeight), arrow, up: true, small: true);
            DrawButton(context, new Rect(button.X, button.Y + topHeight, button.Width, button.Height - topHeight), arrow, up: false, small: true);
        }
        else
            DrawButton(context, button, arrow, up: false);

        if (button.X <= inside.X)
            return;
        using var fieldClip = context.PushClip(new Rect(inside.X, inside.Y, button.X - inside.X, inside.Height));
        if (checkBox)
            DrawCheckBox(context, foreground);
        var font = AttachedProperties.GetFont(this) ?? VBFont.Default;
        var typeface = new Typeface(font.ToFontFamily(), font.ToFontStyle(), font.ToFontWeight());
        TextLayout Layout(string text, double spacing) => new(text, typeface, font.ToFontSize(), foreground,
            letterSpacing: spacing, textDecorations: FontDecorationDrawing.For(font));
        // The fields stand where VB6's letters put them. Where the drawn font has them wider, they stand closer (LetterFit).
        double Width(string text) => text.Length == 0 ? 0 : Math.Ceiling(CaptionWidths.Of(font, text));
        // What VB6's font has above its letters' feet. The drawn one can have a pixel less.
        double? ascent = FontLines.Of(font) is { } line ? line.Height - line.Descent : null;
        foreach (var field in TextFields(VbLocale.Current, Width))
        {
            if (field.Left >= button.X)
                break;
            if (field.Text.Length == 0)
                continue;
            var wide = Width(field.Text);
            double drawn;
            using (var usual = Layout(field.Text, 0))
                drawn = usual.WidthIncludingTrailingWhitespace;
            using var layout = Layout(field.Text, LetterFit.Between(field.Text, drawn, wide));
            var left = field.Left + Math.Floor((field.Width - Math.Min(drawn, wide)) / 2);
            layout.Draw(context, new Point(left, TextTop + (ascent is { } above ? Math.Round(above - layout.Baseline) : 0)));
        }
    }

    private static IBrush Brush(VbSystemColor colour) => VBColor.FromSystemColor(colour).ToBrush();

    private static void DrawButton(DrawingContext context, Rect button, IBrush arrow, bool up, bool small = false)
    {
        if (button.Height <= 0)
            return;
        context.FillRectangle(Brush(VbSystemColor.Btnface), button);
        if (button.Width < 2 || button.Height < 2)
            return;
        var border = button.Deflate(0.5);
        var light = new Pen(Brush(VbSystemColor.Btnhighlight));
        var dark = new Pen(Brush(VbSystemColor._3DDKSHADOW));
        context.DrawLine(light, border.BottomLeft, border.TopLeft);
        context.DrawLine(light, border.TopLeft, border.TopRight);
        context.DrawLine(dark, border.TopRight, border.BottomRight);
        context.DrawLine(dark, border.BottomRight, border.BottomLeft);
        var half = Math.Min(3.5, (Math.Min(button.Width, button.Height) - 3) / 2);
        if (half <= 0)
            return;
        var center = button.Center;
        var direction = up ? -1 : 1;
        if (small)
        {
            var (x, y) = (Math.Floor(center.X), Math.Floor(center.Y));
            context.FillRectangle(arrow, new Rect(x - 1, up ? y : y - 1, 3, 1));
            context.FillRectangle(arrow, new Rect(x, up ? y - 1 : y, 1, 1));
            return;
        }
        var triangle = new StreamGeometry();
        using (var path = triangle.Open())
        {
            path.BeginFigure(center + new Vector(-half, -direction * half / 2), true);
            path.LineTo(center + new Vector(half, -direction * half / 2));
            path.LineTo(center + new Vector(0, direction * half / 2 + direction));
            path.EndFigure(true);
        }
        context.DrawGeometry(arrow, null, triangle);
    }

    private void DrawCheckBox(DrawingContext context, IBrush foreground)
    {
        var box = new Rect(BoxInset, BoxInset, BoxSize, BoxSize);
        context.FillRectangle(Brush(IsEnabled ? VbSystemColor.Window : VbSystemColor.Btnface), box);
        using (context.PushTransform(Matrix.CreateTranslation(box.X, box.Y)))
            VBClientEdge.Draw(context, box.Size, sunken: true, singleBorder: false);
        if (isNull)
            return;
        var tick = new Pen(foreground, 1.5);
        context.DrawLine(tick, new Point(8, 11), new Point(10, 13));
        context.DrawLine(tick, new Point(10, 13), new Point(14.5, 8.5));
    }
}
