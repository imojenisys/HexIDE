using Avalonia.Headless.XUnit;
using HexIDE.Forms.ViewModels.Options;
using HexIDE.IDE;
using HexIDE.Profiles;
using HexIDE.Tests.Infrastructure;
using HexIDE.Themes;

namespace HexIDE.Tests.ViewModels.Options;

public class ThemePageViewModelTests
{
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();
    private readonly IThemeService _theme = Substitute.For<IThemeService>();

    public ThemePageViewModelTests()
    {
        _settings.ActiveTheme.Returns("Classic");
        _theme.AvailableThemes.Returns(["Classic", "Dark", "Abyss"]);
    }

    private ThemePageViewModel CreateSut() => new(_settings, _theme);

    [Fact]
    public void Load_PullsActiveThemeWithoutApplying()
    {
        var sut = CreateSut();

        sut.SelectedTheme.Should().Be("Classic");
        _theme.DidNotReceive().Apply(Arg.Any<string>());
    }

    [Fact]
    public void ChangingTheme_AppliesLive()
    {
        var sut = CreateSut();

        sut.SelectedTheme = "Dark";

        _theme.Received(1).Apply("Dark");
    }

    [Fact]
    public void Save_WritesSelectedThemeToSettings()
    {
        var sut = CreateSut();
        sut.SelectedTheme = "Abyss";

        sut.SaveToSettings();

        _settings.Received().ActiveTheme = "Abyss";
    }

    [Fact]
    public void AvailableThemes_ComeFromService()
    {
        CreateSut().AvailableThemes.Should().Equal("Classic", "Dark", "Abyss");
    }

    [Fact]
    public void RestoreDefaults_SetsDefaultThemeAndAppliesLive()
    {
        var sut = CreateSut();
        sut.SelectedTheme = "Dark";

        sut.RestoreDefaults();

        sut.SelectedTheme.Should().Be(SettingsDefaults.ActiveTheme);
        _theme.Received().Apply(SettingsDefaults.ActiveTheme);
    }

    [Fact]
    public void Title_IsTheme()
    {
        CreateSut().Title.Should().Be("Theme");
    }

    [AvaloniaTheory]
    [InlineData("Custom", false)]
    [InlineData("Dark", true)]
    [InlineData("Installed", true)]
    public void ProfileThemeIsOfferedOnceAndSelectedBySource(string name, bool collides)
    {
        var root = ResolvedTemp.CreateDirectory("hexide-theme-options-");
        File.WriteAllText(Path.Combine(root, "Installed.json"), """{"name":"Installed","themeVariant":"Light"}""");
        var themes = new ThemeService(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "profile.json"), """{"schemaVersion":1,"id":"custom","theme":"theme.json"}""");
            var themeFile = Path.Combine(root, "theme.json");
            File.WriteAllText(themeFile, $$$"""{"name":"{{{name}}}","themeVariant":"Dark","colors":{"ReadOnlyText":"#123456"}}""");
            var profile = new ProfileResolver(root, root).Resolve(root)!;
            var settings = new SettingsService(Path.Combine(root, "settings.json"), profile);
            themes.Apply(profile, settings);
            var page = new ThemePageViewModel(settings, themes);

            var named = page.AvailableThemes.Where(theme => theme.ToString() == name).ToArray();
            named.Should().HaveCount(collides ? 2 : 1);
            page.SelectedTheme.Should().Be(named[^1]);
            if (collides)
            {
                page.SelectedTheme = named[0];
                var ordinary = new ThemePageViewModel(settings, themes);
                ordinary.SelectedTheme.Should().Be(named[0]);
            }
            else page.SelectedTheme = "Classic";

            File.Delete(themeFile);
            page.SelectedTheme = named[^1];
            var resources = Avalonia.Application.Current!.Resources.MergedDictionaries.Last();
            resources.TryGetResource("ReadOnlyTextBrush", null, out var colour).Should().BeTrue();
            colour.Should().BeAssignableTo<Avalonia.Media.ISolidColorBrush>().Which.Color
                .Should().Be(Avalonia.Media.Color.Parse("#123456"));
        }
        finally
        {
            themes.Apply("Classic");
            Directory.Delete(root, true);
        }
    }
}
