using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;

namespace HexIDE.Integration.Tests.Views;

public class NewProjectLayoutTests
{
    internal static Window Open(FileBrowserViewModel? browser = null, IRecentProjectsService? recent = null,
        string language = "en", FlowDirection direction = FlowDirection.LeftToRight, double scaling = 1,
        Action<NewProjectViewModel>? configure = null)
    {
        var app = new App();
        app.LoadMarkup();
        var resources = app.Resources;
        app.Resources = new ResourceDictionary();
        var localization = Substitute.For<ILocalizationService>();
        var strings = PackStrings("HexIDE", language);
        var templates = PackStrings("HexIDE.Runtime", language);
        localization.GetString(Arg.Any<string>()).Returns(call =>
            templates.GetValueOrDefault(call.Arg<string>()) ?? strings.GetValueOrDefault(call.Arg<string>()) ?? call.Arg<string>());
        var view = new NewProjectView
        {
            DataContext = new NewProjectViewModel(Substitute.For<IWindowManager>(),
                recent ?? Substitute.For<IRecentProjectsService>(), Substitute.For<ISettingsService>(),
                new ProfileService(), localization, null, browser ?? new FileBrowserViewModel(localization)),
        };
        configure?.Invoke((NewProjectViewModel)view.DataContext);
        var window = new DialogWindow
        {
            Content = view, DataContext = view.DataContext, SizeToContent = SizeToContent.WidthAndHeight,
            FlowDirection = direction,
        };
        window.Resources.MergedDictionaries.Add(resources);
        foreach (var (key, value) in strings)
            window.Resources[key] = value;
        while (app.Styles.Count > 0)
        {
            var style = app.Styles[0];
            app.Styles.RemoveAt(0);
            window.Styles.Add(style);
        }
        window.Show();
        if (scaling != 1)
            window.SetRenderScaling(scaling);
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static Dictionary<string, string> PackStrings(string assembly, string language)
    {
        var strings = new Dictionary<string, string>();
        var neutral = language is "en-GB" or "es-MX" or "fr-CA" or "pt-BR" ? language[..2] : language;
        foreach (var id in new[] { "en", neutral, language }.Distinct())
        {
            var uri = new Uri($"avares://{assembly}/Localization/Packs/{id}.json");
            if (!AssetLoader.Exists(uri)) continue;
            using var pack = AssetLoader.Open(uri);
            foreach (var (key, value) in System.Text.Json.JsonSerializer.Deserialize(pack,
                LocalizationJsonContext.Default.LanguagePackRecord)!.Strings!)
                strings[key] = value;
        }
        return strings;
    }

    public static IEnumerable<object[]> TemplatePacks() => LanguageManifest.Packs
        .Select(pack => (pack.Id, Direction: pack.Direction == "rtl" ? FlowDirection.RightToLeft : FlowDirection.LeftToRight))
        .Concat(new[] { "en-GB", "es-MX", "fr-CA", "pt-BR" }.Select(id => (Id: id, Direction: FlowDirection.LeftToRight)))
        .SelectMany(pack => new[] { 1.0, 1.5 }.Select(scaling => new object[] { pack.Id, pack.Direction, scaling }));

    [AvaloniaTheory]
    [MemberData(nameof(TemplatePacks))]
    public void Localized_tiles_show_two_complete_rows_without_breaking_words(string pack, FlowDirection direction, double scaling)
    {
        var window = Open(language: pack, direction: direction, scaling: scaling);
        try
        {
            window.RenderScaling.Should().Be(scaling);
            var list = window.GetVisualDescendants().OfType<ListBox>().First();
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().Single();
            var items = Enumerable.Range(0, list.ItemCount).Select(i => list.ContainerFromIndex(i)!).ToArray();
            items.Select(item => item.Bounds.Y).Distinct().Should().HaveCount(2,
                "the template viewport is {0} in a {1} client at {2} scaling", scroll.Viewport, window.ClientSize, window.RenderScaling);
            scroll.Extent.Height.Should().BeLessThanOrEqualTo(scroll.Viewport.Height);
            foreach (var item in items)
            {
                var label = item.GetVisualDescendants().OfType<TextBlock>().Single();
                label.TextWrapping.Should().Be(TextWrapping.WrapWithOverflow);
                label.TextLayout.Width.Should().BeLessThanOrEqualTo(label.Bounds.Width);
                label.TextLayout.Height.Should().BeLessThanOrEqualTo(label.Bounds.Height);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Automation_reads_the_localized_template_caption()
    {
        var window = Open(language: "de");
        try
        {
            var item = window.GetVisualDescendants().OfType<ListBox>().First().ContainerFromIndex(0)!;
            var template = (ProjectTemplateViewModel)item.DataContext!;
            template.DisplayName.Should().NotBe(template.Name);
            ControlAutomationPeer.CreatePeerForElement(item)!.GetName().Should().Be(template.DisplayName);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Additional_templates_leave_a_partial_third_row_and_scroll()
    {
        var window = Open(configure: vm =>
        {
            foreach (var template in vm.Templates.ToArray())
                vm.Templates.Add(new ProjectTemplateViewModel(template.Template));
        });
        try
        {
            var list = window.GetVisualDescendants().OfType<ListBox>().First();
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().Single();
            var firstOfThirdRow = list.ContainerFromIndex(8)!;
            firstOfThirdRow.Bounds.Y.Should().BeLessThan(scroll.Viewport.Height);
            firstOfThirdRow.Bounds.Bottom.Should().BeGreaterThan(scroll.Viewport.Height);
            scroll.Extent.Height.Should().BeGreaterThan(scroll.Viewport.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ClickingExistingListsProjects()
    {
        var directory = Directory.CreateTempSubdirectory("hexide-new-project-");
        try
        {
            directory.CreateSubdirectory("subfolder");
            File.WriteAllText(Path.Combine(directory.FullName, "a.vbp"), "");
            var browser = new FileBrowserViewModel(Substitute.For<ILocalizationService>(), directory.FullName);
            browser.OfferProjects(["*.vbp"]);
            var window = Open(browser);
            try
            {
                var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
                tabs.SelectedIndex.Should().Be(0);
                browser.Entries.Should().BeEmpty();

                var existing = (TabItem)tabs.Items[1]!;
                var point = existing.TranslatePoint(new Rect(existing.Bounds.Size).Center, window)!.Value;
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                tabs.SelectedIndex.Should().Be(1);
                var list = window.GetVisualDescendants().OfType<ListBox>().Single(control => control.IsEffectivelyVisible);
                list.Items.Cast<FileSystemEntryViewModel>().Select(entry => entry.Name).Should().Equal("subfolder", "a.vbp");
            }
            finally { window.Close(); }
        }
        finally { directory.Delete(recursive: true); }
    }

    [AvaloniaFact]
    public void Default_dialog_wraps_all_templates_with_only_vertical_overflow()
    {
        var window = Open();
        try
        {
            var list = window.GetVisualDescendants().OfType<ListBox>().First();
            list.ItemCount.Should().Be(8);
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().Single();
            scroll.Extent.Width.Should().BeLessThanOrEqualTo(scroll.Viewport.Width);
            list.GetVisualDescendants().OfType<ScrollBar>()
                .Where(bar => bar.Orientation == Avalonia.Layout.Orientation.Horizontal)
                .Should().OnlyContain(bar => !bar.IsVisible);
            var items = Enumerable.Range(0, list.ItemCount).Select(i => list.ContainerFromIndex(i)!).ToArray();
            items.Select(item => item.Bounds.Y).Distinct().Should().HaveCountGreaterThan(1);
            foreach (var item in items)
            {
                item.Bounds.Left.Should().BeGreaterThanOrEqualTo(0);
                item.Bounds.Right.Should().BeLessThanOrEqualTo(scroll.Viewport.Width);
                item.Bounds.Bottom.Should().BeLessThanOrEqualTo(scroll.Extent.Height);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Keyboard_can_reach_each_template_without_horizontal_scrolling()
    {
        var window = Open();
        try
        {
            var list = window.GetVisualDescendants().OfType<ListBox>().First();
            var scroll = list.GetVisualDescendants().OfType<ScrollViewer>().Single();
            list.ContainerFromIndex(0)!.Focus();
            for (var i = 0; i < list.ItemCount; i++)
            {
                if (i > 0)
                {
                    window.KeyPress(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                    window.KeyRelease(Key.Right, RawInputModifiers.None, PhysicalKey.ArrowRight, null);
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                }
                list.SelectedIndex.Should().Be(i);
                var item = list.ContainerFromIndex(i)!;
                var presenter = scroll.GetVisualDescendants().OfType<ScrollContentPresenter>().Single();
                var origin = item.TranslatePoint(default, presenter)!.Value;
                origin.X.Should().BeGreaterThanOrEqualTo(0);
                (origin.X + item.Bounds.Width).Should().BeLessThanOrEqualTo(presenter.Bounds.Width);
                origin.Y.Should().BeGreaterThanOrEqualTo(0);
                (origin.Y + item.Bounds.Height).Should().BeLessThanOrEqualTo(presenter.Bounds.Height);
                scroll.Offset.X.Should().Be(0);
            }
        }
        finally { window.Close(); }
    }
}
