using System.Globalization;
using HexIDE.Imaging;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime.BuiltinControls;

public sealed partial class VBDTPicker
{
    // The persisted bag supplies values independently. In particular, neither a saved bound nor the Value setter
    // may move CurrentDate during load (#1094, group 3 and the 30 December measurements).
    internal bool TryLoadProperty(string name, Vb6Value value)
    {
        var property = name.ToLowerInvariant();
        int Number() => value.Value switch
        {
            double number when number == Math.Truncate(number) => checked((int)number),
            long number => checked((int)number),
            _ => throw new FormatException(),
        };
        VbDate Serial() => value.Value is double serial && VbDate.InRange(serial)
            ? new VbDate(serial) : throw Unimplemented("saved " + name);
        bool Flag() => Number() switch
        {
            -1 => true, 0 => false, _ => throw Unimplemented("saved " + name),
        };

        switch (property)
        {
            case "currentdate": savedCurrent = Serial(); current = savedCurrent.Value.Instant; break;
            case "mindate": savedMin = Serial(); min = savedMin.Value.Instant; break;
            case "maxdate": savedMax = Serial(); max = savedMax.Value.Instant; break;
            case "format": TrySetProperty(name, new Vb6Value(Number() & 0xffff)); break;
            case "customformat": TrySetProperty(name, value); break;
            case "checkbox": checkBox = Flag(); break;
            case "updown": upDown = Flag(); break;
            case "enabled": IsEnabled = Flag(); break;
            case "mousepointer": mousePointer = checked((short)Number()); break;
            case "oledropmode": TrySetProperty(name, new Vb6Value(Number())); break;
            default:
                if (!IsCalendarColour(property))
                    return false;
                // The file's decimal Long can be a system colour. Code assignments keep their own measured checks.
                calendarColours[property] = Number();
                break;
        }
        return true;
    }

    internal void LoadFont(object saved)
    {
        if (saved is not Dictionary<string, object> font || font.GetValueOrDefault("Name") is not string family
            || font.GetValueOrDefault("Size") is not (int or double))
            throw Unimplemented("saved Font");
        var size = Convert.ToDouble(font["Size"], CultureInfo.InvariantCulture);
        int Metric(string name, int fallback) => font.TryGetValue(name, out var value)
            ? Convert.ToInt32(value, CultureInfo.InvariantCulture) : fallback;
        var descriptor = new VBFont(family, size, italic: Metric("Italic", 0) != 0,
            charset: Metric("Charset", 0), underline: Metric("Underline", 0) != 0,
            strikethrough: Metric("Strikethrough", 0) != 0, weight: Metric("Weight", VBFont.NormalWeight));
        if (size <= 0 || !double.IsFinite(descriptor.ToFontSize()))
            throw Unimplemented("saved Font size");
        AttachedProperties.SetFont(this, descriptor);
    }

    internal void LoadMouseIcon(byte[]? record)
    {
        if (FrxImageHelper.PicturePayload(record) is not { } file
            || FrxImageHelper.DetectKind(file) is not (FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor))
            return;
        savedMouseIcon = file;
        mouseIcon = null;
    }

    private PanelPicture ReadMouseIcon(string name) => mouseIcon ??= savedMouseIcon is { } file
        ? PanelPicture.FromFile(file, loadPicture: true) : throw Unimplemented(name);
}
