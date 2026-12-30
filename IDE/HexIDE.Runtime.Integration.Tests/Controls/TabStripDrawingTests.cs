using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.IDE;
using HexIDE.Integration.Tests;
using HexIDE.Integration.Tests.Views;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using HexIDE.Runtime;
using HexIDE.Runtime.Interpreter;
using HexIDE.Runtime.Serialization;
using HexIDE.Runtime.BuiltinControls;

namespace HexIDE.Runtime.Integration.Tests.Controls;

public class TabStripDrawingTests
{
    [AvaloniaTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Selection_changes_the_drawn_relief_even_when_disabled(int style)
    {
        var strip = Strip(style);
        var first = Draw(strip);
        first.Should().Contain(b => b != 0, "the strip must paint a visible row");
        strip.Model.Select(strip.Model.Tabs[1]);
        var second = Draw(strip);
        second.Should().NotEqual(first);
        strip.IsEnabled = false;
        Draw(strip).Should().Equal(second, "VB6 draws disabled tabs exactly like enabled tabs");
    }

    [AvaloniaFact]
    public void Tabs_buttons_and_flat_buttons_have_distinct_appearances()
    {
        var strip = Strip(0);
        var tabs = Draw(strip);
        strip.Values["Style"] = new Vb6Value(1L);
        var buttons = Draw(strip);
        strip.Values["Style"] = new Vb6Value(2L);
        var flat = Draw(strip);
        tabs.Should().NotEqual(buttons);
        flat.Should().NotEqual(buttons);
        flat.Should().NotEqual(tabs);
    }

    [AvaloniaFact]
    public void Mnemonic_is_underlined_and_not_drawn_as_an_ampersand()
    {
        var strip = Strip(0);
        strip.Model.Tabs[0].Caption = "Alpha";
        var plain = Draw(strip);
        strip.Model.Tabs[0].Caption = "&Alpha";
        var mnemonic = Draw(strip);
        mnemonic.Should().NotEqual(plain);
        // An underline changes only a thin horizontal band, not the whole caption.
        var changedRows = Enumerable.Range(0, 80).Where(y =>
            !plain.Skip(y * 240 * 4).Take(240 * 4).SequenceEqual(mnemonic.Skip(y * 240 * 4).Take(240 * 4))).ToArray();
        changedRows.Length.Should().BeInRange(1, 2);
    }

    [AvaloniaFact]
    public void Separators_are_drawn_between_flat_buttons()
    {
        var strip = Strip(2);
        var plain = Draw(strip);
        strip.Values["Separators"] = new Vb6Value(true);
        Draw(strip).Should().NotEqual(plain);
    }

    [AvaloniaTheory]
    [InlineData("TabStyle")]
    [InlineData("Placement")]
    [InlineData("MultiRow")]
    [InlineData("TabWidthStyle")]
    [InlineData("TabFixedWidth")]
    [InlineData("TabFixedHeight")]
    public void Unsupported_drawing_reports_not_implemented_on_the_form_queue(string property)
    {
        var window = TabStripForm.Open();
        Exception? fault = null;
        void Faulted(VBWindowContext context, Exception error)
        {
            if (ReferenceEquals(context, ((IFormView)window).Context))
                fault = error;
        }
        VBWindowContext.Faulted += Faulted;
        try
        {
            var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
            strip.Values[property] = property == "MultiRow" ? new Vb6Value(true)
                : property.StartsWith("TabFixed", StringComparison.Ordinal) ? new Vb6Value(100) : new Vb6Value(1L);
            Draw(strip);
            Dispatcher.UIThread.RunJobs();
            fault.Should().BeOfType<NotImplementedException>().Which.Message.Should().Contain("drawing");
        }
        finally
        {
            VBWindowContext.Faulted -= Faulted;
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(240)]
    [InlineData(5)]
    [InlineData(0)]
    public void Overflow_paints_without_faulting_the_form_even_on_a_very_narrow_strip(int width)
    {
        var window = TabStripForm.Open();
        Exception? fault = null;
        void Faulted(VBWindowContext context, Exception error)
        {
            if (ReferenceEquals(context, ((IFormView)window).Context))
                fault = error;
        }
        VBWindowContext.Faulted += Faulted;
        try
        {
            var strip = window.GetVisualDescendants().OfType<VBTabStrip>().Single();
            strip.Width = width;
            for (var i = 0; i < 12; i++)
                strip.Model.Add(caption: "Another tab");
            Dispatcher.UIThread.RunJobs();
            var pixels = Draw(strip);
            Dispatcher.UIThread.RunJobs();
            fault.Should().BeNull();
            // #9282: the rightmost 34 pixels hold two 17-pixel buttons at y = 1.
            if (width == 240)
                pixels.Skip((9 * 240 + 206) * 4).Take(34 * 4).Should().Contain(b => b == 0);
        }
        finally
        {
            VBWindowContext.Faulted -= Faulted;
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task The_saved_picture_is_painted_on_the_tab()
    {
        var path = Path.Join(RepoTree.Root(), "corpus", "inbox-controls", "saved", "tabstrip", "Form1.frm");
        var source = Vb6TextFile.ReadAllText(path).ReplaceLineEndings("\n");
        // Use the measured file's pictures on its supported top row.
        foreach (var property in new[] { "TabWidthStyle", "MultiRow", "Placement", "TabFixedWidth", "TabFixedHeight", "TabStyle" })
            source = string.Join("\n", source.Split('\n').Where(line => !line.TrimStart().StartsWith(property + " ", StringComparison.Ordinal)));
        var blobs = FrxDeserializer.Read(File.ReadAllBytes(Path.ChangeExtension(path, ".frx")), source);
        var (root, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(source, blobs);
        var strip = (VBTabStrip)ContainerRuntimeHarness.Child(canvas, "TabStrip1");
        var window = new Window { Width = 640, Height = 480, Content = root };
        ContainerRuntimeHarness.MergeAppResources(window);
        try
        {
            window.Show();
            // Skia is enabled by TestApp. The first image in the measured save is red.
            bool HasRed()
            {
                Dispatcher.UIThread.RunJobs();
                using var frame = window.CaptureRenderedFrame();
                frame.Should().NotBeNull();
                var pixels = Pixels(frame!);
                var red = frame!.Format == Avalonia.Platform.PixelFormat.Rgba8888 ? 0 : 2;
                var at = strip.TranslatePoint(default, window)!.Value;
                for (var y = (int)at.Y; y < at.Y + 25; y++)
                    for (var x = (int)at.X; x < at.X + 55; x++)
                    {
                        var pixel = (y * frame!.PixelSize.Width + x) * 4;
                        if (pixels[pixel + red] > 200 && pixels[pixel + 1] < 40 && pixels[pixel + 2 - red] < 40)
                            return true;
                    }
                return false;
            }
            HasRed().Should().BeTrue();
            await ContainerRuntimeHarness.Run(ctx, env, "TabStrip1.Tabs(1).Image = 0");
            HasRed().Should().BeFalse();
            var list = (VBImageList)ContainerRuntimeHarness.Child(canvas, "ImageList1");
            var image = (ImageListImage)list.Images.Item(new Vb6Value(1)).Value!;
            Array.Clear(image.Image.Payload);
            await ContainerRuntimeHarness.Run(ctx, env, "TabStrip1.Tabs(1).Image = 1");
            HasRed().Should().BeFalse();
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task A_taller_saved_font_grows_the_headers_and_changes_the_caption_drawing()
    {
        const string form = """
            VERSION 5.00
            Begin VB.Form Form1
               ClientHeight = 1800
               ClientWidth = 4000
               Begin MSComctlLib.TabStrip TabStrip1
                  Width = 3600
                  Height = 1200
            @Font
               End
            End
            Attribute VB_Name = "Form1"
            """;
        const string font = """
                  BeginProperty Font
                     Name = "Arial"
                     Size = 24
                     Weight = 700
                     Italic = -1
                  EndProperty
            """;
        var withFont = await ReadAndDraw(form.Replace("@Font", font));
        var plain = await ReadAndDraw(form.Replace("@Font", ""));
        withFont.Height.Should().BeGreaterThan(plain.Height);
        withFont.Pixels.Should().NotEqual(plain.Pixels);

        static async Task<(float Height, byte[] Pixels)> ReadAndDraw(string source)
        {
            var (_, canvas, ctx, env) = ContainerRuntimeHarness.Spawn(source.ReplaceLineEndings("\r\n"));
            var strip = (VBTabStrip)ContainerRuntimeHarness.Child(canvas, "TabStrip1");
            strip.Measure(new Size(240, 80));
            strip.Arrange(new Rect(0, 0, 240, 80));
            var values = await ContainerRuntimeHarness.Run(ctx, env, """
                TabStrip1.Tabs(1).Caption = "Wide"
                Debug.Print TabStrip1.Tabs(1).Height
                """);
            return (values.Single().Value.Should().BeOfType<float>().Which, Draw(strip));
        }
    }

    [AvaloniaFact]
    public void Model_mutations_repaint_a_shown_strip()
    {
        var strip = Strip(0);
        var window = new Window { Width = 240, Height = 80, Content = strip };
        try
        {
            window.Show();
            byte[] Capture()
            {
                Dispatcher.UIThread.RunJobs();
                using var frame = window.CaptureRenderedFrame();
                frame.Should().NotBeNull();
                return Pixels(frame!);
            }
            var previous = Capture();
            void Changed(Action mutate)
            {
                mutate();
                var next = Capture();
                next.Should().NotEqual(previous);
                previous = next;
            }
            Changed(() => strip.Model.Select(strip.Model.Tabs[1]));
            Changed(() => strip.Model.Tabs[1].Caption = "Changed");
            Changed(() => strip.Model.Add(caption: "Gamma"));
            Changed(() => strip.Model.Remove(new Vb6Value(3)));
            Changed(() => strip.Model.Clear());
        }
        finally { window.Close(); }
    }

    private static VBTabStrip Strip(int style)
    {
        var strip = new VBTabStrip { Width = 240, Height = 80 };
        strip.Model.Tabs[0].Caption = "&Alpha";
        strip.Model.Add(caption: "&Beta");
        strip.Values["Style"] = new Vb6Value((long)style);
        strip.Measure(new Size(240, 80));
        strip.Arrange(new Rect(0, 0, 240, 80));
        return strip;
    }

    private static byte[] Draw(VBTabStrip strip)
    {
        var group = new DrawingGroup();
        using (var context = group.Open())
            strip.Render(context);
        using var bitmap = new RenderTargetBitmap(new PixelSize(240, 80));
        using (var context = bitmap.CreateDrawingContext())
            group.Draw(context);
        return Pixels(bitmap);
    }

    private static byte[] Pixels(Bitmap bitmap)
    {
        var size = bitmap.PixelSize;
        var pixels = new byte[size.Width * size.Height * 4];
        var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { bitmap.CopyPixels(new PixelRect(default, size), pin.AddrOfPinnedObject(), pixels.Length, size.Width * 4); }
        finally { pin.Free(); }
        return pixels;
    }
}
