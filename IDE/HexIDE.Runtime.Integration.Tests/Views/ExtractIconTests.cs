using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using HexIDE.Integration.Tests.Views;
using HexIDE.Runtime.BuiltinControls;
using HexIDE.Runtime.Components.InBox;
using HexIDE.Runtime.Interpreter;
using SkiaSharp;

namespace HexIDE.Runtime.Integration.Tests.Views;

// VB6 SP6 native and p-code, #9133 and docs/vb6-fidelity-oracle/new-stdpicture-extracticon-and-a-saved-icon.md.
public class ExtractIconTests
{
    private const string Form = """
        VERSION 5.00
        Begin VB.Form Form1
           ClientWidth = 6000
           ClientHeight = 3600
           Begin MSComctlLib.ImageList Images
           End
           Begin MSComctlLib.ImageList OtherImages
           End
           Begin MSComctlLib.ListView List1
              Width = 3000
              Height = 2000
           End
           Begin MSComctlLib.StatusBar Bar
              Width = 3000
              Height = 375
           End
           Begin MSComCtl2.FlatScrollBar Flat1
              Width = 2000
              Height = 255
           End
           Begin VB.CommandButton Command1
              Width = 1200
              Height = 375
           End
           Begin VB.PictureBox Pic
              BorderStyle = 0
              AutoRedraw = -1
              ScaleMode = 3
              Width = 2000
              Height = 1000
           End
        End
        Attribute VB_Name = "Form1"

        """;

    private static byte[] Bitmap(int width, int height) =>
        PictureWriter.FromPixels(new PixelSize(width, height), (x, _) => x < width / 2 ? 0xff00ff : 0xff8040);

    private static readonly byte[] TwoPixelIcon = Convert.FromHexString("""
        000001000100 0202000001002000 40000000 16000000
        28000000 02000000 04000000 01002000 00000000 10000000
        00000000 00000000 00000000 00000000
        4080FFFF 4080FFFF 00000000 4080FFFF
        00000000 80000000
        """.ReplaceLineEndings("").Replace(" ", ""));

    private static async Task<string[]> Run(string body, byte[]? file = null, string extension = "bmp", string setup = "")
    {
        using var files = new PictureFiles(file ?? Bitmap(16, 16), extension);
        return Printed(await ContainerRuntimeHarness.RunSubMain(Form, $"""
            Sub Main()
                Dim images As Object, src As Object, entry As Object, p As Object, q As Object
                Load Form1
                Set images = Form1.Images
                Set src = LoadPicture({files.Source})
                {setup}
                Set entry = images.ListImages.Add(, , src)
                {body}
                Unload Form1
            End Sub
            """));
    }

    private static string[] Printed(IEnumerable<Vb6Value> values) =>
        values.Select(value => Convert.ToString(value.Value, CultureInfo.InvariantCulture)!).ToArray();

    [AvaloniaFact]
    public async Task Before_extraction_an_entry_exposes_the_picture_given_to_Add() =>
        (await Run("Debug.Print entry.Picture Is src")).Should().Equal("True");

    [AvaloniaTheory]
    [InlineData(16, 423)]
    [InlineData(24, 635)]
    [InlineData(32, 847)]
    public async Task Each_extraction_replaces_the_picture_and_keeps_the_list_size(int size, int himetric) =>
        (await Run("""
            Debug.Print entry.Picture.Type
            Set p = Form1.Images.ListImages(1).ExtractIcon
            Debug.Print p.Type, p.Width, p.Height, p Is entry.Picture, p Is src
            Set q = entry.ExtractIcon()
            Debug.Print p Is q, p Is entry.Picture, q Is entry.Picture, entry.Picture.Type
            """, setup: $"images.ImageWidth = {size}: images.ImageHeight = {size}"))
        .Should().Equal("1", "3", himetric.ToString(CultureInfo.InvariantCulture), himetric.ToString(CultureInfo.InvariantCulture),
            "True", "False", "False", "False", "True", "3");

    [AvaloniaTheory]
    [InlineData("Icon")]
    [InlineData("MouseIcon")]
    [InlineData("Pic.DragIcon")]
    [InlineData("Pic.Picture")]
    public async Task Picture_properties_take_the_icon_with_Set_and_without(string member) =>
        (await Run($"""
            Set Form1.{member} = Form1.Images.ListImages(1).ExtractIcon
            Debug.Print Form1.{member}.Type
            Form1.{member} = Form1.Images.ListImages(1).ExtractIcon
            Debug.Print Form1.{member}.Type
            """)).Should().Equal("3", "3");

    [AvaloniaFact]
    public async Task A_StatusBar_panel_takes_the_icon_with_Set_and_without() =>
        (await Run("""
            Dim panels As Object
            Set panels = Form1.Bar.Panels
            panels.Clear
            panels.Add
            Set panels(1).Picture = entry.ExtractIcon
            Debug.Print panels(1).Picture.Type
            panels(1).Picture = entry.ExtractIcon
            Debug.Print panels(1).Picture.Type
            """)).Should().Equal("3", "3");

    [AvaloniaFact]
    public async Task A_controls_MouseIcon_takes_the_icon_via_its_supported_puts() =>
        (await Run("""
            Set Form1.Flat1.MouseIcon = entry.ExtractIcon
            Debug.Print Form1.Flat1.MouseIcon.Type
            CallByName Form1.Command1, "MouseIcon", VbSet, entry.ExtractIcon
            Debug.Print Form1.Command1.MouseIcon.Type
            CallByName Form1.Command1, "MouseIcon", VbLet, entry.ExtractIcon
            Debug.Print Form1.Command1.MouseIcon.Type
            """)).Should().Equal("3", "3", "3");

    [AvaloniaTheory]
    [InlineData("Set", "Screen", "src")]
    [InlineData("", "Screen", "src")]
    [InlineData("Set", "screenObject", "src")]
    [InlineData("", "screenObject", "src")]
    [InlineData("Set", "Screen", "entry.ExtractIcon")]
    [InlineData("", "Screen", "entry.ExtractIcon")]
    public async Task Screen_MouseIcon_takes_an_icon_with_or_without_Set(string assignment, string screen, string source)
    {
        // The Screen object oracle (#7589) for a loaded icon and #9133 for ExtractIcon.
        var values = await Run($"""
            Dim screenObject As Object
            Set screenObject = Screen
            {assignment} {screen}.MouseIcon = {source}
            Debug.Print {screen}.MouseIcon.Type
            """, TwoPixelIcon, "ico");
        values.Should().Equal("3");
    }

    [AvaloniaTheory]
    [InlineData("LoadPicture()", "0", "0")]
    [InlineData("Nothing", "0", "0")]
    [InlineData("$bmp", "380", "3")]
    public async Task Screen_MouseIcon_clears_or_refuses_as_measured(string source, string error, string type)
    {
        // The Screen object oracle (#7589) measures these puts with Set.
        var values = await Run($"""
            Set Screen.MouseIcon = entry.ExtractIcon
            On Error Resume Next
            Set Screen.MouseIcon = {source.Replace("$bmp", PictureThroughAFormTests.PictureFile("x24.bmp"))}
            Debug.Print Err.Number, Screen.MouseIcon.Type
            """, TwoPixelIcon, "ico");
        values.Should().Equal(error, type);
    }

    [AvaloniaFact]
    public async Task Another_ImageList_takes_the_icon() =>
        (await Run("""
            Form1.OtherImages.ListImages.Add , , Form1.Images.ListImages(1).ExtractIcon
            Set q = Form1.OtherImages.ListImages.Add(, , Form1.Images.ListImages(1).ExtractIcon)
            Debug.Print Form1.OtherImages.ListImages(1).Picture.Type, q.Picture.Type
            """)).Should().Equal("3", "3");

    [AvaloniaTheory]
    [InlineData("Set p = entry.ExtractIcon(1)", "450")]
    [InlineData("Set Form1.Images.ListImages(1).ExtractIcon = src", "438")]
    public async Task Bad_arguments_and_assignment_raise_the_measured_errors(string statement, string number) =>
        (await Run($"""
            On Error Resume Next
            {statement}
            Debug.Print Err.Number, entry.Picture.Type
            """)).Should().Equal(number, "1");

    [AvaloniaTheory]
    [InlineData("Remove 1")]
    [InlineData("Clear")]
    public async Task An_icon_outlives_its_entry(string delete) =>
        (await Run($"""
            Set p = entry.ExtractIcon
            images.ListImages.{delete}
            Debug.Print p.Type, p.Width, p.Height
            On Error Resume Next
            Set q = entry.ExtractIcon
            Debug.Print Err.Number
            """)).Should().Equal("3", "423", "423", "35605");

    [AvaloniaFact]
    public async Task Extracted_icons_have_distinct_handles_and_no_palette() =>
        (await Run("""
            Set p = entry.ExtractIcon
            Set q = entry.ExtractIcon
            Debug.Print p.Handle <> 0, q.Handle <> 0, p.Handle <> q.Handle, CLng(p) = p.Handle
            On Error Resume Next
            Debug.Print p.hPal
            Debug.Print Err.Number, Err.Description
            """)).Should().Equal("True", "True", "True", "True", "-2147467259", "Method '~' of object '~' failed");

    [AvaloniaFact]
    public async Task Each_extraction_uses_the_mask_now_and_PaintPicture_shows_the_ground() =>
        (await Run("""
            Set q = Form1.Pic
            q.BackColor = vbGreen
            q.Cls
            images.UseMaskColor = False
            Set p = entry.ExtractIcon
            q.PaintPicture p, 0, 0
            Debug.Print q.Point(11, 0), q.Point(12, 0)
            images.UseMaskColor = True
            images.MaskColor = vbMagenta
            Set p = entry.ExtractIcon
            q.PaintPicture p, 24, 0
            Debug.Print q.Point(35, 0), q.Point(36, 0)
            images.MaskColor = &H4080FF
            q.PaintPicture entry.ExtractIcon, 48, 0
            Debug.Print q.Point(59, 0), q.Point(60, 0)
            """, setup: "images.ImageWidth = 24: images.ImageHeight = 24"))
        .Should().Equal("16711935", "4227327", "65280", "4227327", "16711935", "65280");

    // VB6 SP6, #9336: an icon's transparent part is its own, and white without UseMaskColor. Its colours stay, whatever MaskColor is.
    [AvaloniaTheory]
    [InlineData("images.MaskColor = &H4080FF", "65280")]
    [InlineData("images.UseMaskColor = False", "16777215")]
    public async Task An_icon_has_a_mask_of_its_own(string mask, string left)
    {
        (await Run($"""
            {mask}
            Set p = entry.ExtractIcon
            Set q = Form1.Pic
            q.BackColor = vbGreen
            q.Cls
            q.PaintPicture p, 0, 0
            Debug.Print p.Type, q.Point(0, 0), q.Point(1, 0)
            Form1.Images.ListImages(1).Draw q.hDC, 600, 0, 1
            Debug.Print q.Point(40, 0), q.Point(41, 0)
            """, TwoPixelIcon, "ico")).Should().Equal("3", left, "4227327", left, "4227327");
    }

    // VB6 SP6, #9133: 16 by 12 pixels, the two upper rows red and the rest black. The icon has two red ones and a third in dark red.
    [AvaloniaFact]
    public async Task The_icon_of_a_list_that_isnt_square_is_the_picture_stretched_to_a_square()
    {
        var picture = PictureWriter.FromPixels(new PixelSize(16, 12), (_, y) => y < 2 ? 0xff0000 : y == 11 ? 0x0000ff : 0);
        var rows = await Run("""
            images.UseMaskColor = False
            Set p = entry.ExtractIcon
            Debug.Print p.Width, p.Height
            Set q = Form1.Pic
            q.BackColor = vbGreen
            q.Cls
            q.PaintPicture p, 0, 0
            Dim i
            For Each i In Array(0, 1, 2, 3, 14, 15, 16)
                Debug.Print q.Point(0, i)
            Next
            """, picture, setup: "images.ImageWidth = 16: images.ImageHeight = 12");

        rows[..4].Should().Equal("423", "423", "255", "255");
        // The rule for the third row is reasoned from "dark red", and any weight between is one.
        int.Parse(rows[4], CultureInfo.InvariantCulture).Should().BeInRange(1, 254);
        rows[5].Should().Be("0");
        int.Parse(rows[6], CultureInfo.InvariantCulture).Should().BeGreaterThan(0x10000);
        rows[7..].Should().Equal("16711680", "65280");
    }

    [AvaloniaTheory]
    [InlineData(12, 16, 318)]
    [InlineData(40, 8, 1058)]
    public async Task The_icon_is_as_wide_as_the_list(int width, int height, int himetric) =>
        (await Run("Set p = entry.ExtractIcon: Debug.Print p.Width, p.Height", setup: $"images.ImageWidth = {width}: images.ImageHeight = {height}"))
        .Should().Equal(himetric.ToString(CultureInfo.InvariantCulture), himetric.ToString(CultureInfo.InvariantCulture));

    [AvaloniaFact]
    public async Task A_bound_ListView_keeps_its_icon_number_and_draws_the_same_pixels()
    {
        using var files = new PictureFiles(Bitmap(16, 16));
        var (_, canvas, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        var list = (VBListView)ContainerRuntimeHarness.Child(canvas, "List1");
        var run = (string code) => ContainerRuntimeHarness.Run(context, environment, code);
        await run($"""
            Images.ListImages.Add , , LoadPicture({files.Source})
            Images.MaskColor = vbMagenta
            Set List1.Icons = Images
            List1.ListItems.Add , , "Item", 1
            """);
        list.Measure(new Size(200, 120));
        list.Arrange(new Rect(0, 0, 200, 120));
        var bounds = list.GetItemIconBounds(0);
        using var before = Render(list);
        before.GetPixel((int)bounds.Right - 1, (int)bounds.Y).Should().Be(new SKColor(255, 128, 64));

        Printed(await run("""
            Set p = Images.ListImages(1).ExtractIcon
            Debug.Print List1.ListItems(1).Icon
            """)).Should().Equal("1");

        using var after = Render(list);
        after.Pixels.Should().Equal(before.Pixels);
    }

    [AvaloniaFact]
    public async Task Skia_renders_an_extracted_icons_mask_over_the_picture_box_ground()
    {
        using var files = new PictureFiles(Bitmap(16, 16));
        var (canvas, window, context, environment) = ContainerRuntimeHarness.Laid(Form);
        try
        {
            await ContainerRuntimeHarness.Run(context, environment, $"""
                Images.ListImages.Add , , LoadPicture({files.Source})
                Images.MaskColor = vbMagenta
                Pic.BackColor = vbGreen
                Pic.Cls
                Pic.PaintPicture Images.ListImages(1).ExtractIcon, 0, 0
                """);
            Dispatcher.UIThread.RunJobs();
            using var picture = Render(ContainerRuntimeHarness.Child(canvas, "Pic"));
            picture.GetPixel(0, 0).Should().Be(SKColors.Lime);
            picture.GetPixel(15, 0).Should().Be(new SKColor(255, 128, 64));
        }
        finally
        {
            window.Close();
        }
    }

    private static SKBitmap Render(Control control)
    {
        using var frame = new RenderTargetBitmap(new PixelSize(200, 120));
        frame.Render(control);
        using var png = new MemoryStream();
        frame.Save(png, PngBitmapEncoderOptions.Default);
        return SKBitmap.Decode(png.ToArray());
    }

    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(16)]
    [InlineData(256)]
    public async Task The_smallest_and_largest_directory_sizes_save_and_load(int size)
    {
        using var files = new PictureFiles(Bitmap(size, size));
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        var output = await ContainerRuntimeHarness.Run(context, environment, $"""
            Images.ListImages.Add , , LoadPicture({files.Source})
            Pic.Picture = Images.ListImages(1).ExtractIcon
            SavePicture Pic.Picture, {files.Saved}
            Set p = LoadPicture({files.Saved})
            Debug.Print p.Type
            """);

        Printed(output).Should().Equal("3");
        File.ReadAllBytes(files.SavedPath).AsSpan(6, 2).ToArray().Should().Equal((byte)size, (byte)size);
    }

    // #9133's ICO layout check, independent of the unmeasured pixel layout of extraction from a non-square list.
    [AvaloniaFact]
    public async Task A_three_by_two_ICO_writes_both_bottom_up_rows_and_the_padded_AND_mask()
    {
        var pixels = new uint[,] { { 0xffff8040, 0, 0xffffffff }, { 0, 0xff0000ff, 0 } };
        var icon = PanelPicture.FromIconPixels(new PixelSize(3, 2), (x, y) => unchecked((int)pixels[y, x]));
        using var files = new PictureFiles([]);
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        context.AllocVariable(environment, "p", new Vb6Value(icon));
        await ContainerRuntimeHarness.Run(context, environment, $"SavePicture p, {files.Saved}");

        var actual = File.ReadAllBytes(files.SavedPath);
        actual.Should().Equal(Convert.FromHexString("""
            000001000100 0302000001002000 48000000 16000000
            28000000 03000000 04000000 01002000 00000000 18000000
            00000000 00000000 00000000 00000000
            00000000 FF0000FF 00000000
            4080FFFF 00000000 FFFFFFFF
            A0000000 40000000
            """.ReplaceLineEndings("").Replace(" ", "")));
        PanelPicture.FromFile(actual, loadPicture: true).PixelSize.Should().Be(new PixelSize(3, 2));
    }

    [AvaloniaFact]
    public async Task A_saved_picture_over_the_decode_limit_refuses_even_in_a_small_list()
    {
        var file = Bitmap(16, 16);
        BitConverter.GetBytes(60000).CopyTo(file, 18);
        BitConverter.GetBytes(60000).CopyTo(file, 22);
        byte[] record = [.. BitConverter.GetBytes(file.Length + 24), .. PanelPicture.PersistenceClsid,
            .. BitConverter.GetBytes(PanelPicture.PersistenceTag), .. BitConverter.GetBytes(file.Length), .. file];
        var (_, canvas, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        var list = (VBImageList)ContainerRuntimeHarness.Child(canvas, "Images");
        list.ImageWidth = list.ImageHeight = 16;
        list.Images.Load(new ImageListPicture(record, "", ""));

        var extract = () => ContainerRuntimeHarness.Run(context, environment, "Set p = Images.ListImages(1).ExtractIcon");
        await extract.Should().ThrowAsync<NotImplementedException>().WithMessage("*ExtractIcon*#5461*");
    }

    [AvaloniaTheory]
    [InlineData(257, 257, "*ExtractIcon of a picture larger than 256 pixels*")]
    public async Task Unsupported_sizes_refuse_by_name(int width, int height, string message)
    {
        var extract = () => Run("Set p = entry.ExtractIcon", setup: $"images.ImageWidth = {width}: images.ImageHeight = {height}");
        await extract.Should().ThrowAsync<NotImplementedException>().WithMessage(message);
    }

    [AvaloniaFact]
    public async Task Extraction_on_a_host_without_Skia_gives_the_LoadPicture_refusal()
    {
        using var files = new PictureFiles(Bitmap(16, 16));
        var (_, _, context, environment) = ContainerRuntimeHarness.Spawn(Form);
        await ContainerRuntimeHarness.Run(context, environment, $"Images.ListImages.Add , , LoadPicture({files.Source})");
        var previous = PanelPicture.SkiaMissing;
        PanelPicture.SkiaMissing = true;
        try
        {
            var extract = () => ContainerRuntimeHarness.Run(context, environment, "Set p = Images.ListImages(1).ExtractIcon");
            await extract.Should().ThrowAsync<NotImplementedException>().WithMessage("*SkiaSharp didn't load*#8123*");
        }
        finally
        {
            PanelPicture.SkiaMissing = previous;
        }
    }

    private sealed class PictureFiles : IDisposable
    {
        private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("hexide-extract-icon-");
        internal string Source { get; }
        internal string SavedPath => Path.Combine(folder.FullName, "saved.ico");
        internal string Saved => LoadPictureFileTests.Literal(SavedPath);
        internal PictureFiles(byte[] file, string extension = "bmp")
        {
            var path = Path.Combine(folder.FullName, "source." + extension);
            File.WriteAllBytes(path, file);
            Source = LoadPictureFileTests.Literal(path);
        }

        public void Dispose() => folder.Delete(recursive: true);
    }
}
