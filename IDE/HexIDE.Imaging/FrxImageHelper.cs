using System;
using System.Buffers.Binary;
using System.IO;
using Avalonia;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace HexIDE.Imaging;

/// <summary>
/// Helpers for decoding .frx blob bytes into Avalonia images.
/// </summary>
/// <remarks>
/// The IDE and the Basic provider both decode with these, so there is one copy of the checks (#3411). See this project's
/// README: a program made with File &gt; Make carries this assembly in its runner.
/// </remarks>
public static class FrxImageHelper
{
    // BMP magic: "BM"
    private static readonly byte[] BmpMagic = [0x42, 0x4D];
    // ICO magic: 00 00 01 00
    private static readonly byte[] IcoMagic = [0x00, 0x00, 0x01, 0x00];
    // CUR magic: 00 00 02 00
    private static readonly byte[] CurMagic = [0x00, 0x00, 0x02, 0x00];

    public enum FrxBlobKind
    {
        Bitmap,
        Icon,
        Cursor,
        Unknown,
        Jpeg,
        Gif,
        /// <summary>
        /// VB6 refuses PNG (481, measured), and so does every decoder here unless its caller asks for it: only RDCore's
        /// <c>LoadPicture</c> reads one (#4967).
        /// </summary>
        Png,
    }

    public static FrxBlobKind DetectKind(byte[] blob)
    {
        if (blob.Length >= 2 && blob[0] == BmpMagic[0] && blob[1] == BmpMagic[1])
            return FrxBlobKind.Bitmap;
        if (blob.Length >= 4 && blob[0] == IcoMagic[0] && blob[1] == IcoMagic[1]
                             && blob[2] == IcoMagic[2] && blob[3] == IcoMagic[3])
            return FrxBlobKind.Icon;
        if (blob.Length >= 4 && blob[0] == CurMagic[0] && blob[1] == CurMagic[1]
                             && blob[2] == CurMagic[2] && blob[3] == CurMagic[3])
            return FrxBlobKind.Cursor;
        if (blob.AsSpan().StartsWith(new byte[] { 0xff, 0xd8, 0xff }))
            return FrxBlobKind.Jpeg;
        if (blob.AsSpan().StartsWith("GIF87a"u8) || blob.AsSpan().StartsWith("GIF89a"u8))
            return FrxBlobKind.Gif;
        if (blob.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }))
            return FrxBlobKind.Png;
        return FrxBlobKind.Unknown;
    }

    /// <summary>The image bytes of a complete VB6-framed StdPicture, or null for an opaque or empty record.</summary>
    public static byte[]? PicturePayload(byte[]? record)
    {
        if (record == null || RecordPayloadOffset(record) != 4
            || StdPictureHeaderLength(record, 4) != 8
            || BitConverter.ToInt32(record, 8) != record.Length - 12
            || record.Length == 12)
            return null;
        return record[12..];
    }

    /// <summary>
    /// Where the payload starts inside a .frx record: 4 when its four-byte length prefix exactly accounts for the rest of
    /// the record, which is true of every picture record and false of every List and ItemData record, and 0 otherwise.
    /// </summary>
    public static int RecordPayloadOffset(byte[] record)
    {
        if (record.Length < 4) return 0;
        var declared = BitConverter.ToInt32(record, 0);
        return declared == record.Length - 4 ? 4 : 0;
    }

    /// <summary>How many bytes to skip before the image itself: 8 for a StdPicture stream, 0 for anything else.</summary>
    public static int StdPictureHeaderLength(byte[] bytes, int from = 0)
    {
        const uint StdPicturePreamble = 0x0000746C;
        if (bytes.Length - from < 8) return 0;
        var preamble = (uint)(bytes[from] | (bytes[from + 1] << 8) | (bytes[from + 2] << 16) | (bytes[from + 3] << 24));
        return preamble == StdPicturePreamble ? 8 : 0;
    }

    /// <summary>
    /// Attempts to decode a blob as an Avalonia Bitmap.
    /// Returns null for unknown/OLE blobs, on decoding failure, and for a picture with more than
    /// <paramref name="maxPixels"/> pixels (#5461).
    /// </summary>
    /// <param name="png">
    /// Decode a PNG too. Only a picture in a run that takes RDCore's additions asks (#4967): the designer's own Load
    /// Picture refuses PNG, as VB6's does.
    /// </param>
    /// <param name="maxPixels">The most pixels to decode. The tight <see cref="PictureLimits.Preview"/> unless the caller asks.</param>
    public static Bitmap? TryDecodeToAvaloniaBitmap(byte[]? blob, bool png = false, long maxPixels = PictureLimits.Preview) =>
        Decode(blob, maxPixels, out var bitmap, png) == PictureDecodeOutcome.Decoded ? bitmap : null;

    /// <summary>
    /// Decodes a .frx picture record, or a bare picture, unless its header claims more than <paramref name="maxPixels"/>
    /// pixels. Never throws.
    /// </summary>
    /// <param name="png">As for <see cref="TryDecodeToAvaloniaBitmap"/>.</param>
    public static PictureDecodeOutcome Decode(byte[]? blob, long maxPixels, out Bitmap? bitmap, bool png = false)
    {
        bitmap = null;
        if (blob == null || blob.Length == 0)
            return PictureDecodeOutcome.Undecodable;

        var payload = PicturePayload(blob) ?? blob;
        var kind = DetectKind(payload);
        if (kind is not (FrxBlobKind.Bitmap or FrxBlobKind.Icon or FrxBlobKind.Jpeg or FrxBlobKind.Gif)
            && !(png && kind == FrxBlobKind.Png))
            return PictureDecodeOutcome.Undecodable;
        return DecodeImage(payload, maxPixels, out bitmap);
    }

    /// <summary>
    /// Decodes image bytes, with no framing to peel and no check of their kind, unless their header claims more than
    /// <paramref name="maxPixels"/> pixels. Never throws.
    /// </summary>
    public static PictureDecodeOutcome DecodeImage(byte[] image, long maxPixels, out Bitmap? bitmap)
    {
        bitmap = null;
        // The size first, read from the header, so a picture over the limit is refused before any of its pixels are
        // allocated. A small file can claim a huge picture, and a truncated one is still decoded at its full size (#5461).
        if (DecodedSize(image) is not { } size)
            return PictureDecodeOutcome.Undecodable;
        if (PictureLimits.Exceeds(size, maxPixels))
            return PictureDecodeOutcome.TooLarge;
        try
        {
            using var stream = new MemoryStream(IconBytesForDecoding(image), writable: false);
            bitmap = new Bitmap(stream);
            return PictureDecodeOutcome.Decoded;
        }
        catch (Exception)
        {
            return PictureDecodeOutcome.Undecodable;
        }
    }

    /// <summary>
    /// An icon file's bytes as a decoder should get them. A 32-bit image with an unused alpha channel takes its transparency from the
    /// AND mask (#9350), in a copy, so that the original can still be saved. Every other file comes back as it is.
    /// </summary>
    public static byte[] IconBytesForDecoding(byte[] file)
    {
        const int iconHeader = 22, dibHeader = 40;
        if (file.Length < iconHeader + dibHeader || !file.AsSpan(0, 4).SequenceEqual(IcoMagic)
            || BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(4)) != 1)
            return file;
        var offset = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(18));
        var length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(14));
        if (offset < iconHeader || length < dibHeader || (ulong)offset + length > (ulong)file.Length)
            return file;
        var dib = file.AsSpan((int)offset, (int)length);
        if (BinaryPrimitives.ReadInt32LittleEndian(dib) != dibHeader
            || BinaryPrimitives.ReadUInt16LittleEndian(dib[12..]) != 1
            || BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]) != 32
            || BinaryPrimitives.ReadInt32LittleEndian(dib[16..]) != 0
            || BinaryPrimitives.ReadInt32LittleEndian(dib[32..]) != 0)
            return file;
        var width = BinaryPrimitives.ReadInt32LittleEndian(dib[4..]);
        var doubledHeight = BinaryPrimitives.ReadInt32LittleEndian(dib[8..]);
        if (width is < 1 or > 256 || doubledHeight is < 2 or > 512 || doubledHeight % 2 != 0)
            return file;
        var height = doubledHeight / 2;
        var stride = width * 4;
        var maskStride = (width + 31) / 32 * 4;
        var pixelLength = stride * height;
        var dibLength = dibHeader + pixelLength + maskStride * height;
        if (dib.Length < dibLength)
            return file;
        var pixels = dib.Slice(dibHeader, pixelLength);
        for (var at = 3; at < pixels.Length; at += 4)
            if (pixels[at] != 0) return file;

        var copy = new byte[iconHeader + dibLength];
        file.AsSpan(0, iconHeader).CopyTo(copy);
        BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(14), dibLength);
        BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(18), iconHeader);
        dib[..dibLength].CopyTo(copy.AsSpan(iconHeader));
        var alpha = copy.AsSpan(iconHeader + dibHeader, pixelLength);
        var mask = dib[(dibHeader + pixelLength)..];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            if ((mask[y * maskStride + x / 8] & (0x80 >> (x % 8))) == 0)
                alpha[y * stride + x * 4 + 3] = 255;
        return copy;
    }

    /// <summary>
    /// The pixel size a decode of <paramref name="image"/> gives, or null when it can't be decoded. Nothing is allocated for
    /// its pixels.
    /// </summary>
    /// <remarks>
    /// The size comes from SkiaSharp's codec, the one Avalonia's <see cref="Bitmap"/> decodes with, which reads only the
    /// header. So it can't differ from the size a decode allocates. A parser of our own could: a GIF's first frame, for
    /// one, enlarges the picture past its logical screen.
    /// </remarks>
    public static PixelSize? DecodedSize(byte[] image)
    {
        if (image.Length == 0)
            return null;
        try
        {
            using var data = SKData.CreateCopy(image);
            using var codec = SKCodec.Create(data);
            return codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0
                ? null
                : new PixelSize(codec.Info.Width, codec.Info.Height);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
