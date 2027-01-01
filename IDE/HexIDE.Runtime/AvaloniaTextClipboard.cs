using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using HexIDE.IDE;
using HexIDE.Imaging;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;

namespace HexIDE.Runtime;

/// <summary>Resolves the owning window's clipboard at call time, including calls before a form is shown.</summary>
public sealed class AvaloniaTextClipboard(Func<IClipboard?> resolve) : ITextClipboard
{
    private IClipboard Clipboard => resolve()
        ?? throw new NotImplementedException("The host has no system clipboard (#1156)");

    internal static readonly DataFormat<byte[]> RtfFormat = DataFormat.CreateBytesPlatformFormat(
        OperatingSystem.IsWindows() ? "Rich Text Format" : OperatingSystem.IsMacOS() ? "public.rtf" : "text/rtf");

    // Avalonia Win32 ClipboardFormatRegistry.cs:39-47 names these text companions this way (#5078).
    // Other platforms have no known companions: extra Linux text targets count as other formats when replacing text.
    private static readonly DataFormat[] TextCompanions =
    [
        DataFormat.CreateBytesPlatformFormat("Unknown_Format_1"),
        DataFormat.CreateBytesPlatformFormat("Unknown_Format_7"),
        DataFormat.CreateBytesPlatformFormat("Unknown_Format_16")
    ];

    // Avalonia Win32's ClipboardFormatRegistry expands Bitmap into these platform formats.
    // X11 also advertises its PNG and JPEG targets separately from Bitmap.
    // CF_DIB comes first: it's what VB6 reads, and it has no transparency where the PNG beside it has, as in a browser's copy.
    private static readonly DataFormat<byte[]>[] EncodedBitmaps =
        new[] { "CF_DIB", "image/png", "PNG", "image/jpeg", "CF_DIBV5" }.Select(DataFormat.CreateBytesPlatformFormat).ToArray();
    private static readonly DataFormat NativeBitmap = DataFormat.CreateBytesPlatformFormat("CF_BITMAP");

    private static Encoding AnsiEncoding => CodePagesEncodingProvider.Instance.GetEncoding(Vb6TextEncoding.Ansi.CodePage)
        ?? throw new NotImplementedException("The clipboard ANSI code page is unavailable");

    public async Task<string?> GetRtf()
    {
        var bytes = await Clipboard.TryGetValueAsync(RtfFormat);
        return bytes is null ? null : DecodeRtf(bytes);
    }

    internal static string DecodeRtf(byte[] bytes)
    {
        var nul = Array.IndexOf(bytes, (byte)0);
        return AnsiEncoding.GetString(bytes, 0, nul < 0 ? bytes.Length : nul);
    }

    public Task SetRtf(string text) => Replace(RtfFormat, AnsiEncoding.GetBytes(text + "\0"));

    public async Task<bool> HasOtherFormats() =>
        (await Clipboard.GetDataFormatsAsync()).Any(format => !IsText(format) && format != RtfFormat && !IsBitmap(format));

    private static bool IsText(DataFormat format) => format == DataFormat.Text || TextCompanions.Contains(format);
    private static bool IsBitmap(DataFormat format) =>
        format == DataFormat.Bitmap || format == NativeBitmap || EncodedBitmaps.Any(encoded => encoded == format);

    public Task Clear() => Clipboard.ClearAsync();
    public Task<string?> GetText() => Clipboard.TryGetTextAsync();
    public Task SetText(string text) => Replace(DataFormat.Text, text);

    async Task<bool> ITextClipboard.HasBitmap() => (await Clipboard.GetDataFormatsAsync()).Any(IsBitmap);

    async Task<bool> ITextClipboard.HasFormat(int format)
    {
        if (format is not (>= 1 and <= 17 or -16639 or -16640)) return false;
        var group = FormatGroup(format);
        return (await Clipboard.GetDataFormatsAsync()).Any(f => FormatGroup(FormatNumber(f)) == group);
    }

    // text-clipboard.md (#5075): Windows can supply these companion formats even from a single source format.
    private static int FormatGroup(int format) => format switch
    {
        7 or 13 or 16 => 1,
        8 or 17 => 2,
        14 => 3,
        _ => format,
    };

    private static int FormatNumber(DataFormat format)
    {
        if (IsText(format)) return 1;
        if (IsBitmap(format)) return 2;
        if (format == DataFormat.File) return 15;
        if (format.Kind != DataFormatKind.Platform) return 0;
        if (IsLink(format)) return -16640;
        if (format.Identifier.Equals("Rich Text Format", StringComparison.OrdinalIgnoreCase)) return -16639;

        // Win32 uses Unknown_Format_<id> for predefined formats absent from Avalonia's ClipboardFormat enum.
        const string unknownPrefix = "Unknown_Format_";
        return format.Identifier switch
        {
            "CF_TEXT" or "CF_OEMTEXT" or "CF_UNICODETEXT" or "CF_LOCALE" or
                "text/plain" or "text/plain;charset=utf-8" or "public.utf8-plain-text" => 1,
            "public.png" => 2,
            "CF_METAFILEPICT" or "CF_ENHMETAFILE" or "image/wmf" or "image/x-wmf" or "image/emf" or "image/x-emf" => 3,
            "CF_PALETTE" => 9,
            "CF_HDROP" or "text/uri-list" or "public.file-url" => 15,
            "text/rtf" or "public.rtf" => -16639,
            var name when name.StartsWith(unknownPrefix, StringComparison.Ordinal)
                && int.TryParse(name.AsSpan(unknownPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                && id is >= 1 and <= 17 => id,
            _ => 0,
        };
    }

    private static bool IsLink(DataFormat format) =>
        format.Kind == DataFormatKind.Platform && format.Identifier.Equals("Link", StringComparison.OrdinalIgnoreCase);

    async Task<string?> ITextClipboard.GetLink()
    {
        using var data = await Clipboard.TryGetDataAsync();
        if (data is null || data.Formats.FirstOrDefault(IsLink) is not { } format
            || data.GetItems(format).FirstOrDefault() is not { } item
            || await item.TryGetRawAsync(format) is not byte[] bytes)
            return null;
        return DecodeLink(bytes);
    }

    private static string? DecodeLink(ReadOnlySpan<byte> bytes)
    {
        var parts = new string[3];
        for (var i = 0; i < parts.Length; i++)
        {
            var nul = bytes.IndexOf((byte)0);
            if (nul <= 0) return null;
            parts[i] = AnsiEncoding.GetString(bytes[..nul]);
            bytes = bytes[(nul + 1)..];
        }
        return parts[0] + "|" + parts[1] + "!" + parts[2];
    }

    async Task<PanelPicture?> ITextClipboard.GetPicture(int format)
    {
        using var data = await Clipboard.TryGetDataAsync();
        if (data is null) return null;
        if (format is 0 or 3 or 14 && data.Formats.Any(f => FormatGroup(FormatNumber(f)) == 3))
            throw new NotImplementedException("Clipboard.GetData of a metafile is not implemented (#4682)");
        if ((format == 9 || format == 0 && !data.Formats.Any(IsBitmap)) && data.Formats.Any(f => FormatNumber(f) == 9))
            throw new NotImplementedException("Clipboard.GetData of a palette is not implemented (#4682)");
        if (format is not (0 or 2 or 8) || data.Items.FirstOrDefault(item => item.Formats.Any(IsBitmap)) is not { } source)
            return null;
        var bitmap = await ReadBitmap(source);
        try
        {
            var pixels = PicturePixels.From(bitmap);
            return new PanelPicture(BitmapFile(pixels.Size, (x, y) => pixels[x, y])) { Limit = PictureLimits.Run };
        }
        catch (OverflowException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
        catch (OutOfMemoryException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
    }

    async Task ITextClipboard.SetPicture(PanelPicture picture)
    {
        var (size, read, _) = picture.ForPainting();
        var bitmap = DecodeBitmap(BitmapFile(size, read));
        await Replace(DataFormat.Bitmap, bitmap);
    }

    private static byte[] BitmapFile(PixelSize size, Func<int, int, int> read)
    {
        int ReadOpaque(int x, int y)
        {
            var pixel = read(x, y);
            if ((uint)pixel >> 24 != 255)
                throw new NotImplementedException("Clipboard transfer of a bitmap with transparency is not implemented (#4682)");
            return pixel;
        }

        CheckBitmapSize(size);
        try { return PictureWriter.FromPixels(size, ReadOpaque); }
        catch (OverflowException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
        catch (OutOfMemoryException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
    }

    private static void CheckBitmapSize(PixelSize size)
    {
        if (size.Width <= 0 || size.Height <= 0)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (PictureLimits.Exceeds(size, PictureLimits.Run))
            throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
    }

    private static async Task<Bitmap> ReadBitmap(IAsyncDataTransferItem item)
    {
        try
        {
            foreach (var format in EncodedBitmaps)
                if (item.Formats.Contains(format) && await item.TryGetRawAsync(format) is byte[] bytes)
                    return DecodeBitmap(format.Identifier is "CF_DIB" or "CF_DIBV5" ? PackedDibFile(bytes) : bytes);

            // macOS, Wayland and Win32's HBITMAP can expose just Avalonia's already decoded bitmap.
            var bitmap = await item.TryGetValueAsync(DataFormat.Bitmap)
                ?? throw new VBRunTimeException(VBStandardError.InvalidPicture);
            CheckBitmapSize(bitmap.PixelSize);
            return bitmap;
        }
        catch (OutOfMemoryException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
        catch (OverflowException) { throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException or InvalidDataException or IOException)
        {
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        }
    }

    private static Bitmap DecodeBitmap(byte[] bytes)
    {
        var kind = FrxImageHelper.DetectKind(bytes);
        if (kind is not (FrxImageHelper.FrxBlobKind.Bitmap or FrxImageHelper.FrxBlobKind.Png or FrxImageHelper.FrxBlobKind.Jpeg))
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (FrxImageHelper.DecodedSize(bytes) is { } size)
        {
            CheckBitmapSize(size);
            if (PanelPicture.TooLargeToLoad(kind, size))
                throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        }
        return FrxImageHelper.TryDecodeToAvaloniaBitmap(bytes, png: true, maxPixels: PictureLimits.Run)
            ?? throw (PanelPicture.SkiaMissing ? PanelPicture.PicturesUnavailable()
                : new NotImplementedException("HexIDE can't read this picture's file (#4882)"));
    }

    private static byte[] PackedDibFile(byte[] dib)
    {
        // CF_DIB and CF_DIBV5 carry a packed DIB. Supply its BMP file header so the normal decoder can read it.
        ReadOnlySpan<byte> data = dib;
        if (data.Length < 12)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        var header = BinaryPrimitives.ReadUInt32LittleEndian(data);
        var core = header == 12;
        if (header is not (12 or 40 or 52 or 56 or 108 or 124) || header > data.Length)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        var width = core ? BinaryPrimitives.ReadUInt16LittleEndian(data[4..]) : BinaryPrimitives.ReadInt32LittleEndian(data[4..]);
        var height = core ? BinaryPrimitives.ReadUInt16LittleEndian(data[6..]) : BinaryPrimitives.ReadInt32LittleEndian(data[8..]);
        if (height == int.MinValue)
            throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        CheckBitmapSize(new PixelSize(width, Math.Abs(height)));
        var depth = BinaryPrimitives.ReadUInt16LittleEndian(data[(core ? 10 : 14)..]);
        var compression = core ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(data[16..]);
        var planes = BinaryPrimitives.ReadUInt16LittleEndian(data[(core ? 8 : 12)..]);
        if (planes != 1 || depth is not (1 or 4 or 8 or 16 or 24 or 32))
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (compression != 0 && !(compression == 3 && depth is 16 or 32))
            throw new NotImplementedException("Clipboard.GetData of this packed bitmap layout is not implemented (#4682)");

        var colors = core ? 0 : BinaryPrimitives.ReadUInt32LittleEndian(data[32..]);
        var palette = colors == 0 && depth <= 8 ? 1L << depth : colors;
        var offset = header + (header == 40 && compression == 3 ? 12 : 0) + palette * (core ? 3 : 4);
        var stride = (width * (long)depth + 31) / 32 * 4;
        const int fileHeader = 14;
        if (offset + stride * Math.Abs(height) > data.Length || data.Length > Array.MaxLength - fileHeader)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        var file = new byte[fileHeader + data.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(file, 0x4d42);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), fileHeader + (int)offset);
        data.CopyTo(file.AsSpan(fileHeader));
        return file;
    }

    private async Task Replace(DataFormat replaced, object value)
    {
        bool Replaces(DataFormat format) => format == replaced
            || replaced == DataFormat.Text && IsText(format) || replaced == DataFormat.Bitmap && IsBitmap(format);
        NotImplementedException UnreadableFormat() => new(
            $"Clipboard.{(replaced == DataFormat.Bitmap ? "SetData" : "SetText")} cannot preserve an unreadable format; call Clipboard.Clear first (#1246)");
        var clipboard = Clipboard;
        using var current = await clipboard.TryGetDataAsync();
        var items = new List<SnapshotItem>();
        if (current != null)
        {
            foreach (var source in current.Items)
            {
                var values = new Dictionary<DataFormat, object>();
                if (replaced != DataFormat.Bitmap && source.Formats.Any(IsBitmap))
                    values.Add(DataFormat.Bitmap, await ReadBitmap(source));
                foreach (var format in source.Formats)
                {
                    if (Replaces(format) || IsBitmap(format)) continue;
                    // Read everything before replacing the clipboard: delayed reads may become invalid afterwards.
                    values.Add(format, await source.TryGetRawAsync(format) ?? throw UnreadableFormat());
                }
                if (values.Count > 0) items.Add(new SnapshotItem(values));
            }
        }
        var formats = current?.Formats ?? await clipboard.GetDataFormatsAsync();
        if (formats.Any(format => !Replaces(format)
            && !items.Any(item => item.Values.ContainsKey(IsBitmap(format) ? DataFormat.Bitmap : format))))
            throw UnreadableFormat();
        if (items.Count == 0 && replaced == DataFormat.Text)
        {
            await clipboard.SetTextAsync((string)value);
            return;
        }
        if (items.Count == 0) items.Add(new SnapshotItem(new Dictionary<DataFormat, object>()));
        items[0].Values[replaced] = value;
        await clipboard.SetDataAsync(new Snapshot(items));
    }

    private sealed class Snapshot(List<SnapshotItem> items) : IDataTransfer, IAsyncDataTransfer
    {
        public IReadOnlyList<DataFormat> Formats => items.SelectMany(item => item.Formats).Distinct().ToArray();
        IReadOnlyList<IDataTransferItem> IDataTransfer.Items => items;
        IReadOnlyList<IAsyncDataTransferItem> IAsyncDataTransfer.Items => items;
        public void Dispose() { }
    }

    private sealed class SnapshotItem(Dictionary<DataFormat, object> values) : IDataTransferItem, IAsyncDataTransferItem
    {
        public Dictionary<DataFormat, object> Values => values;
        public IReadOnlyList<DataFormat> Formats => values.Keys.ToArray();
        public object? TryGetRaw(DataFormat format) => values.GetValueOrDefault(format);
        public Task<object?> TryGetRawAsync(DataFormat format) => Task.FromResult(TryGetRaw(format));
    }
}
