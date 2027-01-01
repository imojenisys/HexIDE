using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using HexIDE.IDE;
using HexIDE.Imaging;

namespace HexIDE.Runtime.Interpreter;

/// <summary>The host's text clipboard. Null means no text format; an empty string is present text.</summary>
public interface ITextClipboard
{
    Task Clear();
    Task<string?> GetText();
    Task SetText(string text);
    Task<string?> GetRtf();
    Task SetRtf(string text);
    Task<bool> HasOtherFormats();
    internal Task<bool> HasBitmap() => Task.FromResult(false);
    internal Task<PanelPicture?> GetPicture(int format) => Task.FromResult<PanelPicture?>(null);
    internal Task SetPicture(PanelPicture picture) => throw new NotImplementedException("This host does not implement clipboard pictures (#4682)");
}

/// <summary>VB6's Clipboard surface, measured native and p-code (#1156, #4682).</summary>
public sealed class VbClipboard(IBasicStandardLibrary host) : ICSharpAsyncProxy, INamedParameterSource
{
    // #7584, SP6 native and p-code (oracle PR #7721).
    bool INamedParameterSource.TryGetParameters(string member, out IReadOnlyList<string> names, out int required)
    {
        (IReadOnlyList<string> Names, int Required) signature = member.ToUpperInvariant() switch
        {
            "SETTEXT" => (["Str", "Format"], 1),
            "GETTEXT" => (["Format"], 0),
            "GETFORMAT" => (["Format"], 1),
            "GETDATA" => (["Format"], 0),
            "SETDATA" => (["Picture", "Format"], 1),
            _ => ([], 0),
        };
        (names, required) = signature;
        return names.Count != 0;
    }

    void ICSharpProxy.Call(string method, List<Vb6Value> args) =>
        throw new InvalidOperationException("Clipboard calls must be awaited");

    public Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args) => CallAsync(method, args, lateBound: false);

    internal async Task<Vb6Value?> CallAsync(string method, List<Vb6Value> args, bool lateBound)
    {
        // A control stands for its default member here, as wherever a value is wanted (#790).
        if (method.ToLowerInvariant() is "gettext" or "settext" or "getformat")
            for (var i = 0; i < args.Count; i++)
                args[i] = await ControlMembers.ReadDefaultValue(args[i], "Clipboard." + method);
        switch (method.ToLowerInvariant())
        {
            case "clear":
                Count(args, 0, 0);
                await host.Clipboard.Clear();
                return null;
            case "gettext":
                Count(args, 0, 1);
                var readFormat = TextFormat(args, 0);
                if (readFormat == -16640)
                {
                    await RequireOwnFormats("GetText");
                    return new Vb6Value("");
                }
                return new Vb6Value(AnsiText((readFormat == -16639
                    ? await host.Clipboard.GetRtf() : await host.Clipboard.GetText()) ?? ""));
            case "settext":
                Count(args, 1, 2);
                var text = ObjectAsValue.Scalar(args[0], null);
                if (text.IsNull) throw new VBRunTimeException(VBStandardError.InvalidUseOfNull);
                if (text.Type.IsArray || text.Value is VbUdt)
                    throw new VBRunTimeException(VBStandardError.TypeMismatch);
                var converted = AnsiText(VbDisplay.ToText(text));
                var writeFormat = TextFormat(args, 1);
                if (writeFormat == -16640) throw new VBRunTimeException(VBStandardError.InvalidDdeLinkFormat);
                if (writeFormat == -16639) await host.Clipboard.SetRtf(converted);
                else await host.Clipboard.SetText(converted);
                return null;
            case "getformat":
                Count(args, 1, 1);
                var format = Format(args[0], false);
                if (format is 1 or 7 or 13 or 16)
                    return new Vb6Value(await host.Clipboard.GetText() is not null);
                if (format == -16639)
                    return new Vb6Value(await host.Clipboard.GetRtf() is not null);
                if (await host.Clipboard.HasBitmap())
                {
                    if (format is 2 or 8)
                        return new Vb6Value(true);
                    if (format is not (3 or 9 or 14 or -16640))
                        throw UnmeasuredHostFormat("GetFormat");
                }
                await RequireOwnFormats("GetFormat");
                return new Vb6Value(false);
            case "getdata":
                // text-clipboard.md: a clipboard with only text and RTF has no picture, even when they hold data.
                if (args.Count > 1)
                    throw UnimplementedPicture("GetData");
                var requested = PictureFormat(args, 0, "GetData");
                if (requested is 1 or 99 or -1)
                    throw new VBRunTimeException(VBStandardError.InvalidClipboardFormat);
                if (requested is not (0 or 2 or 3 or 8 or 9 or 14))
                    throw UnimplementedPicture("GetData");
                return new Vb6Value(await host.Clipboard.GetPicture(requested) ?? new PanelPicture([]));
            case "setdata":
                if (args.Count is < 1 or > 2)
                    throw UnimplementedPicture("SetData");
                await SetData(args, lateBound);
                return null;
            default:
                throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod, "Clipboard." + method);
        }
    }

    private async Task SetData(List<Vb6Value> args, bool lateBound)
    {
        var source = args[0];
        if (source.IsObject && source.Value is null)
            throw new VBRunTimeException(VBStandardError.ObjectVariableOrWithBlockVariableNotSet);
        if (lateBound && source.Value is string or short or int or long or byte or float or double or decimal)
            throw new VBRunTimeException(VBStandardError.TypeMismatch);
        if (source.Value is string)
        {
            if (source.HeldAsVariant) throw new VBRunTimeException(VBStandardError.ObjectRequired);
            throw new VBCompileErrorException("Type mismatch");
        }
        if (source.Value is not PanelPicture picture)
            throw UnimplementedPicture("SetData");
        var kind = picture.IsDrawn ? FrxImageHelper.FrxBlobKind.Bitmap : FrxImageHelper.DetectKind(picture.FileBytes);
        if (picture.FromCursor || kind is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor)
            throw new VBRunTimeException(VBStandardError.InvalidClipboardFormat);
        var format = PictureFormat(args, 1, "SetData");
        if (picture.IsEmpty && !picture.AmbientPalette && format == 0)
            return;
        if (picture.IsEnhancedMetafile)
        {
            if (format is 1 or 2 or 8 or 9 or 99 or -1 or -16639)
                throw new VBRunTimeException(PictureFormatMismatch);
            if (format is 0 or 3 or 14)
                throw new NotImplementedException("Clipboard.SetData of a metafile is not implemented (#4682)");
        }
        if (kind is not (FrxImageHelper.FrxBlobKind.Bitmap or FrxImageHelper.FrxBlobKind.Gif or FrxImageHelper.FrxBlobKind.Jpeg))
            throw UnimplementedPicture("SetData");
        if (format is 1 or 3 or 14 or 99 or -1 or -16639)
            throw new VBRunTimeException(PictureFormatMismatch);
        if (format == 9)
            return;
        if (format is not (0 or 2 or 8))
            throw UnimplementedPicture("SetData");
        await host.Clipboard.SetPicture(picture);
    }

    private static readonly VBStandardError PictureFormatMismatch = new(461, "Specified format doesn't match format of data");

    private static NotImplementedException UnimplementedPicture(string method) =>
        new("Clipboard." + method + " is not implemented (#4682)");

    private static int PictureFormat(List<Vb6Value> args, int index, string method)
    {
        if (args.Count <= index || args[index].IsMissing) return 0;
        var value = args[index];
        if (value.Value is not (short or int or long) && (index != 0 || value.Value is not (string or double)))
            throw UnimplementedPicture(method);
        try { return Format(value, false); }
        catch (VBRunTimeException error) when (error.Error.ErrNo == VBStandardError.Overflow.ErrNo)
        {
            throw UnimplementedPicture(method);
        }
    }

    private static void Count(List<Vb6Value> args, int min, int max)
    {
        if (args.Count < min || args.Count > max)
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
    }

    private static int Format(Vb6Value value, bool optional)
    {
        value = ObjectAsValue.Scalar(value, null);
        if (optional && value.IsNull)
            throw new VBRunTimeException(VBStandardError.TypeMismatch);
        return (int)VB6BuiltIns.NumericArgument(value, Vb6Value.ValueType.Integer).Value!;
    }

    private static int TextFormat(List<Vb6Value> args, int index)
    {
        if (args.Count <= index || args[index].IsMissing) return 1;
        var format = Format(args[index], true);
        if (format is not (1 or -16639 or -16640))
            throw new VBRunTimeException(VBStandardError.InvalidClipboardFormat);
        return format;
    }

    private async Task RequireOwnFormats(string method)
    {
        if (await host.Clipboard.HasOtherFormats())
            throw UnmeasuredHostFormat(method);
    }

    private static NotImplementedException UnmeasuredHostFormat(string method) =>
        new("Clipboard." + method + " of a format another application put on the clipboard is unmeasured (#5075)");

    internal static string AnsiText(string text)
    {
        if (text.IndexOf('\0') is var nul && nul >= 0) text = text[..nul];
        // The default code-page encoder uses Windows best-fit mappings (e.g. U+0100 -> A), measured in VB6.
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(Vb6TextEncoding.Ansi.CodePage)
            ?? throw new NotImplementedException("The clipboard ANSI code page is unavailable");
        return encoding.GetString(encoding.GetBytes(text));
    }
}
