using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Serialization;
using HexIDE.Imaging;
using SkiaSharp;

namespace HexIDE.Runtime.Interpreter;

// #1087, issuecomment-6428228813: saved panel pictures contain the original BMP/ICO file.
internal sealed class PanelPicture : ICSharpProxy, ICSharpPropertyBag
{
    internal const int PersistenceHeaderLength = 28;
    internal static ReadOnlySpan<byte> PersistenceClsid => [0x04, 0x52, 0xe3, 0x0b, 0x91, 0x8f, 0xce, 0x11,
        0x9d, 0xe3, 0x00, 0xaa, 0x00, 0x4b, 0xb8, 0x51];
    internal const uint PersistenceTag = 0x746c;
    internal const string UnimplementedCursorImage = "This LoadPicture cursor image is not implemented (#6525)";
    internal const string UnimplementedMetafileDrawing = "Drawing a metafile picture is not implemented (#6526)";

    private readonly Lazy<Bitmap?> bitmap;

    // #9348: a copy of the same picture shares the number even if the copy is the first one read.
    // DrawingHandles issues positive hDC values; picture handles use a disjoint range, excluding -1 so Not Handle is nonzero.
    private static long nextHandle;
    private Lazy<int> handle = new(IssueHandle);
    private bool newStdPicture;
    private bool keepOriginalFormat;
    private long palette;

    private static int IssueHandle() => checked((int)(-System.Threading.Interlocked.Increment(ref nextHandle) - 1));

    internal static PanelPicture NewStdPicture() => new([]) { newStdPicture = true, keepOriginalFormat = true };

    // A form's or PictureBox's Image, which goes on showing what's drawn there (#992). Whoever takes its file gets a copy.
    private readonly RuntimeDrawing.DrawnPicture? drawn;
    private readonly byte[] file = [];
    private readonly byte[]? selectedIcon;
    private PicturePixels? pixels;
    private Lazy<byte[]>? resourceDrawingBytes;

    internal byte[] FileBytes => drawn?.File() ?? file;
    internal long? WidthInHimetric { get; set; }

    internal bool SaveLayoutUnmeasured { get; init; }
    internal bool IsExtractedIcon { get; init; }
    internal bool FromCursor { get; init; }
    /// <summary>A resource group's icon, whose picture is 32 by 32 whatever its image's own size (#3969).</summary>
    /// <summary>Set by a host where SkiaSharp doesn't load, so nothing decodes (#8123).</summary>
    internal static bool SkiaMissing { get; set; }

    internal bool FromResource { get; }
    internal bool HasInvertingPixels { get; init; }

    // A saved tab picture carries its decoding refusal even when assigned to another tab (#7566).
    internal NotImplementedException? SavedTabDrawRefusal { get; init; }

    // The LoadPicture sources measured for PictureBox.Picture and Image.Picture (oracle PR #6578).
    // Oracle PR #7009 adds a single-frame GIF without transparent pixels.
    internal bool ControlPictureIdentityMeasured { get; private set; }

    // Measured on an empty OLE container's DragIcon and MouseIcon (oracle PR #5333).
    // Also measured on a form's empty MouseIcon, including after assignment (oracle PR #6477).
    internal Vb6Value Handle
    {
        get
        {
            InitializeEmptyPicture();
            return new Vb6Value(IsEmpty && SavedTabDrawRefusal is null ? 0L : handle.Value);
        }
    }

    /// <summary>
    /// Whether this is a <c>New StdPicture</c> that nothing has read or been given yet. From here on it's an ordinary empty picture, also where the one who asks refuses it (measured, #9134).
    /// </summary>
    internal bool Touch()
    {
        var untouched = newStdPicture;
        InitializeEmptyPicture();
        return untouched;
    }

    // An untouched New StdPicture reports Type -1 on the first read. A control taking it also initializes it (#9348).
    internal void InitializeEmptyPicture() => newStdPicture = false;

    // #7581 measured the Palette picture's Handle.
    internal bool AmbientPalette { get; init; }

    /// <summary>The pixel size a PNG's IHDR declares, for one that doesn't decode (#4967), or that an ImageList knows; null for any other picture.</summary>
    private Avalonia.PixelSize? DeclaredSize { get; init; }

    private (short Type, int Width, int Height)? Metafile { get; init; }
    internal bool IsMetafile => Metafile.HasValue;
    internal bool IsEnhancedMetafile => Metafile is { Type: 4 };

    // The size in a PNG's IHDR, which follows its 8-byte signature as the first chunk: a 4-byte length, "IHDR", then the
    // width and height, big-endian. Null unless the whole chunk is there, 33 bytes in all.
    private static Avalonia.PixelSize? PngDeclaredSize(byte[] file) =>
        file.Length >= 33 && file.AsSpan(12, 4).SequenceEqual("IHDR"u8)
            ? new Avalonia.PixelSize((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(16)),
                (int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(file.AsSpan(20)))
            : null;

    /// <summary>
    /// The most pixels this picture decodes to (#5461): the tight preview limit, unless whoever made it gave the run's,
    /// as <c>LoadPicture</c> and a running control's own picture do.
    /// </summary>
    internal long Limit { get; init; } = PictureLimits.Preview;

    internal PanelPicture(RuntimeDrawing.DrawnPicture drawn)
    {
        this.drawn = drawn;
        bitmap = new(() => null);
    }

    internal bool IsDrawn => drawn is not null;
    internal bool IsEmpty => drawn is null && file.Length == 0;

    /// <summary>The picture as it's shown, with what's see-through in it, or null where there's nothing to show.</summary>
    internal Bitmap? Shown() => IsEmpty ? null : bitmap.Value;

    internal bool IsImageOf(RuntimeDrawing drawing) => drawn?.IsLiveOn(drawing) == true;

    /// <summary>What PaintPicture takes its pixels from, premultiplied ARGB, and whether it's an icon, which has see-through ones.</summary>
    internal (Avalonia.PixelSize Size, Func<int, int, int> Read, bool Icon) ForPainting()
    {
        if (drawn is not null)
            return (drawn.Size, drawn.Reader(), false);
        Touch();
        if (FileBytes.Length == 0)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        RequireDrawable();
        var kind = FrxImageHelper.DetectKind(FileBytes);
        // A GIF's see-through colour is painted as the colour it is (measured), which its decoded picture doesn't have any more.
        using var opaque = pixels is null && kind == FrxImageHelper.FrxBlobKind.Gif
            ? FrxImageHelper.TryDecodeToAvaloniaBitmap(OpaqueGif(FileBytes), maxPixels: Limit) : null;
        pixels ??= PicturePixels.From(opaque ?? bitmap.Value
            ?? throw new NotImplementedException("PaintPicture of a picture that can't be decoded is not implemented (#992)"));
        return (pixels.Size, (x, y) => pixels[x, y], kind is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor);
    }

    // The same GIF with each picture's see-through colour switched off in the block before it.
    private static byte[] OpaqueGif(byte[] file)
    {
        var gif = (byte[])file.Clone();
        if (gif.Length < 13) return gif;
        static int Table(byte packed) => (packed & 0x80) == 0 ? 0 : 3 * (2 << (packed & 7));
        var at = 13 + Table(gif[10]);
        while (at + 1 < gif.Length && gif[at] is 0x21 or 0x2C)
        {
            if (gif[at] == 0x21)
            {
                if (gif[at + 1] == 0xF9 && at + 3 < gif.Length) gif[at + 3] &= 0xFE;
                at += 2;
            }
            else if (at + 9 < gif.Length)
                at += 11 + Table(gif[at + 9]);
            else
                break;
            while (at < gif.Length && gif[at] != 0) at += gif[at] + 1;
            at++;
        }
        return gif;
    }

    internal PanelPicture(byte[] file, bool resourceIcon = false) : this(file, resourceIcon, selectedIcon: null) { }

    private PanelPicture(byte[] file, bool resourceIcon, byte[]? selectedIcon, int resourceDepth = 0)
    {
        this.file = file;
        this.selectedIcon = selectedIcon;
        FromResource = resourceIcon;
        bitmap = new(() =>
        {
            // A picture holding a PNG was let in by FromFile's png, so it is drawn (#4967).
            var decoded = FrxImageHelper.TryDecodeToAvaloniaBitmap(selectedIcon ?? file, png: true, maxPixels: Limit);
            if (!resourceIcon || decoded is null || decoded.PixelSize == ResourceIconSize) return decoded;
            using (decoded) return ScaleResourceIcon(decoded, resourceDepth);
        });
    }

    private PanelPicture(byte[] file, Bitmap decoded)
    {
        this.file = file;
        bitmap = new(() => decoded);
    }

    /// <summary>A picture whose size its owner knows, so that reading it needs no decoding: an ImageList's entry (#8962).</summary>
    internal static PanelPicture OfSize(byte[] file, int width, int height) => new(file) { DeclaredSize = new Avalonia.PixelSize(width, height) };

    // Give another owner its own Picture identity and flags while sharing the same image.
    internal PanelPicture Copy() => drawn is null ? (PanelPicture)MemberwiseClone() : new PanelPicture(FileBytes) { Limit = PictureLimits.Run };

    // The PropertyBag writes a new bitmap with a handle of its own, measured in what-a-usercontrols-writeproperties-hands-to-load.md.
    internal PanelPicture CopyForPropertyBag()
    {
        Touch();
        var copy = Copy();
        copy.handle = new(IssueHandle);
        return copy;
    }

    internal static bool IsPictureRecord(byte[] record) =>
        record.Length >= PersistenceHeaderLength && BitConverter.ToInt32(record, 0) == record.Length - 4
        && record.AsSpan(4, 16).SequenceEqual(PersistenceClsid)
        && BitConverter.ToUInt32(record, 20) == PersistenceTag
        && BitConverter.ToInt32(record, 24) == record.Length - PersistenceHeaderLength;

    internal static PanelPicture FromRecord(byte[] record) => FromRecord(record, PictureLimits.Preview);

    internal static PanelPicture FromRecord(byte[] record, long limit)
    {
        if (!IsPictureRecord(record))
            throw new NotImplementedException("This Panel.Picture record is not implemented (#4882)");
        return FromFile(record[PersistenceHeaderLength..], limit: limit);
    }

    /// <param name="png">
    /// Read a PNG, as RDCore's <c>LoadPicture</c> does (measured under RDC, #4967): it is a bitmap picture, Type 1. VB6
    /// refuses PNG with 481 (measured). So only a run that takes RDCore's additions sets this: for its
    /// <c>LoadPicture</c>, and to read back the picture a control was given. A Panel's record never does.
    /// </param>
    /// <param name="limit">
    /// The most pixels the picture decodes to (#5461). <c>LoadPicture</c> always takes the run's, and refuses a larger
    /// picture before decoding it.
    /// </param>
    internal static PanelPicture FromFile(byte[] file, bool loadPicture = false, bool png = false,
        long limit = PictureLimits.Preview) => FromFile(file, loadPicture, png, limit, selectSavedIcon: false);

    internal static PanelPicture FromSavedFormIcon(byte[] file) =>
        FromFile(file, loadPicture: false, png: false, limit: PictureLimits.Run, selectSavedIcon: true);

    private static PanelPicture FromFile(byte[] file, bool loadPicture, bool png, long limit, bool selectSavedIcon)
    {
        var kind = FrxImageHelper.DetectKind(file);
        var iconOrCursor = kind is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor;
        if (loadPicture)
        {
            limit = PictureLimits.Run;
            if (!iconOrCursor && FrxImageHelper.DecodedSize(file) is { } size && TooLargeToLoad(kind, size))
                throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        }
        if (png && kind == FrxImageHelper.FrxBlobKind.Png)
        {
            var decoded = new PanelPicture(file) { Limit = limit };
            if (decoded.bitmap.Value is not null)
                return decoded;
            // RDC reads a PNG cut short by its header (measured, #4967): with its signature and a whole IHDR it is a
            // picture of the size IHDR declares, with no error; cut into IHDR it is 481. What such a picture draws is
            // unmeasured, and here it draws nothing (reasoned). A PNG over the limit is the same: its size and no drawing.
            return PngDeclaredSize(file) is { } declared
                ? new PanelPicture(file) { DeclaredSize = declared, Limit = limit }
                : throw new VBRunTimeException(VBStandardError.InvalidPicture);
        }
        var cursor = kind == FrxImageHelper.FrxBlobKind.Cursor;
        if (cursor && !loadPicture)
            throw new NotImplementedException("Cursor pictures outside LoadPicture are not implemented (#6525)");
        var placeableWmf = file.AsSpan().StartsWith(new byte[] { 0xd7, 0xcd, 0xc6, 0x9a });
        var standardWmf = IsStandardWmf(file);
        var emf = file.Length >= 44 && file.AsSpan().StartsWith(new byte[] { 1, 0, 0, 0 })
            && file.AsSpan(40, 4).SequenceEqual(" EMF"u8);
        if (placeableWmf || standardWmf || emf)
        {
            if (!loadPicture) throw UnmeasuredMetafile();
            if (placeableWmf) return LoadPlaceableWmf(file);
            if (emf) return LoadEmf(file);
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        }
        if (kind is not (FrxImageHelper.FrxBlobKind.Bitmap or FrxImageHelper.FrxBlobKind.Icon
            or FrxImageHelper.FrxBlobKind.Cursor or FrxImageHelper.FrxBlobKind.Jpeg or FrxImageHelper.FrxBlobKind.Gif))
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        var saveLayoutUnmeasured = kind == FrxImageHelper.FrxBlobKind.Icon
            && (file.Length < 22 || BitConverter.ToUInt16(file, 4) != 1 || file[6] != 32 || file[7] != 32);
        var hasInvertingPixels = false;
        if (loadPicture && iconOrCursor)
        {
            file = LoadPictureIcon(file, cursor, out hasInvertingPixels);
            if (FrxImageHelper.DecodedSize(file) is { } size && TooLargeToLoad(kind, size))
                throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        }
        var selectedIcon = selectSavedIcon && kind == FrxImageHelper.FrxBlobKind.Icon ? SelectedIcon(file) : null;
        var picture = new PanelPicture(file, resourceIcon: false, selectedIcon)
        {
            SaveLayoutUnmeasured = saveLayoutUnmeasured,
            FromCursor = cursor,
            HasInvertingPixels = hasInvertingPixels,
            Limit = limit,
        };
        if (picture.bitmap.Value is not { } bitmap)
            throw SkiaMissing ? PicturesUnavailable()
                : FrxImageHelper.DecodedSize(selectedIcon ?? file) is { } decoded && PictureLimits.Exceeds(decoded, limit)
                ? new NotImplementedException("A picture this large is not implemented here (#5461)")
                : new NotImplementedException("HexIDE can't read this picture's file (#4882)");
        picture.ControlPictureIdentityMeasured = loadPicture && (kind is FrxImageHelper.FrxBlobKind.Bitmap
            or FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor or FrxImageHelper.FrxBlobKind.Jpeg
            || kind == FrxImageHelper.FrxBlobKind.Gif && IsOpaqueSingleFrameGif(file, bitmap));
        return picture;
    }

    internal static NotImplementedException PicturesUnavailable() =>
        new("Pictures can't be read here, as SkiaSharp didn't load. On Linux it needs libfontconfig1 (#8123)");

    private static bool IsOpaqueSingleFrameGif(byte[] file, Bitmap bitmap)
    {
        using var stream = new MemoryStream(file, writable: false);
        using var codec = SKCodec.Create(stream);
        if (codec?.FrameCount != 1) return false;
        if (codec.Info.IsOpaque) return true;
        if (bitmap.Format != PixelFormat.Bgra8888 && bitmap.Format != PixelFormat.Rgba8888) return false;

        // A GIF can declare a transparent index without using it, as the SavePicture fixture does.
        // Check the decoded pixels a row at a time, without decoding or allocating a second bitmap.
        var size = bitmap.PixelSize;
        var row = new byte[size.Width * 4];
        var pin = GCHandle.Alloc(row, GCHandleType.Pinned);
        try
        {
            for (var y = 0; y < size.Height; y++)
            {
                bitmap.CopyPixels(new PixelRect(0, y, size.Width, 1), pin.AddrOfPinnedObject(), row.Length, row.Length);
                for (var alpha = 3; alpha < row.Length; alpha += 4)
                    if (row[alpha] != byte.MaxValue) return false;
            }
            return true;
        }
        finally
        {
            pin.Free();
        }
    }

    private static bool IsStandardWmf(ReadOnlySpan<byte> file) =>
        file.Length >= 4 && file[0] is 1 or 2 && file[1] == 0 && file[2] == 9 && file[3] == 0;

    private static NotImplementedException UnmeasuredMetafile() =>
        new("This metafile picture layout is not implemented (#6526)");

    private static PanelPicture LoadPlaceableWmf(byte[] file)
    {
        if (file.Length < 46 || !IsStandardWmf(file.AsSpan(22))) throw UnmeasuredMetafile();
        var width = BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(10)) - BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(6));
        var height = BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(12)) - BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(8));
        if (width < 0 || height < 0) throw new VBRunTimeException(VBStandardError.InvalidPicture);

        // VB6 SP6 truncates to whole twips before rounding to HiMetric, even for inch zero and a bad checksum
        // (oracle PR #6643, W1–W10 and all 86 shipped WMFs).
        var inch = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(14));
        var unitsPerInch = inch == 0 ? 1440 : inch;
        var widthTwips = width * 1440 / unitsPerInch;
        var heightTwips = height * 1440 / unitsPerInch;
        if (widthTwips == 0 && heightTwips == 0) throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (widthTwips == 0 || heightTwips == 0)
            throw new NotImplementedException("A WMF with one zero dimension in twips is not implemented (#6526)");
        static int Himetric(int twips) => (int)Math.Round(twips * 2540d / 1440, MidpointRounding.AwayFromZero);
        return new PanelPicture(file) { Metafile = (2, Himetric(widthTwips), Himetric(heightTwips)) };
    }

    private static PanelPicture LoadEmf(byte[] file)
    {
        // PR #6643 measured an 88-byte EMR_HEADER without a description. Only rclFrame gives the size.
        int Read(int offset) => BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(offset));
        if (file.Length < 108 || Read(4) != 88 || Read(48) != file.Length || Read(60) != 0)
            throw UnmeasuredMetafile();
        var width = (long)Read(32) - Read(24);
        var height = (long)Read(36) - Read(28);
        if (width is < int.MinValue or > int.MaxValue || height is < int.MinValue or > int.MaxValue)
            throw UnmeasuredMetafile();
        return new PanelPicture(file) { Metafile = (4, (int)width, (int)height) };
    }

    // VB6's LoadPicture holds a picture whole at its own depth, and refuses one that needs more than about 1.75 GB before
    // decoding it. That's measured for JPEG, which it holds at 24 bits whatever the file's own depth. A GIF, at 8 bits or
    // fewer, reaches HexIDE's own limit first, which refuses a GIF VB6 loads past 2^30 pixels. BMP, ICO and CUR are
    // unmeasured, so only HexIDE's limit applies to them (#5461, the-largest-picture-loadpicture-loads.md).
    private const long Vb6LoadPictureBytes = 7L << 28;

    internal static bool TooLargeToLoad(FrxImageHelper.FrxBlobKind kind, Avalonia.PixelSize size) =>
        (kind == FrxImageHelper.FrxBlobKind.Jpeg && (size.Width * 24L + 31) / 32 * 4 * size.Height > Vb6LoadPictureBytes)
        || PictureLimits.Exceeds(size, PictureLimits.Run);

    private static int SelectIconEntry(byte[] file, bool cursor)
    {
        // #4623 / #4748: SP6 takes the first 32-by-32 image, or the first image if none is 32-by-32.
        // #9349: those entries had equal colour counts. Within the preferred size, the greatest directory count wins.
        if (file.Length < 6) return -1;
        var count = BitConverter.ToUInt16(file, 4);
        if (count == 0 || file.Length < 6 + count * 16) return -1;
        var selected = -1;
        var best = -1;
        for (var entry = 6; entry < 6 + count * 16; entry += 16)
        {
            var offset = BitConverter.ToUInt32(file, entry + 12);
            if (offset > file.Length || (offset == file.Length && BitConverter.ToUInt32(file, entry + 8) != 0))
                return -1;
            var colours = file[entry + 2] == 0 ? 255 : file[entry + 2];
            var rank = (file[entry] == 32 && file[entry + 1] == 32 ? 256 : 0) + colours;
            if (rank > best)
            {
                selected = entry;
                best = rank;
            }
        }
        var start = BitConverter.ToUInt32(file, selected + 12);
        var length = BitConverter.ToUInt32(file, selected + 8);
        // LoadPictureIcon still handles a selected CUR whose data starts inside the file but ends past it.
        return cursor || (ulong)start + length <= (ulong)file.Length ? selected : -1;
    }

    /// <summary>An icon file cut down to the one image VB6 takes from it (#4623, #4748), or null when it can't be read.</summary>
    internal static byte[]? SelectedIcon(byte[] file)
    {
        if (SelectIconEntry(file, cursor: false) is not (>= 0 and var selected)) return null;
        if (BitConverter.ToUInt16(file, 4) == 1) return file;
        var length = (int)BitConverter.ToUInt32(file, selected + 8);
        if (length > Array.MaxLength - 22) return null;
        var start = (int)BitConverter.ToUInt32(file, selected + 12);
        var single = new byte[22 + length];
        file.AsSpan(0, 4).CopyTo(single);
        single[4] = 1;
        file.AsSpan(selected, 12).CopyTo(single.AsSpan(6));
        single[18] = 22;
        file.AsSpan(start, length).CopyTo(single.AsSpan(22));
        return single;
    }

    private static byte[] LoadPictureIcon(byte[] file, bool cursor, out bool hasInvertingPixels)
    {
        hasInvertingPixels = false;
        var selected = SelectIconEntry(file, cursor);
        if (selected < 0) return cursor ? throw UnsupportedCursor() : file;
        var declaredSize = BitConverter.ToUInt32(file, selected + 8);
        var start = (int)BitConverter.ToUInt32(file, selected + 12);
        var size = (int)Math.Min(declaredSize, file.Length - start);
        var image = file.AsSpan(start, size);
        var dib = image.Length >= 40 && BitConverter.ToUInt32(image) == 40;
        // #6478 (oracle PR #6524): a 1-bit cursor draws as an icon of the selected image. The CUR entry's words are
        // hotspot coordinates, so the icon gets its planes and depth from the DIB.
        // #6525 (oracle PR #6642): convert the image to the monochrome pixels VB6 actually draws.
        if (cursor && (!dib || BitConverter.ToUInt16(image[12..]) != 1
            || BitConverter.ToUInt16(image[14..]) is not (1 or 4 or 8 or 24 or 32)
            || BitConverter.ToInt32(image[16..]) != 0))
            throw UnsupportedCursor();
        if (image.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47 }))
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (dib)
        {
            var width = Math.Abs((long)BitConverter.ToInt32(image[4..]));
            var height = Math.Abs((long)BitConverter.ToInt32(image[8..])) / 2;
            var depth = BitConverter.ToUInt16(image[14..]);
            var colours = BitConverter.ToUInt32(image[32..]);
            var palette = (colours != 0 ? colours : depth <= 8 ? 1L << depth : 0) * 4;
            var xor = (width * depth + 31) / 32 * 4 * (decimal)height;
            var and = (width + 31) / 32 * 4 * height;
            if (cursor && (width is < 1 or > 256 || height is < 1 or > 256
                || BitConverter.ToInt32(image[4..]) != width || BitConverter.ToInt32(image[8..]) != 2 * height
                || (depth <= 8 && colours > 1 << depth)))
                throw UnsupportedCursor();
            if (image.Length < 40 + palette + xor + and)
            {
                if (cursor && (depth != 1 || image.Length < 40 + palette)) throw UnsupportedCursor();
                throw new VBRunTimeException(cursor ? VBStandardError.UnexpectedError : VBStandardError.InvalidPicture);
            }
            if (cursor)
            {
                if (size != declaredSize) throw UnsupportedCursor();
                return MonochromeCursorIcon(image, (int)width, (int)height, depth, (int)palette, out hasInvertingPixels);
            }
        }
        if (BitConverter.ToUInt16(file, 4) == 1) return file;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)1);
        writer.Write(file.AsSpan(selected, 12)); writer.Write(22); writer.Write(image);
        return stream.ToArray();
    }

    private static NotImplementedException UnsupportedCursor() => new(UnimplementedCursorImage);

    private static byte[] MonochromeCursorIcon(ReadOnlySpan<byte> image, int width, int height, int depth, int paletteBytes,
        out bool hasInvertingPixels)
    {
        hasInvertingPixels = false;
        var stride = (width * depth + 31) / 32 * 4;
        var maskStride = (width + 31) / 32 * 4;
        var maskSize = maskStride * height;
        var xor = image.Slice(40 + paletteBytes, stride * height);
        var mask = image.Slice(40 + paletteBytes + xor.Length, maskSize);
        var white = depth <= 8 ? NearestWhiteIndex(image.Slice(40, paletteBytes)) : -1;
        var mono = new byte[48 + 2 * maskSize];
        image[..14].CopyTo(mono);
        mono[14] = 1;
        mono.AsSpan(44, 3).Fill(255);
        mask.CopyTo(mono.AsSpan(48 + maskSize));
        for (var y = 0; y < height; y++)
        {
            var row = xor.Slice(y * stride, stride);
            for (var x = 0; x < width; x++)
            {
                if (!IsWhiteCursorPixel(row, x, depth, paletteBytes / 4, white)) continue;
                var offset = y * maskStride + x / 8;
                var bit = (byte)(0x80 >> (x % 8));
                hasInvertingPixels |= (mask[offset] & bit) != 0;
                mono[48 + offset] |= bit;
            }
        }
        return SingleImageIcon(mono);
    }

    private static int NearestWhiteIndex(ReadOnlySpan<byte> palette)
    {
        // Squared RGB distance is reasoned beyond the exact/near whites and red/yellow measured in PR #6642.
        var best = 0;
        var bestDistance = int.MaxValue;
        for (var offset = 0; offset < palette.Length; offset += 4)
        {
            var b = 255 - palette[offset];
            var g = 255 - palette[offset + 1];
            var r = 255 - palette[offset + 2];
            var distance = r * r + g * g + b * b;
            if (distance >= bestDistance) continue;
            best = offset / 4;
            bestDistance = distance;
        }
        return best;
    }

    private static bool IsWhiteCursorPixel(ReadOnlySpan<byte> row, int x, int depth, int paletteCount, int white)
    {
        if (depth <= 8)
        {
            var bitOffset = x * depth;
            var index = (row[bitOffset / 8] >> (8 - depth - bitOffset % 8)) & ((1 << depth) - 1);
            if (index >= paletteCount) throw UnsupportedCursor();
            return index == white;
        }
        var offset = x * (depth / 8);
        return row[offset] == 255 && row[offset + 1] == 255 && row[offset + 2] == 255
            && (depth == 24 || row[offset + 3] == 0);
    }

    private static NotImplementedException UnsupportedResourceBitmap() =>
        new("This resource bitmap layout is unmeasured (#2626)");

    private static NotImplementedException UnsupportedResourceGroup() =>
        new("This resource icon/cursor layout is not implemented (#2626)");

    private static long DibStride(int width, int depth) => (width * (long)depth + 31) / 32 * 4;

    private static void CheckResourceSize(int width, int height, Func<NotImplementedException> unsupported)
    {
        if (width <= 0 || height <= 0) throw unsupported();
        if (PictureLimits.Exceeds(new PixelSize(width, height), PictureLimits.Run))
            throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
    }

    internal static PanelPicture FromResourceBitmap(byte[] dib)
    {
        const int fileHeader = 14;
        if (dib.AsSpan().StartsWith("BM"u8))
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (dib.Length < 12) throw UnsupportedResourceBitmap();
        var header = BinaryPrimitives.ReadUInt32LittleEndian(dib);
        var core = header == 12;
        // The original probe measured the 24-bit BITMAPINFOHEADER layout. #2626 (2026-12-31) adds the other layouts.
        if (header is not (12 or 40 or 52 or 56 or 108 or 124) || header > dib.Length)
            throw UnsupportedResourceBitmap();
        var width = core ? BitConverter.ToUInt16(dib, 4) : BitConverter.ToInt32(dib, 4);
        var height = core ? BitConverter.ToUInt16(dib, 6) : BitConverter.ToInt32(dib, 8);
        var planes = BitConverter.ToUInt16(dib, core ? 8 : 12);
        var depth = BitConverter.ToUInt16(dib, core ? 10 : 14);
        var compression = core ? 0 : BitConverter.ToUInt32(dib, 16);
        if (height < 0 || core && depth == 1)
            throw new VBRunTimeException(VBStandardError.InvalidPicture);
        if (planes == 0 || compression == 5)
            throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        if (header is 52 or 56 || planes != 1 || depth is not (1 or 4 or 8 or 16 or 24 or 32)
            || core && depth is not (4 or 8 or 24)
            || compression != 0 && !(compression == 1 && depth == 8 || compression == 2 && depth == 4
                || compression == 3 && header == 40 && HasMeasuredResourceFields(dib, depth)))
            throw UnsupportedResourceBitmap();

        CheckResourceSize(width, height, UnsupportedResourceBitmap);
        if (width * 4L > int.MaxValue)
            throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
        var paletteLimit = depth <= 8 ? 1L << depth : 0;
        var palette = core ? paletteLimit : BitConverter.ToUInt32(dib, 32);
        if (palette > paletteLimit) throw UnsupportedResourceBitmap();
        if (palette == 0) palette = paletteLimit;
        var offset = header + (compression == 3 ? 12L : 0) + palette * (core ? 3 : 4);
        if (offset > dib.Length || dib.Length + (long)fileHeader > Array.MaxLength)
            throw UnsupportedResourceBitmap();
        if (compression is 0 or 3)
        {
            var expected = DibStride(width, depth) * height;
            var available = dib.Length - offset;
            // VB6 rejects the half-length probe. One that's two bytes short loads, and what's missing shows the memory
            // behind the resource. Here that's zeros, and only within the last row (#2626, 2026-12-31).
            if (available == expected / 2) throw new VBRunTimeException(VBStandardError.InvalidPicture);
            if (expected - available >= DibStride(width, depth)) throw UnsupportedResourceBitmap();
            if (available < expected) Array.Resize(ref dib, checked((int)(offset + expected)));
        }
        else if (!CompleteResourceRuns(dib.AsSpan((int)offset), width, height, depth))
            throw UnsupportedResourceBitmap();

        var file = new byte[fileHeader + dib.Length];
        BinaryPrimitives.WriteUInt16LittleEndian(file, 0x4d42);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), fileHeader + (int)offset);
        dib.CopyTo(file, fileHeader);
        // LoadResPicture runs in a program, so it takes the run's limit (#5461).
        try
        {
            var picture = FromFile(file, limit: PictureLimits.Run);
            return depth == 16 || compression is 1 or 2
                ? CorrectResourceBitmap(picture, depth, depth == 16 && compression == 3 && BitConverter.ToUInt32(dib, 44) == 0x07e0)
                : picture;
        }
        catch (NotImplementedException) when (!SkiaMissing) { throw UnsupportedResourceBitmap(); }
    }

    private static bool CompleteResourceRuns(ReadOnlySpan<byte> data, int width, int height, int depth)
    {
        if (data.IsEmpty) return false;
        long x = 0, y = 0;
        while (data.Length >= 2)
        {
            var count = data[0];
            var code = data[1];
            data = data[2..];
            if (count == 0)
            {
                switch (code)
                {
                    case 0: // End of line.
                        if (++y > height) return false;
                        x = 0;
                        continue;
                    case 1: // End of bitmap.
                        return true;
                    case 2: // Delta.
                        if (data.Length < 2) return false;
                        x += data[0];
                        y += data[1];
                        data = data[2..];
                        if (x > width || y >= height) return false;
                        continue;
                }
                count = code; // Absolute run, padded to a WORD.
                var bytes = (count * (long)depth + 15) / 16 * 2;
                if (bytes > data.Length) return false;
                data = data[(int)bytes..];
            }
            x += count;
            if (x > width || y >= height) return false;
        }
        // #2626 measured a stream finishing on a command boundary without the end-of-bitmap marker.
        return data.IsEmpty;
    }

    private static PanelPicture CorrectResourceBitmap(PanelPicture picture, int depth, bool greenHasSixBits)
    {
        using var source = picture.bitmap.Value!;
        if (source.Format != PixelFormat.Bgra8888 && source.Format != PixelFormat.Rgba8888)
            throw UnsupportedResourceBitmap();
        var size = source.PixelSize;
        var corrected = new WriteableBitmap(size, new Vector(96, 96), source.Format, AlphaFormat.Opaque);
        using (var buffer = corrected.Lock())
        {
            var stride = checked(size.Width * 4);
            var row = new int[size.Width];
            for (var y = 0; y < size.Height; y++)
            {
                var address = buffer.Address + (nint)((long)y * buffer.RowBytes);
                source.CopyPixels(new PixelRect(0, y, size.Width, 1), address, buffer.RowBytes, stride);
                Marshal.Copy(address, row, 0, row.Length);
                for (var x = 0; x < row.Length; x++)
                {
                    // Skia rounds bit fields to 8 bits and leaves skipped RLE pixels transparent. SP6 replicates
                    // the high bits of each channel and leaves skipped pixels opaque black (#2626, 2026-12-31).
                    var pixel = row[x];
                    if (depth == 16)
                    {
                        var low = (pixel & 255) >> 3;
                        var green = ((pixel >> 8) & 255) >> (greenHasSixBits ? 2 : 3);
                        var high = ((pixel >> 16) & 255) >> 3;
                        var middle = greenHasSixBits ? green * 4 + green / 16 : green * 8 + green / 4;
                        pixel = (high * 8 + high / 4) << 16 | middle << 8 | low * 8 + low / 4;
                    }
                    row[x] = pixel | unchecked((int)0xff000000);
                }
                Marshal.Copy(row, 0, address, row.Length);
            }
        }
        return new PanelPicture(picture.file, corrected)
        {
            Limit = PictureLimits.Run,
            resourceDrawingBytes = new(() =>
            {
                if ((long)size.Width * size.Height * 4 > int.MaxValue)
                    throw new VBRunTimeException(VBStandardError.OutOfMemoryHResult);
                var pixels = PicturePixels.From(corrected);
                return PictureWriter.FromPixels(size, (x, y) => pixels[x, y]);
            }),
        };
    }

    private static bool HasMeasuredResourceFields(byte[] dib, int depth)
    {
        if (dib.Length < 52) return false;
        var masks = (BitConverter.ToUInt32(dib, 40), BitConverter.ToUInt32(dib, 44), BitConverter.ToUInt32(dib, 48));
        return depth switch
        {
            16 => masks is (0x7c00, 0x03e0, 0x001f) or (0xf800, 0x07e0, 0x001f),
            32 => masks is (0xff0000, 0x00ff00, 0x0000ff) or (0x0000ff, 0x00ff00, 0xff0000),
            _ => false,
        };
    }

    internal static PanelPicture? FromResourceGroup(byte[] group, bool cursor, Func<ushort, byte[]?> image)
    {
        // #3969: 16/32 groups select 32; 16-only groups stretch to 32 (an-icon-pictures-size-and-the-image-it-draws.md).
        // #2626 (2026-12-31): at equal distance from 32, prefer the greater entry depth, then the larger width.
        const int header = 6, entrySize = 14;
        if (group.Length < header || BitConverter.ToUInt16(group, 0) != 0
            || BitConverter.ToUInt16(group, 2) != (cursor ? 2 : 1)) throw UnsupportedResourceGroup();
        var count = BitConverter.ToUInt16(group, 4);
        if (group.Length != header + count * (long)entrySize) throw UnsupportedResourceGroup();
        if (count == 0) return null;

        // GRPCURSORDIRENTRY has WORD width and doubled height. GRPICONDIRENTRY uses bytes, with 0 meaning 256.
        int Width(int offset) => cursor ? BitConverter.ToUInt16(group, offset) : group[offset] == 0 ? 256 : group[offset];
        (int Distance, int Depth, int Width) Rank(int offset)
        {
            var width = Width(offset);
            return (Math.Abs(width - 32), -BitConverter.ToUInt16(group, offset + 6), -width);
        }

        var selected = header;
        var rank = Rank(selected);
        for (var offset = header + entrySize; offset < group.Length; offset += entrySize)
        {
            var candidate = Rank(offset);
            if (candidate.CompareTo(rank) >= 0) continue;
            selected = offset;
            rank = candidate;
        }

        var resource = image(BitConverter.ToUInt16(group, selected + 12));
        if (resource is null) return null;
        // The entry's own byte count isn't asked: the resource knows its length.
        var hotspot = cursor ? 4 : 0; // RT_CURSOR stores the hotspot ahead of the DIB.
        if (resource.Length < hotspot || resource.Length - hotspot + 22L > Array.MaxLength)
            throw UnsupportedResourceGroup();
        var data = resource.AsSpan(hotspot);
        var png = data.StartsWith(ResourcePngSignature);
        int depth;
        PixelSize sourceSize;
        byte[] file;
        if (png)
        {
            if (data.Length < 33 || BinaryPrimitives.ReadUInt32BigEndian(data[8..]) != 13
                || !data.Slice(12, 4).SequenceEqual("IHDR"u8))
                throw UnsupportedResourceGroup();
            sourceSize = new PixelSize(BinaryPrimitives.ReadInt32BigEndian(data[16..]), BinaryPrimitives.ReadInt32BigEndian(data[20..]));
            CheckResourceSize(sourceSize.Width, sourceSize.Height, UnsupportedResourceGroup);
            depth = 0;
            file = SingleImageIcon(data, sourceSize.Width, sourceSize.Height, 1, 32);
        }
        else
        {
            sourceSize = ResourceIconDibSize(data, out depth);
            file = SingleImageIcon(data);
        }
        var picture = new PanelPicture(file, resourceIcon: true, selectedIcon: null, resourceDepth: depth) { Limit = PictureLimits.Run };
        if (picture.bitmap.Value is null) throw SkiaMissing ? PicturesUnavailable() : UnsupportedResourceGroup();
        if (sourceSize != ResourceIconSize)
            picture.resourceDrawingBytes = new(() =>
            {
                var scaled = PicturePixels.From(picture.bitmap.Value!);
                return FromIconPixels(ResourceIconSize, (x, y) => StraightAlpha(scaled[x, y])).FileBytes;
            });
        return picture;
    }

    private static ReadOnlySpan<byte> ResourcePngSignature => [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
    private static readonly PixelSize ResourceIconSize = new(32, 32);

    private static PixelSize ResourceIconDibSize(ReadOnlySpan<byte> data, out int depth)
    {
        if (data.Length < 40 || BitConverter.ToInt32(data) != 40 || BitConverter.ToUInt16(data[12..]) != 1
            || BitConverter.ToInt32(data[16..]) != 0) throw UnsupportedResourceGroup();
        var width = BitConverter.ToInt32(data[4..]);
        var doubledHeight = BitConverter.ToInt32(data[8..]);
        var height = doubledHeight / 2;
        CheckResourceSize(width, height, UnsupportedResourceGroup);
        depth = BitConverter.ToUInt16(data[14..]);
        if (width > 256 || height > 256 || doubledHeight % 2 != 0 || depth is not (1 or 4 or 8 or 24 or 32))
            throw UnsupportedResourceGroup();
        var paletteLimit = depth <= 8 ? 1L << depth : 0;
        var count = BitConverter.ToUInt32(data[32..]);
        var palette = count == 0 ? paletteLimit : count;
        var needed = 40 + palette * 4 + (DibStride(width, depth) + DibStride(width, 1)) * height;
        if (palette > paletteLimit || needed > data.Length) throw UnsupportedResourceGroup();
        return new PixelSize(width, height);
    }

    private static Bitmap ScaleResourceIcon(Bitmap source, int depth)
    {
        var (width, height) = (source.PixelSize.Width, source.PixelSize.Height);
        // The probes leave 32-bit sampling below 16 and between 48 and 64 open. PNG has no sampling row of its own.
        if (depth == 0 || depth == 32 && (width is < 16 or > 48 and < 64 || height is < 16 or > 48 and < 64))
            return source.CreateScaledBitmap(ResourceIconSize);

        var pixels = PicturePixels.From(source);
        var scaled = new WriteableBitmap(ResourceIconSize, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = scaled.Lock();
        var row = new int[32];
        for (var y = 0; y < 32; y++)
        {
            var (top, bottom, vertical) = ResourceSample(y, height, depth);
            for (var x = 0; x < 32; x++)
            {
                var (left, right, horizontal) = ResourceSample(x, width, depth);
                var pixel = pixels[left, top];
                if (left != right || top != bottom)
                    pixel = MixResourcePixels(pixel, pixels[right, top], pixels[left, bottom], pixels[right, bottom], horizontal, vertical);
                row[x] = pixel;
            }
            Marshal.Copy(row, 0, buffer.Address + y * buffer.RowBytes, row.Length);
        }
        return scaled;
    }

    private static (int First, int Second, double Weight) ResourceSample(int at, int extent, int depth)
    {
        if (depth < 32 || extent > 64)
        {
            var nearest = (int)((2L * at + 1) * extent / 64);
            return (nearest, nearest, 0);
        }
        if (extent == 64) return (2 * at, 2 * at + 1, 0.5);
        var position = at * (extent - 1) / 31d;
        var first = (int)position;
        return (first, Math.Min(first + 1, extent - 1), position - first);
    }

    private static int MixResourcePixels(int topLeft, int topRight, int bottomLeft, int bottomRight, double x, double y)
    {
        var result = 0;
        for (var shift = 0; shift < 32; shift += 8)
        {
            var top = ((topLeft >> shift) & 255) * (1 - x) + ((topRight >> shift) & 255) * x;
            var bottom = ((bottomLeft >> shift) & 255) * (1 - x) + ((bottomRight >> shift) & 255) * x;
            result |= (int)Math.Round(top * (1 - y) + bottom * y) << shift;
        }
        return result;
    }

    private static int StraightAlpha(int pixel)
    {
        var alpha = (int)((uint)pixel >> 24);
        if (alpha is 0 or 255) return pixel;
        var result = alpha << 24;
        for (var shift = 0; shift < 24; shift += 8)
            result |= Math.Min(255, (((pixel >> shift) & 255) * 255 + alpha / 2) / alpha) << shift;
        return result;
    }

    private static byte[] SingleImageIcon(ReadOnlySpan<byte> data) =>
        SingleImageIcon(data, BitConverter.ToInt32(data[4..]), BitConverter.ToInt32(data[8..]) / 2,
            BitConverter.ToUInt16(data[12..]), BitConverter.ToUInt16(data[14..]));

    private static byte[] SingleImageIcon(ReadOnlySpan<byte> data, int width, int height, ushort planes, ushort depth)
    {
        var file = new byte[checked(22 + data.Length)];
        file[2] = 1; file[4] = 1;
        file[6] = width >= 256 ? (byte)0 : (byte)width;
        file[7] = height >= 256 ? (byte)0 : (byte)height;
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(10), planes);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(12), depth);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(14), data.Length);
        file[18] = 22;
        data.CopyTo(file.AsSpan(22));
        return file;
    }

    internal static PanelPicture FromIconPixels(PixelSize size, Func<int, int, int> read)
    {
        var xorLength = size.Width * size.Height * 4;
        var maskStride = (size.Width + 31) / 32 * 4;
        var data = new byte[40 + xorLength + maskStride * size.Height];
        BinaryPrimitives.WriteInt32LittleEndian(data, 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), size.Width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(8), size.Height * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(14), 32);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(20), xorLength);
        // ICO stores bottom-up BGRA, then a bottom-up one-bit AND mask with each row padded to four bytes.
        for (var y = 0; y < size.Height; y++)
        {
            var row = size.Height - 1 - y;
            var xor = data.AsSpan(40 + row * size.Width * 4, size.Width * 4);
            var mask = data.AsSpan(40 + xorLength + row * maskStride, maskStride);
            for (var x = 0; x < size.Width; x++)
            {
                var pixel = read(x, y);
                if ((uint)pixel >> 24 == 0)
                    mask[x / 8] |= (byte)(0x80 >> (x % 8));
                else
                    BinaryPrimitives.WriteInt32LittleEndian(xor[(x * 4)..], pixel);
            }
        }
        return new PanelPicture(SingleImageIcon(data)) { IsExtractedIcon = true, Limit = PictureLimits.Run };
    }

    // The one place a picture that loads but can't be drawn is refused: before it is drawn, or before an assignment that
    // would draw it replaces the old picture.
    internal void RequireDrawable()
    {
        // How VB6 draws a metafile fitted no rule (oracle PR #6643).
        if (IsMetafile)
            throw new NotImplementedException(UnimplementedMetafileDrawing);
        // The icon decoder doesn't invert the background for AND 1 / XOR 1 (#6662).
        if (HasInvertingPixels) throw UnsupportedCursor();
    }

    internal Bitmap? Bitmap
    {
        get
        {
            RequireDrawable();
            return drawn is null ? bitmap.Value : FrxImageHelper.TryDecodeToAvaloniaBitmap(FileBytes, maxPixels: PictureLimits.Run);
        }
    }

    internal byte[] DrawingBytes
    {
        get
        {
            RequireDrawable();
            return selectedIcon ?? resourceDrawingBytes?.Value ?? FileBytes;
        }
    }

    internal Avalonia.PixelSize? PixelSize => drawn?.Size ?? bitmap.Value?.PixelSize ?? DeclaredSize;

    /// <param name="png">Whether PNG is read too, which RDCore's <c>LoadPicture</c> does (#4967); see <see cref="FromFile"/>.</param>
    internal static Vb6Value Load(IReadOnlyList<Vb6Value> args, VbFiles files, bool png = false)
    {
        // A size or a colour depth is no Null and no Error value, and one left out further up isn't written (measured, #7995).
        foreach (var number in args.Skip(1).Take(2))
            if (number.IsNull || number.Type == Vb6Value.ValueType.Error && !number.IsMissing)
                throw new VBRunTimeException(VBStandardError.TypeMismatch);
        while (args.Count > 1 && args[^1].IsMissing)
            args = args.Take(args.Count - 1).ToList();
        // Clearing with LoadPicture() keeps an AutoSize PictureBox's dimensions (#922).
        // So does every other way of naming no file: "", vbNullString, vbNullChar, an empty Variant, or no first argument, whatever
        // follows it (measured, #7942).
        var path = args.Count == 0 || args[0].IsMissing || args[0].Type == Vb6Value.ValueType.EmptyVariant ? "" : args[0].Value as string;
        if (path is "" or "\0")
            return new Vb6Value(new PanelPicture([]) { ControlPictureIdentityMeasured = true });
        if (args.Count == 1 && path is null && (args[0].IsNull || args[0].Type == Vb6Value.ValueType.Object && args[0].Value is null))
            throw new VBRunTimeException(VBStandardError.TypeMismatch);
        if (args.Count != 1 || path is null)
            throw new NotImplementedException("LoadPicture with a size, a colour depth or a name that isn't text is not implemented (#992)");
        // Never cut short here: what checks a path and what opens it must see the same one.
        if (path.Contains('\0'))
            throw new NotImplementedException("LoadPicture of a name with a null character in it is not implemented (#992)");
        try
        {
            var fullPath = files.FullPath(path);
            if (Directory.Exists(fullPath))
                throw FileError(VBStandardError.PathFileAccessError);
            return new Vb6Value(FromFile(File.ReadAllBytes(fullPath), loadPicture: true, png: png));
        }
        catch (FileNotFoundException) { throw FileError(VBStandardError.FileNotFound); }
        catch (DirectoryNotFoundException) { throw FileError(VBStandardError.PathNotFound); }
        catch (IOException) { throw new NotImplementedException("LoadPicture file errors are unmeasured (#4882)"); }
        catch (UnauthorizedAccessException) { throw new NotImplementedException("LoadPicture file errors are unmeasured (#4882)"); }

        VBRunTimeException FileError(VBStandardError error) => new(new VBStandardError(error.ErrNo, $"{error.Description}: '{path}'"));
    }

    public bool TryGetProperty(string name, out Vb6Value value)
    {
        value = default;
        var member = name.ToLowerInvariant();
        if (member == "handle")
        {
            value = Handle;
            return true;
        }
        if (AmbientPalette && member != "type")
            throw PaletteMember(name);
        if (member == "hpal")
        {
            value = ReadPalette();
            return true;
        }
        if (member is "attributes" or "curdc" or "keeporiginalformat")
            throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
        if (member == "render")
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        if (drawn is not null)
        {
            if (name.Equals("Type", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((short)1);
            else if (name.Equals("Width", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((long)Math.Round(drawn.Size.Width * 2540d / 96));
            else if (name.Equals("Height", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((long)Math.Round(drawn.Size.Height * 2540d / 96));
            else throw new NotImplementedException($"Image.{name} is not implemented (#992)");
            return true;
        }
        // Empty Type is measured by #3426; native handles remain refused (#2626).
        if (FileBytes.Length == 0 && member == "type")
        {
            value = new Vb6Value((short)(newStdPicture ? -1 : 0));
            InitializeEmptyPicture();
            return true;
        }
        // The empty picture's extents are Long zero (#992, loadpicture-file-kinds-and-file-errors.md).
        if (FileBytes.Length == 0 && (name.Equals("Width", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Height", StringComparison.OrdinalIgnoreCase)))
        {
            value = new Vb6Value(0L);
            if (member == "width")
                InitializeEmptyPicture();
            return true;
        }
        if (Metafile is { } metafile)
        {
            if (name.Equals("Type", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value(metafile.Type);
            else if (name.Equals("Width", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((long)metafile.Width);
            else if (name.Equals("Height", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((long)metafile.Height);
            else throw new NotImplementedException($"Panel.Picture.{name} is not implemented (#4882)");
            return true;
        }
        if (PixelSize is { } size)
        {
            if (name.Equals("Type", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((short)(FrxImageHelper.DetectKind(FileBytes) == FrxImageHelper.FrxBlobKind.Icon ? 3 : 1));
            else if (name.Equals("Width", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value(WidthInHimetric ?? (long)Math.Round(size.Width * 2540d / 96));
            else if (name.Equals("Height", StringComparison.OrdinalIgnoreCase))
                value = new Vb6Value((long)Math.Round(size.Height * 2540d / 96));
            else throw new NotImplementedException($"Panel.Picture.{name} is not implemented (#4882)");
            return true;
        }
        throw new NotImplementedException($"Panel.Picture.{name} is not implemented (#4882)");
    }

    // Measured (#7699, oracle PR #7721): these three are 438 on the empty Palette. Its other members are unmeasured.
    private static Exception PaletteMember(string name) => name.ToLowerInvariant() is "keeporiginalformat" or "attributes" or "curdc"
        ? new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod)
        : new NotImplementedException($"Ambient.Palette.{name} is not implemented (#7699)");

    private Vb6Value ReadPalette()
    {
        var kind = FrxImageHelper.DetectKind(file);
        if (drawn is not null || kind is FrxImageHelper.FrxBlobKind.Bitmap
            or FrxImageHelper.FrxBlobKind.Gif or FrxImageHelper.FrxBlobKind.Jpeg)
            return new Vb6Value(palette);
        if (IsEmpty && SavedTabDrawRefusal is null || IsMetafile
            || kind is FrxImageHelper.FrxBlobKind.Icon or FrxImageHelper.FrxBlobKind.Cursor)
            throw new VBRunTimeException(new VBStandardError(-2147467259, "Method '~' of object '~' failed"));
        throw new NotImplementedException("Panel.Picture.hPal is not implemented for this picture (#4882)");
    }

    internal static bool IsIPictureView(string? view) => string.Equals(view, "stdole.IPicture", StringComparison.OrdinalIgnoreCase)
        || string.Equals(view, "IPicture", StringComparison.OrdinalIgnoreCase);

    // #9361 measured the IPicture view of LoadPicture's empty, BMP and ICO pictures, and of New StdPicture.
    private bool IsInterfaceBitmap => FrxImageHelper.DetectKind(file) == FrxImageHelper.FrxBlobKind.Bitmap;
    private bool IsInterfaceIcon => !FromCursor && FrxImageHelper.DetectKind(file) == FrxImageHelper.FrxBlobKind.Icon;

    private void RequireMeasuredInterfacePicture(string member)
    {
        if (!AmbientPalette && (keepOriginalFormat || ControlPictureIdentityMeasured
            && (IsEmpty || IsInterfaceBitmap || IsInterfaceIcon)))
            return;
        throw new NotImplementedException($"IPicture.{member} is not implemented for this picture (#9361)");
    }

    private static VBRunTimeException AutomationError() => new(new VBStandardError(-2147467259, "Automation error"));

    internal bool TryGetInterfaceProperty(string name, out Vb6Value value)
    {
        var member = name.ToLowerInvariant();
        value = default;
        if (member is not ("attributes" or "curdc" or "keeporiginalformat" or "hpal"))
            return false;
        RequireMeasuredInterfacePicture(name);
        value = member switch
        {
            "attributes" => new Vb6Value(IsInterfaceIcon ? 2L : 0L),
            "keeporiginalformat" => new Vb6Value(keepOriginalFormat),
            "curdc" when IsInterfaceBitmap => new Vb6Value(0L),
            "hpal" when IsInterfaceBitmap => new Vb6Value(palette),
            _ => throw AutomationError(),
        };
        return true;
    }

    internal bool TrySetInterfaceProperty(string name, Vb6Value value)
    {
        var member = name.ToLowerInvariant();
        if (member is "attributes" or "curdc")
            throw new NotImplementedException($"Writing IPicture.{name} is not implemented (#9361)");
        if (member is not ("keeporiginalformat" or "hpal"))
            return false;
        RequireMeasuredInterfacePicture(name);
        if (value.Value is not ((short)1 or 1 or 1L))
            throw new NotImplementedException($"This IPicture.{name} assignment is not implemented (#9361)");
        if (member == "keeporiginalformat" ? !keepOriginalFormat : !IsInterfaceBitmap)
            throw AutomationError();
        if (member == "hpal") palette = 1;
        return true;
    }

    public bool TrySetProperty(string name, Vb6Value value)
    {
        if (AmbientPalette)
            throw PaletteMember(name);
        switch (name.ToLowerInvariant())
        {
            case "handle" or "type" or "width" or "height" or "attributes" or "curdc" or "keeporiginalformat":
                throw new VBRunTimeException(VBStandardError.ObjectDoesntSupportThisPropertyOrMethod);
            case "hpal" when value.Value is (short)0 or 0 or 0L:
                ReadPalette();
                palette = 0;
                return true;
        }
        throw new NotImplementedException($"Panel.Picture.{name} is not implemented (#4882)");
    }

    public void Call(string method, List<Vb6Value> args)
    {
        if (AmbientPalette)
            throw PaletteMember(method);
        if (args.Count == 0 && method.Equals("Render", StringComparison.OrdinalIgnoreCase))
            throw new VBRunTimeException(VBStandardError.WrongNumberOfArgumentsOrInvalidPropertyAssignment);
        throw new NotImplementedException($"Panel.Picture.{method} is not implemented (#4882)");
    }
}
