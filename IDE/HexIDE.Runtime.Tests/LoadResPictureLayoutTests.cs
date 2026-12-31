using System.Buffers.Binary;
using Avalonia;
using HexIDE.Imaging;
using HexIDE.Runtime.AvaloniaInterop;
using HexIDE.Runtime.Interpreter;
using SkiaSharp;

namespace HexIDE.Runtime.Tests;

// VB6 SP6 native and p-code measurements, 2026-12-31: https://github.com/hexide-io/HexIDE/issues/2626
public class LoadResPictureLayoutTests : BaseVBTestFixture
{
    private const int Black = unchecked((int)0xff000000);
    private static readonly int[] Palette = [0x123456, 0xd03020, 0x1ac87a, 0xf1b210, 0x702be7, 0xabcdef];

    static LoadResPictureLayoutTests() => Skia.Start();

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(32)]
    [InlineData(1, 40, 2)]
    [InlineData(4, 40, 16)]
    [InlineData(8, 40, 256)]
    [InlineData(4, 40, 6)]
    [InlineData(8, 40, 6)]
    [InlineData(4, 12)]
    [InlineData(8, 12)]
    [InlineData(24, 12)]
    [InlineData(24, 108)]
    [InlineData(24, 124)]
    [InlineData(24, 40, 0, 0, 0, 72)]
    [InlineData(24, 40, 0, 0, 0, 300)]
    [InlineData(32, 40, 0, 0)]
    [InlineData(32, 40, 0, 128)]
    [InlineData(16, 40, 0, 0, 555)]
    [InlineData(16, 40, 0, 0, 565)]
    [InlineData(32, 40, 0, 0, 888)]
    [InlineData(32, 40, 0, 0, -888)]
    public async Task BitmapPixels(int depth, int header = 40, int colours = 0, int alpha = 255, int fields = 0, int dpi = 96)
    {
        var paletteCount = depth <= 8 ? colours == 0 ? 1 << depth : colours : 0;
        int Index(int x, int y) => (x + 3 * y) % (depth == 1 ? 2 : 9);
        int Raw(int x, int y) => ((x * 27 + y * 7) << 16) | ((y * 41 + x * 5) << 8) | (x * 21 + y * 13);
        int Stored(int x, int y)
        {
            var rgb = Raw(x, y);
            if (depth == 16)
            {
                var greenBits = fields == 565 ? 6 : 5;
                return (rgb >> 19) << (5 + greenBits) | ((rgb >> (16 - greenBits)) & ((1 << greenBits) - 1)) << 5
                    | (rgb & 255) >> 3;
            }
            if (fields == -888) rgb = (rgb & 255) << 16 | rgb & 0xff00 | rgb >> 16;
            return depth <= 8 ? Index(x, y) : rgb | alpha << 24;
        }

        int Expected(int x, int y)
        {
            if (depth <= 8) return Index(x, y) is var i && i < paletteCount ? Palette[i % Palette.Length] : 0;
            if (depth != 16) return Raw(x, y) & 0xffffff;
            var rgb = Raw(x, y);
            var red = rgb >> 19;
            var green = (rgb >> (fields == 565 ? 10 : 11)) & (fields == 565 ? 63 : 31);
            var blue = (rgb & 255) >> 3;
            return (red * 8 + red / 4) << 16 | (fields == 565 ? green * 4 + green / 16 : green * 8 + green / 4) << 8
                | (blue * 8 + blue / 4);
        }

        var dib = Dib(9, 6, depth, Stored, header: header, colours: colours, fields: fields, dpi: dpi);
        var picture = await Load("301, vbResBitmap", Entry(2, 301, dib));
        CheckProperties(1, 238, 159);
        Pixels(picture, 9, 6, (x, y) => Black | Expected(x, y), checkDrawingBytes: depth == 16);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(4, false)]
    [InlineData(8, true)]
    [InlineData(8, false)]
    public async Task RunLengthBitmapLeavesSkippedPixelsBlack(int depth, bool end)
    {
        // Bottom row: encoded colours, two skipped pixels, then absolute colours. End on the next row.
        byte[] absolute = depth == 4 ? [0x23, 0x45, 0x60, 0] : [2, 3, 4, 5, 6, 0];
        byte[] commands = [2, (byte)(depth == 4 ? 0x12 : 1), 0, 2, 2, 0, 0, 5, .. absolute, 0, 0];
        if (end) commands = [.. commands, 0, 1];
        var dib = Dib(9, 6, depth, (_, _) => 0, colours: 6, rle: commands);
        var picture = await Load("301, vbResBitmap", Entry(2, 301, dib));
        CheckProperties(1, 238, 159);
        int[] bottom = [1, depth == 4 ? 2 : 1, -1, -1, 2, 3, 4, 5, -1];
        Pixels(picture, 9, 6, (x, y) => y == 5 && bottom[x] >= 0 ? Black | Palette[bottom[x]] : Black, checkDrawingBytes: true);
    }

    [Fact]
    public async Task BitmapWithIncompleteRunStaysRefused()
    {
        var dib = Dib(9, 6, 8, (_, _) => 0, rle: [0, 5, 1, 2, 3]);
        await Refuses("301, vbResBitmap", Entry(2, 301, dib));
    }

    [Theory]
    [InlineData("top down", 481, "Invalid picture", 1)]
    [InlineData("top down", 481, "Invalid picture", 4)]
    [InlineData("top down", 481, "Invalid picture", 8)]
    [InlineData("top down", 481, "Invalid picture", 16)]
    [InlineData("top down", 481, "Invalid picture", 24)]
    [InlineData("top down", 481, "Invalid picture", 32)]
    [InlineData("core mono", 481, "Invalid picture", 1)]
    [InlineData("file header", 481, "Invalid picture")]
    [InlineData("half the pixels", 481, "Invalid picture")]
    [InlineData("zero planes", -2147024882, "Out of memory")]
    [InlineData("embedded PNG", -2147024882, "Out of memory")]
    public async Task BitmapErrors(string layout, int number, string description, int depth = 24)
    {
        var dib = Dib(9, 6, depth, (_, _) => 0, header: layout == "core mono" ? 12 : 40);
        switch (layout)
        {
            case "top down": BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(8), -6); break;
            case "file header":
                var file = new byte[14 + dib.Length];
                file[0] = (byte)'B'; file[1] = (byte)'M';
                BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2), file.Length);
                BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(10), 54);
                dib.CopyTo(file, 14);
                dib = file;
                break;
            case "half the pixels": dib = dib[..(40 + (dib.Length - 40) / 2)]; break;
            case "zero planes": dib[12] = 0; break;
            case "embedded PNG":
                dib = [.. dib[..40], .. Png(9, 6, Palette[0])];
                dib[16] = 5;
                BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(20), dib.Length - 40);
                break;
        }

        await Error("301, vbResBitmap", number, description, Entry(2, 301, dib));
    }

    [Theory]
    [InlineData(52)]
    [InlineData(56)]
    [InlineData(108)]
    [InlineData(124)]
    public async Task ExtendedBitmapFieldsStayRefused(int header)
    {
        var dib = Dib(9, 6, 16, (_, _) => 0, header: header, fields: 565);
        await Refuses("301, vbResBitmap", Entry(2, 301, dib));
    }

    // VB6 shows the memory behind the resource in the pixel that's missing. That one is black here, and the others are right.
    [Theory]
    [InlineData(24)]
    [InlineData(32)]
    public async Task BitmapAFewBytesShortLoads(int depth)
    {
        var dib = Dib(9, 6, depth, (_, _) => 0x808080);
        var picture = await Load("301, vbResBitmap", Entry(2, 301, dib[..^2]));
        CheckProperties(1, 238, 159);
        var (_, read, _) = picture.ForPainting();
        for (var y = 0; y < 6; y++)
            for (var x = 0; x < 9; x++)
                if ((x, y) != (8, 0))
                    read(x, y).Should().Be(Black | 0x808080);
    }

    [Fact]
    public async Task BitmapARowShortStaysRefused()
    {
        var dib = Dib(9, 6, 24, (_, _) => 0);
        await Refuses("301, vbResBitmap", Entry(2, 301, dib[..^28]));
    }

    [Theory]
    [InlineData("width")]
    [InlineData("colour count")]
    [InlineData("unmeasured compression")]
    public async Task RejectsUnusableBitmapHeader(string field)
    {
        var dib = Dib(9, 6, 4, (_, _) => 0);
        switch (field)
        {
            case "width":
                BinaryPrimitives.WriteInt32LittleEndian(dib.AsSpan(4), 2_000_000_000);
                await Error("301, vbResBitmap", -2147024882, "Out of memory", Entry(2, 301, dib));
                return;
            case "colour count": BinaryPrimitives.WriteUInt32LittleEndian(dib.AsSpan(32), 4_000_000_000); break;
            case "unmeasured compression": dib[16] = 4; break;
        }
        await Refuses("301, vbResBitmap", Entry(2, 301, dib));
    }

    [Theory]
    [InlineData("24:32 48:32", 0)]
    [InlineData("16:32 64:32", 0)]
    [InlineData("48:32 64:32", 0)]
    [InlineData("16:32 24:32 48:32 64:32", 1)]
    [InlineData("16:32 48:32", 1)]
    [InlineData("48:32 16:32", 0)]
    [InlineData("24:32 40:32", 1)]
    [InlineData("40:32 24:32", 0)]
    [InlineData("48:4 16:32", 1)]
    [InlineData("16:32 32:4", 1)]
    [InlineData("32:1 32:4 32:8 32:24 32:32", 4)]
    [InlineData("32:32 32:24 32:8 32:4 32:1", 0)]
    [InlineData("32:4:0 32:8:0", 0)]
    [InlineData("32:8:0 32:4:0", 0)]
    [InlineData("16:32 32:32 48:32 256:png", 1)]
    [InlineData("16:32 32:32", 1)]
    public async Task IconGroupSelectsByEntryWidthAndDepth(string entries, int chosen)
    {
        var images = entries.Split(' ').Select((entry, i) =>
        {
            var fields = entry.Split(':');
            var size = int.Parse(fields[0]);
            return fields[1] == "png" ? PngEntry(size, size, Palette[i])
                : SolidImage(size, size, int.Parse(fields[1]), Palette[i], entryDepth: fields.Length == 3 ? 0 : null);
        }).ToArray();
        var picture = await Load("4001, vbResIcon", GroupResources(false, images));
        CheckProperties(3, 847, 847);
        Pixels(picture, 32, 32, (_, _) => Black | Palette[chosen]);
    }

    [Theory]
    [InlineData(false, 32, 16, 1)]
    [InlineData(false, 16, 32, 4)]
    [InlineData(false, 32, 32, 8)]
    [InlineData(false, 32, 32, 24)]
    [InlineData(false, 32, 32, 32)]
    [InlineData(true, 32, 32, 1)]
    [InlineData(true, 32, 32, 4)]
    [InlineData(true, 32, 32, 8)]
    [InlineData(true, 32, 32, 24)]
    [InlineData(true, 32, 32, 32)]
    public async Task GroupAcceptsMeasuredDepthsAndAspectRatios(bool cursor, int width, int height, int depth)
    {
        var picture = await Load(GroupCall(cursor), GroupResources(cursor, SolidImage(width, height, depth, Palette[0])));
        CheckProperties(3, 847, 847);
        Pixels(picture, 32, 32, (_, _) => Black | Palette[0]);
    }

    [Theory]
    [InlineData(false, 24)]
    [InlineData(false, 256)]
    [InlineData(true, 32)]
    public async Task GroupsCanContainPng(bool cursor, int size)
    {
        var picture = await Load(GroupCall(cursor), GroupResources(cursor, PngEntry(size, size, Palette[0])));
        CheckProperties(3, 847, 847);
        Pixels(picture, 32, 32, (_, _) => Black | Palette[0]);
    }

    [Theory]
    [InlineData(false, 4)]
    [InlineData(true, 8)]
    public async Task GroupWithShortPaletteReadsItsPixels(bool cursor, int depth)
    {
        var image = new GroupImage(32, 32, depth, Dib(32, 32, depth, (x, y) => (x + y) % 6, colours: 6, icon: true));
        var picture = await Load(GroupCall(cursor), GroupResources(cursor, image));
        Pixels(picture, 32, 32, (x, y) => Black | Palette[(x + y) % 6]);
    }

    [Theory]
    [InlineData(16, 48, 1, 32, 1)]
    [InlineData(48, 16, 32, 1, 0)]
    [InlineData(48, 16, 1, 32, 1)]
    [InlineData(64, 48, 32, 1, 1)]
    [InlineData(32, 32, 1, 32, 1)]
    public async Task CursorGroupsUseTheSameWidthAndDepthOrdering(int first, int second, int firstDepth, int secondDepth, int chosen)
    {
        var picture = await Load(GroupCall(true), GroupResources(true,
            SolidImage(first, first, firstDepth, Palette[0]), SolidImage(second, second, secondDepth, Palette[1])));
        CheckProperties(3, 847, 847);
        Pixels(picture, 32, 32, (_, _) => Black | Palette[chosen]);
    }

    [Theory]
    [InlineData(false, 16, 24)]
    [InlineData(false, 24, 24)]
    [InlineData(false, 48, 24)]
    [InlineData(false, 64, 24)]
    [InlineData(false, 72, 24)]
    [InlineData(true, 16, 1)]
    [InlineData(true, 48, 1)]
    [InlineData(true, 64, 1)]
    public async Task LowDepthGroupUsesNearestPixel(bool cursor, int size, int depth)
    {
        int Source(int x, int y) => depth == 1 ? (x ^ y) & 1 : (x * 3 << 16) | (y * 3 << 8);
        var image = new GroupImage(size, size, depth, Dib(size, size, depth, Source, icon: true));
        var picture = await Load(GroupCall(cursor), GroupResources(cursor, image));
        int At(int i) => (int)((i + 0.5) * size / 32);
        Pixels(picture, 32, 32, (x, y) => Black | (depth == 1 ? Palette[Source(At(x), At(y))] : Source(At(x), At(y))),
            checkDrawingBytes: true);
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(false, 24)]
    [InlineData(false, 48)]
    [InlineData(false, 64)]
    [InlineData(false, 72)]
    [InlineData(true, 16)]
    [InlineData(true, 48)]
    [InlineData(true, 64)]
    public async Task TrueColourGroupSamplesMeasuredPositions(bool cursor, int size)
    {
        static int Channel(int index) => index % 2 == 0 ? index : 255 - index;
        int Source(int x, int y) => Black | Channel(x) << 16 | Channel(y) << 8;
        var picture = await Load(GroupCall(cursor), GroupResources(cursor,
            new GroupImage(size, size, 32, Dib(size, size, 32, Source, icon: true))));
        double Expected(int i)
        {
            if (size > 64) return Channel((int)((i + 0.5) * size / 32));
            if (size == 64) return (Channel(i * 2) + Channel(i * 2 + 1)) / 2d;
            var sample = i * (size - 1) / 31d;
            var left = (int)sample;
            return Channel(left) + (Channel(Math.Min(left + 1, size - 1)) - Channel(left)) * (sample - left);
        }
        var (actualSize, read, _) = picture.ForPainting();
        actualSize.Should().Be(new PixelSize(32, 32));
        for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var pixel = read(x, y);
                ((double)((pixel >> 16) & 255)).Should().BeApproximately(Expected(x), 2, "red at ({0}, {1})", x, y);
                ((double)((pixel >> 8) & 255)).Should().BeApproximately(Expected(y), 2, "green at ({0}, {1})", x, y);
                (pixel & unchecked((int)0xff0000ff)).Should().Be(Black);
            }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task EmptyGroupOrMissingImageRaises326WithGroupId(bool cursor, bool empty)
    {
        var group = empty ? Group(cursor, []) : Group(cursor, [SolidImage(32, 32, 32, Palette[0])]);
        await Error(GroupCall(cursor), 326, "Resource with identifier '4001' not found", Entry(cursor ? 12 : 14, 4001, group));
    }

    [Theory]
    [InlineData("namedbitmap", 0)]
    [InlineData("NAMEDBITMAP", 0)]
    [InlineData("namedicon", 1)]
    [InlineData("NAMEDICON", 1)]
    public async Task PictureNamesMatchWithoutCase(string name, int kind)
    {
        var picture = kind == 0
            ? await Load($"\"{name}\", 0", LoadResourceTests.Entry((ushort)2, "NAMEDBITMAP", LoadResourceTests.Dib))
            : await Load($"\"{name}\", 1", GroupResources(false, "NAMEDICON", SolidImage(32, 32, 32, Palette[0])));
        CheckProperties((short)(kind == 0 ? 1 : 3), kind == 0 ? 53 : 847, kind == 0 ? 53 : 847);
        picture.PixelSize.Should().Be(new PixelSize(kind == 0 ? 2 : 32, kind == 0 ? 2 : 32));
    }

    [Theory]
    [InlineData("entry count")]
    [InlineData("short image")]
    public async Task MalformedGroupDoesNotReachTheDecoder(string field)
    {
        var image = SolidImage(32, 32, 32, Palette[0]);
        var group = Group(false, [image]);
        switch (field)
        {
            case "entry count": BinaryPrimitives.WriteUInt16LittleEndian(group.AsSpan(4), ushort.MaxValue); break;
            case "short image": image = image with { Bytes = image.Bytes[..^1] }; break;
        }
        await Refuses(GroupCall(false), Entry(14, 4001, group), Entry(3, 1, image.Bytes));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task GroupImageLimitIsCheckedBeforeDecoding(bool cursor, bool png)
    {
        var image = png ? PngEntry(32, 32, Palette[0]) : SolidImage(32, 32, 32, Palette[0]);
        if (png)
        {
            BinaryPrimitives.WriteInt32BigEndian(image.Bytes.AsSpan(16), 2_000_000_000);
            BinaryPrimitives.WriteInt32BigEndian(image.Bytes.AsSpan(20), 2_000_000_000);
        }
        else BinaryPrimitives.WriteInt32LittleEndian(image.Bytes.AsSpan(4), 2_000_000_000);
        await Error(GroupCall(cursor), -2147024882, "Out of memory", GroupResources(cursor, image));
    }

    private async Task Refuses(string args, params byte[][] entries)
    {
        Func<Task> run = () => RunResource($"Set p = LoadResPicture({args})", entries);
        await run.Should().ThrowAsync<NotImplementedException>().WithMessage("*#2626*");
    }

    private async Task Error(string args, int number, string description, params byte[][] entries)
    {
        await RunResource($"""
            On Error Resume Next
            Set p = LoadResPicture({args})
            Debug.Print Err.Number
            Debug.Print Err.Description
            """, entries);
        AssertDebugLog([new Vb6Value((long)number), new Vb6Value(description)]);
    }

    private async Task<PanelPicture> Load(string args, params byte[][] entries)
    {
        await RunResource($"""
            Dim p As StdPicture
            Set p = LoadResPicture({args})
            Debug.Print p.Type
            Debug.Print p.Width
            Debug.Print p.Height
            """, entries);
        // Read the same pixel source PaintPicture uses, through the object assigned by the VB program.
        context.TryGetVariable(rootEnv, "p", out var value).Should().BeTrue();
        return value.Value.Should().BeOfType<PanelPicture>().Subject;
    }

    private async Task RunResource(string code, byte[][] entries)
    {
        var path = Path.Combine(Directory.GetCurrentDirectory(), "artifacts", Guid.NewGuid() + ".res");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            File.WriteAllBytes(path, entries.SelectMany(x => x).ToArray());
            var vb = new BasicInterpreter(new MockStdLib(debug), context, rootEnv, code);
            vb.SetAppInfo(new AppInfo(ResourceFilePath: path));
            await vb.Execute();
        }
        finally { File.Delete(path); }
    }

    private void CheckProperties(short type, long width, long height) =>
        AssertDebugLog([new Vb6Value(type), new Vb6Value(width), new Vb6Value(height)]);

    private static void Pixels(PanelPicture picture, int width, int height, Func<int, int, int> expected, bool checkDrawingBytes = false)
    {
        var (size, read, _) = picture.ForPainting();
        size.Should().Be(new PixelSize(width, height));
        var coordinates = from y in Enumerable.Range(0, height) from x in Enumerable.Range(0, width) select (x, y);
        coordinates.Select(p => read(p.x, p.y)).Should().Equal(coordinates.Select(p => expected(p.x, p.y)));
        if (!checkDrawingBytes) return;
        using var shown = FrxImageHelper.TryDecodeToAvaloniaBitmap(picture.DrawingBytes);
        shown.Should().NotBeNull();
        var drawn = PicturePixels.From(shown!);
        drawn.Size.Should().Be(size);
        coordinates.Select(p => drawn[p.x, p.y]).Should().Equal(coordinates.Select(p => expected(p.x, p.y)));
    }

    private static byte[] Entry(int type, int id, byte[] bytes) => LoadResourceTests.Entry((ushort)type, (ushort)id, bytes);

    private static string GroupCall(bool cursor) => $"4001, {(cursor ? "vbResCursor" : "vbResIcon")}";

    private sealed record GroupImage(int Width, int Height, int Depth, byte[] Bytes, int? EntryDepth = null);

    private static GroupImage SolidImage(int width, int height, int depth, int colour, int? entryDepth = null) =>
        new(width, height, depth, Dib(width, height, depth, (_, _) => depth <= 8 ? Array.IndexOf(Palette, colour) : Black | colour,
            icon: true), entryDepth);

    private static GroupImage PngEntry(int width, int height, int colour) => new(width, height, 32, Png(width, height, colour));

    private static byte[] Png(int width, int height, int colour)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(new SKColor((uint)(Black | colour)));
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static byte[][] GroupResources(bool cursor, params GroupImage[] images) => GroupResources(cursor, (ushort)4001, images);

    private static byte[][] GroupResources(bool cursor, object name, params GroupImage[] images) =>
        [LoadResourceTests.Entry((ushort)(cursor ? 12 : 14), name, Group(cursor, images)),
            .. images.Select((image, i) => Entry(cursor ? 1 : 3, i + 1, cursor ? [3, 0, 5, 0, .. image.Bytes] : image.Bytes))];

    private static byte[] Group(bool cursor, GroupImage[] images)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); writer.Write((ushort)(cursor ? 2 : 1)); writer.Write((ushort)images.Length);
        for (var i = 0; i < images.Length; i++)
        {
            var image = images[i];
            if (cursor) { writer.Write((ushort)image.Width); writer.Write((ushort)(2 * image.Height)); }
            else { writer.Write((byte)image.Width); writer.Write((byte)image.Height); writer.Write((ushort)0); }
            writer.Write((ushort)1); writer.Write((ushort)(image.EntryDepth ?? image.Depth));
            writer.Write(image.Bytes.Length + (cursor ? 4 : 0)); writer.Write((ushort)(i + 1));
        }
        return stream.ToArray();
    }

    private static byte[] Dib(int width, int height, int depth, Func<int, int, int> value,
        int header = 40, int colours = 0, int fields = 0, int dpi = 96, bool icon = false, byte[]? rle = null)
    {
        var stride = (width * depth + 31) / 32 * 4;
        var paletteCount = depth <= 8 ? colours == 0 ? 1 << depth : colours : 0;
        uint[] masks = fields switch
        {
            555 => [0x7c00, 0x03e0, 0x001f],
            565 => [0xf800, 0x07e0, 0x001f],
            888 => [0xff0000, 0x00ff00, 0x0000ff],
            -888 => [0x0000ff, 0x00ff00, 0xff0000],
            _ => [],
        };

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(header);
        if (header == 12)
        {
            writer.Write((ushort)width); writer.Write((ushort)height);
            writer.Write((ushort)1); writer.Write((ushort)depth);
        }
        else
        {
            writer.Write(width); writer.Write(icon ? height * 2 : height);
            writer.Write((ushort)1); writer.Write((ushort)depth);
            writer.Write(rle is not null ? depth == 8 ? 1 : 2 : fields != 0 ? 3 : 0);
            writer.Write(rle?.Length ?? 0);
            writer.Write(dpi * 10000 / 254); writer.Write(dpi * 10000 / 254);
            writer.Write(colours); writer.Write(0);
            foreach (var mask in masks) writer.Write(mask);
            while (stream.Length < header) writer.Write((byte)0);
        }
        for (var i = 0; i < paletteCount; i++)
        {
            var colour = Palette[i % Palette.Length];
            writer.Write((byte)colour); writer.Write((byte)(colour >> 8)); writer.Write((byte)(colour >> 16));
            if (header != 12) writer.Write((byte)0);
        }
        if (rle is not null) writer.Write(rle);
        else
        {
            var row = new byte[stride];
            for (var y = height - 1; y >= 0; y--)
            {
                Array.Clear(row);
                for (var x = 0; x < width; x++)
                {
                    var pixel = value(x, y);
                    if (depth <= 8) row[x * depth / 8] |= (byte)(pixel << (8 - depth - x * depth % 8));
                    else
                        for (var channel = 0; channel < depth / 8; channel++)
                            row[x * depth / 8 + channel] = (byte)(pixel >> (8 * channel));
                }
                writer.Write(row);
            }
        }
        if (icon) writer.Write(new byte[(width + 31) / 32 * 4 * height]);
        return stream.ToArray();
    }
}
