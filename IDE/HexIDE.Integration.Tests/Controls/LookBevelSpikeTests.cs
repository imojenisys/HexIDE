using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using HexIDE.Automation;
using HexIDE.Integration.Tests.Automation;

namespace HexIDE.Integration.Tests.Controls;

/// <summary>
/// Spike for #7491's tasks.md 1.2: a button under Classic.Avalonia's own theme, rendered for real under Skia with the
/// window at 100%, 125% and 150% scaling. Does every pixel of the button keep one of the colours it has at 100%, or do
/// its one-pixel bevels blend at fractional scales? Scratch only: not for merging.
/// </summary>
public class LookBevelSpikeTests
{
    private static async Task<HashSet<uint>> ButtonColours(double scaling, double left, double top)
    {
        var window = new Window { Width = 200, Height = 120, Background = Brushes.White };
        // The look goes in before the content attaches (design §4).
        window.Styles.Add(new Classic.Avalonia.Theme.ClassicTheme());
        var button = new Button { Width = 75, Height = 23, Content = "" };
        Canvas.SetLeft(button, left);
        Canvas.SetTop(button, top);
        window.Content = new Canvas { Children = { button } };
        window.Show();
        window.SetRenderScaling(scaling);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        try
        {
            using var snapshot = await SnapshotComposerTests.Drawn(SnapshotComposer.ComposeAsync(window,
                new PixelRect(0, 0, (int)(200 * scaling), (int)(120 * scaling)), [], scaling));
            using var bitmap = SnapshotComposerTests.Readable(snapshot.Image);
            var stride = bitmap.PixelSize.Width * 4;
            var pixels = new byte[stride * bitmap.PixelSize.Height];
            var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try { bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), pin.AddrOfPinnedObject(), pixels.Length, stride); }
            finally { pin.Free(); }

            // The button's box in device pixels, one pixel wider each side so a blended edge outside it counts too.
            var bounds = button.Bounds;
            var colours = new HashSet<uint>();
            for (var y = (int)(bounds.Top * scaling) - 1; y <= (int)(bounds.Bottom * scaling) + 1; y++)
                for (var x = (int)(bounds.Left * scaling) - 1; x <= (int)(bounds.Right * scaling) + 1; x++)
                {
                    var i = y * stride + x * 4;
                    colours.Add((uint)(pixels[i] << 16 | pixels[i + 1] << 8 | pixels[i + 2]));
                }
            return colours;
        }
        finally { window.Close(); }
    }

    /// <summary>The check's own teeth: an unsnapped one-pixel border at 150% must show blended colours.</summary>
    [AvaloniaFact]
    public async Task An_unsnapped_border_blends_at_150_percent()
    {
        static async Task<HashSet<uint>> Colours(double scaling)
        {
            var window = new Window { Width = 200, Height = 120, Background = Brushes.White, UseLayoutRounding = false };
            var border = new Border { Width = 75, Height = 23, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1), Background = Brushes.Silver, UseLayoutRounding = false };
            Canvas.SetLeft(border, 10.4);
            Canvas.SetTop(border, 10);
            window.Content = new Canvas { Children = { border }, UseLayoutRounding = false };
            window.Show();
            window.SetRenderScaling(scaling);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            try
            {
                using var snapshot = await SnapshotComposerTests.Drawn(SnapshotComposer.ComposeAsync(window,
                    new PixelRect(0, 0, (int)(200 * scaling), (int)(120 * scaling)), [], scaling));
                using var bitmap = SnapshotComposerTests.Readable(snapshot.Image);
                var stride = bitmap.PixelSize.Width * 4;
                var pixels = new byte[stride * bitmap.PixelSize.Height];
                var pin = GCHandle.Alloc(pixels, GCHandleType.Pinned);
                try { bitmap.CopyPixels(new PixelRect(bitmap.PixelSize), pin.AddrOfPinnedObject(), pixels.Length, stride); }
                finally { pin.Free(); }
                var set = new HashSet<uint>();
                for (var y = 0; y < bitmap.PixelSize.Height; y++)
                    for (var x = 0; x < bitmap.PixelSize.Width; x++)
                    {
                        var i = y * stride + x * 4;
                        set.Add((uint)(pixels[i] << 16 | pixels[i + 1] << 8 | pixels[i + 2]));
                    }
                return set;
            }
            finally { window.Close(); }
        }
        var flat = await Colours(1.0);
        var scaled = await Colours(1.5);
        scaled.Except(flat).Should().NotBeEmpty($"100%: {Hex(flat)} | 150%: {Hex(scaled)}");
    }

    private static string Hex(IEnumerable<uint> colours) => string.Join(" ", colours.OrderBy(c => c).Select(c => c.ToString("X6")));

    [AvaloniaTheory]
    [InlineData(1.25, 10.0)]
    [InlineData(1.5, 10.0)]
    [InlineData(1.25, 10.4)]
    [InlineData(1.5, 10.4)]
    public async Task A_classic_button_keeps_its_100_percent_colours(double scaling, double left)
    {
        var palette = await ButtonColours(1.0, 10, 10);
        var scaled = await ButtonColours(scaling, left, 10);
        var blended = scaled.Except(palette).ToList();
        // Measured 2026-12-21: at 100% the button's box holds exactly four colours, the Classic bevel's
        // FFFFFF, 808080 and 404040 and the face D4D0C8, so the theme really drew.
        palette.Should().HaveCount(4);
        blended.Should().BeEmpty($"at 100% the button has {palette.Count} colours ({Hex(palette)}); at {scaling:P0} it has {scaled.Count} ({Hex(scaled)})");
    }
}
