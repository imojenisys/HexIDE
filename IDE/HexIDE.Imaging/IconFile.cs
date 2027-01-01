using System;
using System.Buffers.Binary;

namespace HexIDE.Imaging;

public enum IconLoadProblem
{
    None,
    PngImage,
    MissingMask,
    Unreadable,
}

public static class IconFile
{
    /// <summary>
    /// Checks the directory and the selected image's encoding and mask for an icon import (#8580).
    /// The decoder still checks whether it can draw the picture. A missing directory entry is returned as -1.
    /// </summary>
    public static IconLoadProblem CheckImport(ReadOnlySpan<byte> file, out int selected)
    {
        selected = file.StartsWith(new byte[] { 0, 0, 1, 0 }) ? SelectEntry(file, cursor: false) : -1;
        if (selected < 0) return IconLoadProblem.Unreadable;
        var start = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[(selected + 12)..]);
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(file[(selected + 8)..]);
        var image = file.Slice(start, length);
        if (image.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47 }))
            return IconLoadProblem.PngImage;
        return DibLayout(image)?.Problem ?? IconLoadProblem.None;
    }

    public static int SelectEntry(ReadOnlySpan<byte> file, bool cursor)
    {
        // #4623 / #4748: SP6 takes the first 32-by-32 image, or the first image if none is 32-by-32.
        // #9349: those entries had equal colour counts. Within the preferred size, the greatest directory count wins.
        if (file.Length < 6) return -1;
        var count = BinaryPrimitives.ReadUInt16LittleEndian(file[4..]);
        if (count == 0 || file.Length < 6 + count * 16) return -1;
        var selected = -1;
        var best = -1;
        for (var entry = 6; entry < 6 + count * 16; entry += 16)
        {
            var offset = BinaryPrimitives.ReadUInt32LittleEndian(file[(entry + 12)..]);
            if (offset > file.Length || (offset == file.Length && BinaryPrimitives.ReadUInt32LittleEndian(file[(entry + 8)..]) != 0))
                return -1;
            var colours = file[entry + 2] == 0 ? 255 : file[entry + 2];
            var rank = (file[entry] == 32 && file[entry + 1] == 32 ? 256 : 0) + colours;
            if (rank > best)
            {
                selected = entry;
                best = rank;
            }
        }
        var start = BinaryPrimitives.ReadUInt32LittleEndian(file[(selected + 12)..]);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(file[(selected + 8)..]);
        // LoadPictureIcon still handles a selected CUR whose data starts inside the file but ends past it.
        return cursor || (ulong)start + length <= (ulong)file.Length ? selected : -1;
    }

    public static (long Width, long Height, int Depth, uint Colours, long PaletteBytes, IconLoadProblem Problem)?
        DibLayout(ReadOnlySpan<byte> image)
    {
        if (image.Length < 40 || BinaryPrimitives.ReadUInt32LittleEndian(image) != 40) return null;
        var width = Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(image[4..]));
        var height = Math.Abs((long)BinaryPrimitives.ReadInt32LittleEndian(image[8..])) / 2;
        var depth = BinaryPrimitives.ReadUInt16LittleEndian(image[14..]);
        var colours = BinaryPrimitives.ReadUInt32LittleEndian(image[32..]);
        var palette = (colours != 0 ? colours : depth <= 8 ? 1L << depth : 0) * 4;
        var xor = (width * depth + 31) / 32 * 4 * (decimal)height;
        var and = (width + 31) / 32 * 4 * height;
        var pixelEnd = 40 + palette + xor;
        var problem = image.Length < pixelEnd ? IconLoadProblem.Unreadable
            : image.Length < pixelEnd + and ? IconLoadProblem.MissingMask
            : IconLoadProblem.None;
        return (width, height, depth, colours, palette, problem);
    }
}
