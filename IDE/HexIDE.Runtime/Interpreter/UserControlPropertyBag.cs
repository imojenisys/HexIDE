using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using HexIDE.IDE;
using HexIDE.Imaging;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.Serialization;
using VT = HexIDE.Runtime.Interpreter.Vb6Value.ValueType;

namespace HexIDE.Runtime.Interpreter;

// F5 reads the placed instance's saved text, not a standalone bag's binary stream (#4741, 2026-11-23).
internal sealed class UserControlPropertyBag(IReadOnlyList<ComponentInstance.UnknownRawProperty> properties,
    Vb6TextEncoding? encoding)
    : ICSharpAsyncProxy, ICSharpPropertyBag
{
    private readonly Dictionary<string, Vb6Value>? writtenProperties;
    private bool writing;

    internal UserControlPropertyBag() : this([], null)
    {
        writtenProperties = new(StringComparer.OrdinalIgnoreCase);
        writing = true;
    }

    internal void FinishWriting() => writing = false;

    private static readonly HashSet<string> ExtenderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Height", "Left", "Top", "Width", "TabIndex", "Index", "Tag", "Visible", "ToolTipText", "TabStop",
        "CausesValidation", "DragMode", "HelpContextID", "WhatsThisHelpID", "Name",
    };

    public void Call(string method, List<Vb6Value> args) => throw new InvalidOperationException("PropertyBag calls must be awaited");

    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args)
    {
        switch (method.ToLowerInvariant())
        {
            case "readproperty":
                Count(args, 1, 2);
                if (writing) throw new VBRunTimeException(VBStandardError.InvalidObjectUse);
                if (args[0].Type != VT.String) throw Unmeasured();
                var name = (string)args[0].Value!;
                if (writtenProperties is not null)
                {
                    CheckLoadName(name);
                    if (writtenProperties.TryGetValue(name, out var value)) return Task.FromResult<Vb6Value?>(value);
                }
                else if (!ExtenderNames.Contains(name))
                    foreach (var property in properties)
                        if (property.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                        {
                            if (Read(property) is { } value) return Task.FromResult<Vb6Value?>(value);
                            break;
                        }
                if (args.Count == 2) return Task.FromResult<Vb6Value?>(args[1]);
                throw new VBRunTimeException(new VBStandardError(327, $"Data value named '{name}' not found"));
            case "writeproperty":
                Count(args, 2, 3);
                var nameType = args[0].Type;
                if (nameType != VT.String && (!writing || !IsLoadScalar(nameType) || nameType == VT.Null))
                    throw Unmeasured();
                if (!writing || writtenProperties is null)
                    throw new VBRunTimeException(VBStandardError.InvalidObjectUse);
                var key = VbDisplay.ToText(args[0]);
                CheckLoadName(key);
                if (args[1].Type.IsArray) throw new VBRunTimeException(VBStandardError.IllegalParameterCantWriteArrays);
                // #6800 measured Value 0 and 5. #4741 measured the persisted Integer and Long types.
                var written = LoadValue(args[1]);
                var fallback = args.Count == 3 ? LoadValue(args[2]) : (Vb6Value?)null;
                if (written != Vb6Value.Nothing && (fallback is not { } other || !EqualsLoadDefault(written, other)))
                    writtenProperties[key] = written.Value switch
                    {
                        // #6857 measured snapshots at the WriteProperty call, including a control's own Font.
                        ControlFont font => new Vb6Value(font.CopyForUserControlLoad()),
                        PanelPicture picture => new Vb6Value(picture.Copy()),
                        _ => written,
                    };
                return Task.FromResult<Vb6Value?>(null);
            case "contents":
                Count(args, 0, 0);
                throw new VBRunTimeException(VBStandardError.PermissionDenied);
            default:
                throw new VBCompileErrorException("Method or data member not found");
        }
    }

    private static void Count(List<Vb6Value> args, int min, int max)
    {
        if (args.Count < min || args.Count > max) throw Unmeasured();
    }

    public bool TryGetProperty(string name, out Vb6Value value)
    {
        value = default;
        if (name.Equals("Contents", StringComparison.OrdinalIgnoreCase))
            throw new VBRunTimeException(VBStandardError.PermissionDenied);
        throw new VBCompileErrorException("Method or data member not found");
    }

    public bool TrySetProperty(string name, Vb6Value value)
    {
        if (name.Equals("Contents", StringComparison.OrdinalIgnoreCase))
            throw new VBRunTimeException(VBStandardError.PermissionDenied);
        throw new VBCompileErrorException("Method or data member not found");
    }

    private Vb6Value? Read(ComponentInstance.UnknownRawProperty property)
    {
        if (property.Lines.Count == 0) return null;
        if (property.Lines[0].TrimStart().StartsWith("BeginProperty", StringComparison.OrdinalIgnoreCase))
            return ReadFont(property);
        var line = property.Lines[0];
        var equals = line.IndexOf('=');
        if (equals < 0) return null;
        var text = property.EditedValue ?? line[(equals + 1)..];
        if (property.Records is null || FormDeserializer.WholeCompanionCitation(text.Trim()) is not { } citation)
            return Scalar(text);
        if (!property.Records.TryGetValue(citation.Offset, out var record)) throw Unmeasured();
        // #9147: the $ distinguishes a four-byte-length String from a persisted object, whatever the name.
        if (citation.Start == 1)
            return new Vb6Value(TextBoxTextPersistence.Decode(record, dollarPrefixed: true, encoding, out _,
                stopAtNull: true) ?? throw Unmeasured());
        return new Vb6Value(ReadPicture(record));
    }

    private static PanelPicture ReadPicture(byte[] record)
    {
        if (!PanelPicture.IsPictureRecord(record)) throw Unmeasured();
        var file = record.AsSpan(PanelPicture.PersistenceHeaderLength);
        if (file.IsEmpty) return PanelPicture.Empty();
        // Neither JPEG nor PNG was measured in a saved UserControl bag (#9147).
        if (file is [0xff, 0xd8, 0xff, ..] or [0x89, 0x50, 0x4e, 0x47, 13, 10, 26, 10, ..])
            throw Unmeasured();
        // Select before decoding: the decoder may otherwise take a larger image (#9147).
        if (file is [0, 0, 1, 0, ..])
        {
            var icon = PanelPicture.SelectedIcon(file.ToArray()) ?? throw Unmeasured();
            return PanelPicture.FromFile(icon, limit: PictureLimits.Run);
        }
        try
        {
            return PanelPicture.FromRecord(record, PictureLimits.Run);
        }
        catch (VBRunTimeException error) when (error.Error.ErrNo == VBStandardError.InvalidPicture.ErrNo)
        {
            throw new VBRunTimeException(VBStandardError.UnexpectedError);
        }
    }

    internal sealed class ZeroFontSize() : VBRunTimeException(new VBStandardError(-2147467259, ""));

    private static Vb6Value ReadFont(ComponentInstance.UnknownRawProperty property)
    {
        if (property.Lines[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) is not [_, _, var clsid]
            || !clsid.Equals("{0BE35203-8F91-11CE-9DE3-00AA004BB851}", StringComparison.OrdinalIgnoreCase)
            || !property.Lines[^1].Trim().Equals("EndProperty", StringComparison.OrdinalIgnoreCase))
            throw Unmeasured();
        var fields = new Dictionary<string, Vb6Value>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in property.Lines.Skip(1).SkipLast(1))
        {
            var equals = line.IndexOf('=');
            if (equals < 0) throw Unmeasured();
            var key = line[..equals].Trim();
            if (key.ToLowerInvariant() is not ("name" or "size" or "charset" or "weight"
                or "underline" or "italic" or "strikethrough"))
                continue;
            if (Scalar(line[(equals + 1)..]) is not { } value || !fields.TryAdd(key, value)) throw Unmeasured();
        }
        if (!fields.TryGetValue("Name", out var name) || name.Type != VT.String || name.Value is not string { Length: > 0 } face)
            throw Unmeasured();
        try
        {
            // #9147 measured Name alone, Name and Size, and the error number for Size = 0.
            var size = Number("Size", 8.25m);
            if (size == 0) throw new ZeroFontSize();
            var scaledSize = size * 10000;
            var weight = Number("Weight", VBFont.NormalWeight);
            var charset = Number("Charset");
            if (scaledSize is < int.MinValue or > int.MaxValue || decimal.Truncate(scaledSize) != scaledSize
                || decimal.Truncate(weight) != weight || decimal.Truncate(charset) != charset)
                throw Unmeasured();
            // The saved block gives the font's attributes directly, as for an intrinsic control's Font (#5533).
            var font = new VBFont(face, (double)size, italic: Number("Italic") != 0,
                charset: checked((ushort)charset), underline: Number("Underline") != 0,
                strikethrough: Number("Strikethrough") != 0, weight: checked((ushort)weight));
            return new Vb6Value(ControlFont.FromSavedBlock(font));
        }
        catch (Exception e) when (e is OverflowException or InvalidCastException) { throw Unmeasured(); }

        decimal Number(string key, decimal fallback = 0)
        {
            if (!fields.TryGetValue(key, out var value)) return fallback;
            if (value.Type != Vb6Value.ValueType.Integer && value.Type != Vb6Value.ValueType.Long
                && value.Type != Vb6Value.ValueType.Currency && value.Type != Vb6Value.ValueType.Decimal
                && value.Type != Vb6Value.ValueType.Double && value.Type != Vb6Value.ValueType.Single) throw Unmeasured();
            return Convert.ToDecimal(value.Value, CultureInfo.InvariantCulture);
        }
    }

    private static Vb6Value? Scalar(string text)
    {
        text = text.Trim();
        if (text.StartsWith('"'))
        {
            var result = new StringBuilder();
            for (var i = 1; i < text.Length; i++)
            {
                if (text[i] != '"') { result.Append(text[i]); continue; }
                if (i + 1 < text.Length && text[i + 1] == '"') { result.Append('"'); i++; continue; }
                if (text[(i + 1)..].TrimStart().StartsWith(':')) throw Unmeasured();
                return new Vb6Value(result.ToString());
            }
            return null;
        }
        text = text.Split('\'')[0].TrimEnd();
        if (Regex.IsMatch(text, @"^&[Hh][0-9A-Fa-f]+&?$|^&[Oo][0-7]+&?$"))
        {
            var digits = text[2..].TrimEnd('&');
            BigInteger number = 0;
            foreach (var digit in digits)
                number = number * (char.ToUpperInvariant(text[1]) == 'H' ? 16 : 8)
                    + (digit <= '9' ? digit - '0' : char.ToUpperInvariant(digit) - 'A' + 10);
            if (number > uint.MaxValue) return null;
            var signed = unchecked((int)(uint)number);
            return signed is >= short.MinValue and <= short.MaxValue ? new Vb6Value(signed) : new Vb6Value((long)signed);
        }
        if (!Regex.IsMatch(text, @"^-?[0-9]+(?:\.[0-9]*)?(?:[EeDd][+-]?[0-9]+)?$")) return null;
        var normalized = text.Replace('D', 'E').Replace('d', 'E');
        var real = text.IndexOfAny(['.', 'E', 'e', 'D', 'd']) >= 0;
        if (!real && int.TryParse(text, CultureInfo.InvariantCulture, out var integer))
            return integer is >= short.MinValue and <= short.MaxValue ? new Vb6Value(integer) : new Vb6Value((long)integer);
        var parts = normalized.Split(['E', 'e']);
        var point = parts[0].IndexOf('.');
        var coefficient = BigInteger.Parse(parts[0].Replace(".", ""), CultureInfo.InvariantCulture);
        if (!int.TryParse(parts.Length == 2 ? parts[1] : "0", CultureInfo.InvariantCulture, out var exponent)) throw Unmeasured();
        var scale = (point < 0 ? 0 : parts[0].Length - point - 1) - (long)exponent;
        while (scale > 0 && coefficient != 0 && coefficient % 10 == 0) { coefficient /= 10; scale--; }
        var fraction = coefficient != 0 && scale > 0;
        var zeroCurrency = coefficient == 0 && point >= 0 && point < parts[0].Length - 1;
        if (zeroCurrency) return Vb6Value.NewCurrency(0m);
        var floating = double.Parse(normalized, CultureInfo.InvariantCulture);
        if (!double.IsFinite(floating) || floating == 0 && coefficient != 0) throw Unmeasured();
        if (!fraction)
        {
            var magnitude = Math.Abs(floating);
            if (real && magnitude < 10000000) return new Vb6Value((float)floating);
            if (magnitude < 1000000000000000) return new Vb6Value(floating);
        }
        // Check the exact decimal before parsing: Decimal.TryParse rounds tiny or over-precise fractions.
        if (scale is >= -28 and <= 28)
        {
            var scaled = scale < 0 ? coefficient * BigInteger.Pow(10, (int)-scale) : coefficient;
            if (BigInteger.Abs(scaled) <= new BigInteger(decimal.MaxValue))
            {
                var number = (decimal)scaled;
                if (scale > 0) for (var i = 0; i < scale; i++) number /= 10m;
                if (fraction && scale <= 4 && number >= -922337203685477.5808m && number <= 922337203685477.5807m)
                    return Vb6Value.NewCurrency(number);
                return Vb6Value.NewDecimal(number);
            }
        }
        return new Vb6Value(floating);
    }

    private static NotImplementedException Unmeasured() => new("UserControl PropertyBag shape or conversion is unmeasured (#4741)");

    private static void CheckLoadName(string name)
    {
        if (name.Length == 0) throw new VBRunTimeException(VBStandardError.InvalidProcedureCall);
    }

    private static bool IsLoadScalar(VT type) => type == VT.Integer || type == VT.Long || type == VT.String
        || type == VT.Boolean || type == VT.Single || type == VT.Double || type == VT.Currency
        || type == VT.Date || type == VT.Null || type == VT.Byte || type == VT.EmptyVariant;

    private static Vb6Value LoadValue(Vb6Value value)
    {
        if (value.Type == VT.Byte) return new Vb6Value((int)(byte)value.Value!);
        if (value.Type == VT.EmptyVariant) return new Vb6Value("");
        if (IsLoadScalar(value.Type) || value == Vb6Value.Nothing || value.Value is ControlFont or PanelPicture)
            return value;
        throw UnmeasuredLoad();
    }

    private static bool EqualsLoadDefault(Vb6Value value, Vb6Value fallback) =>
        value == fallback || value.TryCompareTo(fallback) == 0;

    private static NotImplementedException UnmeasuredLoad() => new("UserControl PropertyBag use during Load is unmeasured (#6848)");
}
