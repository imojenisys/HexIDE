using System.Globalization;
using Antlr4.Runtime;
using VT = HexIDE.Runtime.Interpreter.Vb6Value.ValueType;

namespace HexIDE.Runtime.Interpreter;

/// <summary>
/// What a field <c>Input #</c> read becomes in the variable it reads into (#1521). Measured on vb6.exe, native and p-code
/// agreeing, and the same under de-DE as under en-GB: a number's point is a point whatever the locale (the oracle's
/// "Write # and Input #").
/// </summary>
internal static class VbInput
{
    /// <summary>How a variable of type <paramref name="target"/>, or a Variant when null, has its field read.</summary>
    public static InputReading ReadingFor(VT? target) =>
        target == VT.String ? InputReading.Text : IsNumeric(target) ? InputReading.Number : InputReading.ByFirstCharacter;

    /// <summary>The types <c>Input #</c> reads into, a Variant being null.</summary>
    public static bool Reads(VT? target) => target is null || target == VT.String || target == VT.Boolean || target == VT.Date
                                            || IsNumeric(target);

    private static bool IsNumeric(VT? t) => IsOneOf(t, VT.Byte, VT.Integer, VT.Long, VT.Single, VT.Double, VT.Currency, VT.Decimal);

    internal static bool IsOneOf(VT? t, params VT[] types) => t is not null && Array.IndexOf(types, t) >= 0;

    /// <summary>
    /// A Variant's value:
    /// <list type="bullet">
    /// <item>A quoted field or text is a String, and nothing is Empty.</item>
    /// <item><c>#TRUE#</c>, <c>#FALSE#</c> and <c>#NULL#</c> are themselves, and a date between <c>#</c>s is a Date, read
    /// month first as a date literal is (<c>#1/2/2003#</c> is 2 January). <c>#ERROR 5#</c> is Error 5 (#9140).
    /// Any other <c>#</c> form is the String as written.</item>
    /// <item>A number is typed by what it needs, as <see cref="ParseNumber"/> says. One with no digits, or too large for
    /// a Double, is the String as written: <c>-abc</c>, <c>.</c>, <c>1E+400</c>.</item>
    /// </list>
    /// </summary>
    public static Vb6Value ToVariant(InputField field) => field.Kind switch
    {
        InputFieldKind.Empty => Vb6Value.Variant,
        InputFieldKind.Hash => HashForm(field.Text, variant: true),
        InputFieldKind.Number => ParseNumber(field.Text, null, out _, out _) ?? new Vb6Value(field.Text),
        _ => new Vb6Value(field.Text),
    };

    /// <summary>
    /// A typed variable's value. 6 and 13 leave the variable as it was, as vb6.exe does.
    /// <list type="bullet">
    /// <item>A String takes the field as written, a quoted one without its quotes.</item>
    /// <item>A number takes the number at the start of the field, rounded and range-checked as a Let would, so 2.5 is an
    /// Integer 2 and 70000 is 6. A field with no number at its start is 0, without an error: <c>abc</c>, <c>"5"</c>,
    /// <c>#TRUE#</c>, an empty field.</item>
    /// <item>A Boolean and a Date take a number with a type character or a radix prefix, and a plain number is 6.
    /// <c>#TRUE#</c> and <c>#FALSE#</c> are a Boolean's, a date a Date's, and any other field starting with a
    /// <c>#</c> is 13 (#9140). Other text or Empty is False or the zero date.</item>
    /// </list>
    /// </summary>
    public static Vb6Value ToTyped(InputField field, VT target, ParserRuleContext context)
    {
        if (target == VT.String)
            return new Vb6Value(field.Text);
        var booleanOrDate = target == VT.Boolean || target == VT.Date;
        if (IsNumeric(target) || (booleanOrDate && field.Kind == InputFieldKind.Number))
        {
            var n = ParseNumber(field.Text, target, out var plain, out var error);
            if (plain && booleanOrDate)
            {
                if (error is not null)
                    throw new NotImplementedException($"Input # of {field.Text}, too large for a Double, into a {target} is not implemented (#1521)");
                if (n is not null)
                    throw new VBRunTimeException(context, VBStandardError.Overflow);
            }
            if (error is { } failure)
                throw new VBRunTimeException(context, failure);
            // Keep the Single's actual value for Currency: 16777217! reads as 16777216, not its seven display digits (#9140).
            if (target == VT.Currency && n is { } number && number.Type == VT.Single)
                n = VbNumeric.Narrow(number, VT.Double, context);
            return VbNumeric.CoerceOnStore(n ?? new Vb6Value(0), target, context);
        }
        if (booleanOrDate)
        {
            if (field.Kind != InputFieldKind.Hash)
                return target == VT.Boolean ? new Vb6Value(false) : new Vb6Value(new VbDate(0));
            var value = HashForm(field.Text, variant: false);
            return value.Type == target ? value : throw new VBRunTimeException(context, VBStandardError.TypeMismatch);
        }
        throw new NotImplementedException($"Input # into a {target} is not implemented (#1521)");
    }

    private static Vb6Value HashForm(string text, bool variant)
    {
        if (text.Length < 2 || !text.EndsWith('#'))
            return new Vb6Value(text);
        var inner = text[1..^1];
        switch (inner)
        {
            case "TRUE":
                return new Vb6Value(true);
            case "FALSE":
                return new Vb6Value(false);
            case "NULL":
                return Vb6Value.Null;
        }
        if (variant && inner.StartsWith("ERROR ", StringComparison.Ordinal)
            && int.TryParse(inner.AsSpan(6), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
        {
            if (number is < 0 or > ushort.MaxValue)
                throw new NotImplementedException($"Input # of {text} into a Variant is not implemented (#1521)");
            return Vb6Value.NewError((ushort)number);
        }
        try
        {
            return new Vb6Value(VbDate.FromDateTime(DateLiteralReader.Read(inner, DateTime.Today)));
        }
        catch (VBInvalidDateLiteralException)
        {
            return new Vb6Value(text);
        }
    }

    /// <summary>
    /// The number at the start of <paramref name="text"/>, typed as <c>Input #</c> types it for a Variant, or null when it
    /// starts with none. A type character immediately after the number sets its type (#9140). A Variant keeps the text
    /// on error, where a typed variable raises 6 or 13. What follows is ignored: <c>12abc</c> is 12, and <c>5%</c> is 5.
    /// <list type="bullet">
    /// <item>A whole number is an Integer, a Long, a Double up to 15 digits, a Decimal up to its 29, and a Double
    /// beyond.</item>
    /// <item>A fraction with at most 4 places, its trailing zeros dropped, is a Currency where it fits one, so 1.50 is
    /// Currency and 1.00000 an Integer. With more places it is a Decimal, rounded to 29 digits, and a Double where that
    /// would still need more than 28 places.</item>
    /// <item>Zero written with places is a Currency up to 4 of them and a Decimal beyond: <c>0.0000</c>, then
    /// <c>-0.00000</c>.</item>
    /// <item>An exponent, written with E or D, makes a Double unless a type character follows.</item>
    /// <item><c>&amp;H</c> and <c>&amp;O</c> read as 32 bits, higher ones dropped, and as 16 bits where the value fits in
    /// them: <c>&amp;HFFFF</c> is an Integer -1, <c>&amp;H10000</c> a Long, and <c>&amp;HFFFFFFFF</c> an Integer -1
    /// again. A sign before the <c>&amp;</c> makes no number.</item>
    /// </list>
    /// </summary>
    private static Vb6Value? ParseNumber(string text, VT? target, out bool plain, out VBStandardError? error)
    {
        plain = false;
        error = null;
        if (text.Length > 1 && text[0] == '&')
            return Radix(text, target, out error);
        var i = 0;
        var negative = false;
        if (i < text.Length && text[i] is '+' or '-')
        {
            negative = text[i] == '-';
            i++;
        }
        var wholeStart = i;
        while (i < text.Length && char.IsAsciiDigit(text[i]))
            i++;
        var whole = text[wholeStart..i];
        var fraction = "";
        if (i < text.Length && text[i] == '.')
        {
            var fractionStart = ++i;
            while (i < text.Length && char.IsAsciiDigit(text[i]))
                i++;
            fraction = text[fractionStart..i];
        }
        if (whole.Length == 0 && fraction.Length == 0)
            return null;
        string? exponent = null;
        if (i < text.Length && text[i] is 'E' or 'e' or 'D' or 'd')
        {
            var j = i + 1;
            if (j < text.Length && text[j] is '+' or '-')
                j++;
            var exponentStart = j;
            while (j < text.Length && char.IsAsciiDigit(text[j]))
                j++;
            if (j > exponentStart)
            {
                exponent = text[(i + 1)..j];
                i = j;
            }
        }
        var suffix = TypeCharacter(text, i, target);
        plain = suffix == '\0';
        if (!plain || exponent is not null)
        {
            // Check the places before rounding or testing the range. 922337203685477.58071@ is 13, not 6 (#9140).
            if (suffix is '%' or '&' or '@' && DecimalPlaces(whole, fraction, exponent) > (suffix == '@' ? 4 : 0))
            {
                error = VBStandardError.TypeMismatch;
                return null;
            }
            var digits = text[..i].Replace('D', 'E').Replace('d', 'E');
            return NumberOfType(digits, plain ? '#' : suffix, out error);
        }
        var places = fraction.TrimEnd('0');
        whole = whole.TrimStart('0');
        if (whole.Length == 0 && places.Length == 0)
        {
            // Zero, which keeps the places it was written with.
            return fraction.Length == 0 ? new Vb6Value(0)
                : fraction.Length <= 4 ? Vb6Value.NewCurrency(0m) : Vb6Value.NewDecimal(0m);
        }
        var sign = negative ? "-" : "";
        if (places.Length == 0)
        {
            if (whole.Length <= 9 || (whole.Length == 10 && long.Parse(whole, CultureInfo.InvariantCulture) <= int.MaxValue + (negative ? 1L : 0L)))
            {
                var n = long.Parse(sign + whole, CultureInfo.InvariantCulture);
                return n is >= short.MinValue and <= short.MaxValue ? new Vb6Value((int)n) : new Vb6Value(n);
            }
            if (whole.Length <= 15)
                return new Vb6Value(double.Parse(sign + whole, CultureInfo.InvariantCulture));
            if (whole.Length <= 29 && decimal.TryParse(sign + whole, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var big))
                return Vb6Value.NewDecimal(big);
            return new Vb6Value(double.Parse(sign + whole, CultureInfo.InvariantCulture));
        }
        var written = sign + (whole.Length == 0 ? "0" : whole) + "." + places;
        var value = decimal.TryParse(written, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var m)
            ? m : (decimal?)null;
        if (places.Length <= 4 && value is { } c && Math.Abs(c) <= 922337203685477.5807m)
            return Vb6Value.NewCurrency(c);
        var significant = (whole + places).TrimStart('0').Length;
        var scale = places.Length - Math.Max(0, significant - 29);
        if (whole.Length <= 29 && scale <= 28 && value is { } dec)
            return Vb6Value.NewDecimal(dec);
        if (whole.Length > 29 || scale > 28)
            return new Vb6Value(double.Parse(written, CultureInfo.InvariantCulture));
        throw new NotImplementedException($"Input # of {text} is not implemented: a Decimal cannot hold it (#1521)");
    }

    // Only a Double reads past the !, even where the Single would overflow or underflow (#9140).
    private static char TypeCharacter(string text, int i, VT? target) => i == text.Length ? '\0' : text[i] switch
    {
        '!' when target == VT.Double => '#',
        '%' or '&' or '!' or '#' or '@' => text[i],
        _ => '\0'
    };

    private static long DecimalPlaces(string whole, string fraction, string? exponent)
    {
        // Zero alone keeps its written places: 1.0% is 1 but 0.0% is 13 (#9140).
        var trimmed = (whole + fraction).AsSpan().TrimEnd('0');
        var places = trimmed.IsEmpty ? fraction.Length : trimmed.Length - whole.Length;
        if (exponent is null)
            return places;
        if (!int.TryParse(exponent, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var power))
            return exponent.StartsWith('-') ? long.MaxValue : long.MinValue;
        return (long)places - power;
    }

    private static Vb6Value? NumberOfType(string digits, char suffix, out VBStandardError? error)
    {
        error = null;
        if (suffix == '#')
        {
            var d = double.Parse(digits, CultureInfo.InvariantCulture);
            if (double.IsFinite(d))
                return new Vb6Value(d);
        }
        else if (suffix == '!')
        {
            var f = float.Parse(digits, CultureInfo.InvariantCulture);
            if (float.IsFinite(f))
                return new Vb6Value(f);
        }
        else if (decimal.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var m))
        {
            if (suffix == '%' && m is >= short.MinValue and <= short.MaxValue)
                return new Vb6Value((int)m);
            if (suffix == '&' && m is >= int.MinValue and <= int.MaxValue)
                return new Vb6Value((long)m);
            if (suffix == '@' && m is >= -922337203685477.5808m and <= 922337203685477.5807m)
                return Vb6Value.NewCurrency(m);
        }
        error = VBStandardError.Overflow;
        return null;
    }

    private static Vb6Value? Radix(string text, VT? target, out VBStandardError? error)
    {
        error = null;
        var radix = text[1] is 'H' or 'h' ? 16 : 8;
        var i = text[1] is 'H' or 'h' or 'O' or 'o' ? 2 : 1;
        ulong value = 0;
        var any = false;
        while (i < text.Length && Uri.IsHexDigit(text[i]) && Convert.ToInt32(text[i].ToString(), 16) < radix)
        {
            value = ((value * (ulong)radix) + (ulong)Convert.ToInt32(text[i].ToString(), 16)) & 0xFFFFFFFF;
            any = true;
            i++;
        }
        if (!any)
            return null;
        var suffix = TypeCharacter(text, i, target);
        if (suffix == '&')
            return new Vb6Value((long)(int)(uint)value);
        if (suffix == '%' && value > ushort.MaxValue)
        {
            error = VBStandardError.Overflow;
            return null;
        }
        var n = value <= ushort.MaxValue ? (short)(ushort)value : (int)(uint)value;
        return suffix switch
        {
            '!' => new Vb6Value((float)n),
            '#' => new Vb6Value((double)n),
            '@' => Vb6Value.NewCurrency(n),
            _ => new Vb6Value(n)
        };
    }
}
