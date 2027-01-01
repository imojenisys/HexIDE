using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Controls;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Themes;
using HexIDE.Tools;

namespace HexIDE.Integration.Tests.Controls;

public class PropertyColorPaletteTests
{
    [AvaloniaTheory]
    [InlineData("Classic")]
    [InlineData("HighContrastLight")]
    [InlineData("HighContrastDark")]
    public void Property_palette_shows_all_swatches_in_eight_columns(string pack) =>
        WithPropertyColorTabs(pack, tabs =>
        {
            var list = tabs.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "PART_PaletteListBox");
            CheckPalette(list, columns: 8, classicWidth: pack == "Classic" ? 142 : null);
            if (pack == "Classic")
                list.Bounds.Height.Should().Be(142);
        });

    [AvaloniaTheory]
    [InlineData("Classic")]
    [InlineData("HighContrastLight")]
    [InlineData("HighContrastDark")]
    public void System_colours_can_be_read_and_scrolled_to_the_last_item(string pack) =>
        WithPropertyColorTabs(pack, tabs =>
        {
            tabs.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
            var list = tabs.GetVisualDescendants().OfType<ListBox>().Single(box => box.Name == "PART_SystemColorsListBox");
            list.ItemCount.Should().Be(25);
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().Single();
            for (var index = 0; index < list.ItemCount; index++)
            {
                list.ScrollIntoView(index);
                Dispatcher.UIThread.RunJobs();
                var item = list.ContainerFromIndex(index).Should().BeOfType<ListBoxItem>().Subject;
                var text = item.GetVisualDescendants().OfType<TextBlock>().Single();
                var origin = text.TranslatePoint(default, list)!.Value;
                var lineWidth = text.TextLayout.TextLines.Max(line => line.Width);
                lineWidth.Should().BeLessThanOrEqualTo(text.Bounds.Width, text.Text);
                (origin.X + text.Bounds.Width).Should().BeLessThanOrEqualTo(list.Bounds.Width, text.Text);
            }

            scroll.Offset.Y.Should().BeGreaterThan(0);
            var last = list.ContainerFromIndex(list.ItemCount - 1)!;
            var bottom = last.TranslatePoint(new Point(0, last.Bounds.Height), list)!.Value.Y;
            bottom.Should().BeLessThanOrEqualTo(list.Bounds.Height);
        });

    private static void WithPropertyColorTabs(string pack, System.Action<TabControl> check)
    {
        var editor = new PropertyColorBox();
        var window = new Window { Content = editor, Width = 500, Height = 300 };
        if (pack == "HighContrastDark")
            window.SetRenderScaling(1.5);
        var app = new App();
        app.LoadMarkup();
        var resources = app.Resources;
        app.Resources = new ResourceDictionary();
        window.Resources.MergedDictionaries.Add(resources);
        editor.Theme = (ControlTheme)window.FindResource(typeof(PropertyColorBox))!;
        window.Resources["Str.Tool.Properties.ColorPalette"] = "Palette";
        window.Resources["Str.Tool.Properties.ColorSystem"] = "System";
        var service = new ThemeService();
        Flyout? flyout = null;
        try
        {
            service.Apply(pack);
            window.Show();
            window.UpdateLayout();
            var button = editor.GetVisualDescendants().OfType<Button>().Single();
            flyout = (Flyout)button.Flyout!;
            flyout.ShowAt(button);
            Dispatcher.UIThread.RunJobs();
            check((TabControl)flyout.Content!);
        }
        finally
        {
            flyout?.Hide();
            window.Close();
            service.Apply("Classic");
        }
    }

    [AvaloniaTheory]
    [InlineData("Classic")]
    [InlineData("HighContrastLight")]
    [InlineData("HighContrastDark")]
    public void Color_palette_tool_shows_all_swatches_in_sixteen_columns(string pack)
    {
        var view = new ColorPaletteToolView
        {
            DataContext = new ColorPaletteToolViewModel(Substitute.For<IDocumentDockService>(), Substitute.For<ILocalizationService>()),
        };
        var window = new Window { Content = view, Width = 650, Height = 300 };
        var service = new ThemeService();
        try
        {
            service.Apply(pack);
            window.Show();
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            CheckPalette(list, columns: 16, classicWidth: pack == "Classic" ? 278 : null);
        }
        finally
        {
            window.Close();
            service.Apply("Classic");
        }
    }

    private static void CheckPalette(ListBox list, int columns, double? classicWidth)
    {
        list.ItemCount.Should().Be(64);
        var cells = new Rect[list.ItemCount];
        for (var index = 0; index < cells.Length; index++)
        {
            var item = list.ContainerFromIndex(index).Should().BeOfType<ListBoxItem>().Subject;
            var swatch = item.GetVisualDescendants().OfType<Border>().Single(border => border.Width == 16);
            var origin = swatch.TranslatePoint(default, list)!.Value;
            cells[index] = new Rect(origin, swatch.Bounds.Size);
        }

        var presenter = list.GetVisualDescendants().OfType<ScrollContentPresenter>().Single();
        var viewport = new Rect(presenter.TranslatePoint(default, list)!.Value, presenter.Bounds.Size);
        cells.Should().OnlyContain(cell => cell.Width == 16 && cell.Height == 16 && viewport.Contains(cell));
        var xs = cells.Select(cell => cell.X).Distinct().Order().ToArray();
        var ys = cells.Select(cell => cell.Y).Distinct().Order().ToArray();
        xs.Should().HaveCount(columns);
        ys.Should().HaveCount(cells.Length / columns);
        for (var index = 0; index < cells.Length; index++)
            cells[index].Position.Should().Be(new Point(xs[index % columns], ys[index / columns]));

        if (classicWidth is { } width)
        {
            list.Bounds.Width.Should().Be(width);
            xs.Should().Equal(Enumerable.Range(0, columns).Select(column => 2d + 17 * column));
            ys.Should().Equal(Enumerable.Range(0, cells.Length / columns).Select(row => 2d + 17 * row));
        }
    }
}
