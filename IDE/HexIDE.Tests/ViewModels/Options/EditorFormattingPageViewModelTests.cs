using Avalonia.Media;
using HexIDE.Forms.ViewModels.Options;
using HexIDE.IDE;
using HexIDE.Localization;

namespace HexIDE.Tests.ViewModels.Options;

public class EditorFormattingPageViewModelTests
{
    private readonly ISettingsService _settings = Substitute.For<ISettingsService>();

    [AvaloniaFact]
    public void Load_PullsTabWidth()
    {
        _settings.TabWidth.Returns(3);

        new EditorFormattingPageViewModel(_settings).TabWidth.Should().Be(3);
    }

    [AvaloniaFact]
    public void Save_WritesTabWidth()
    {
        var sut = new EditorFormattingPageViewModel(_settings) { TabWidth = 8 };

        sut.SaveToSettings();

        _settings.Received().TabWidth = 8;
    }

    [AvaloniaFact]
    public void Title_IsFormatting()
    {
        new EditorFormattingPageViewModel(_settings).Title.Should().Be("Formatting");
    }

    [AvaloniaFact]
    public void FontChoicesMeasureOnlyWhenOpenedAndSkipUnreadableFaces()
    {
        var measured = new List<string>();
        using var page = new EditorFormattingPageViewModel(_settings)
        {
            FontCatalog = new(() => ["Z Mono", "broken", "A Sans", "a Mono", "B Sans", "unreadable"], name =>
            {
                measured.Add(name);
                return name switch
                {
                    "broken" => throw new InvalidOperationException("Cannot read font"),
                    "unreadable" => null,
                    _ => name.EndsWith("Mono", StringComparison.Ordinal)
                };
            })
        };

        page.FontChoices.Should().BeEmpty();
        _ = page.FontWarning;
        measured.Should().BeEmpty();
        page.LoadFontChoices();
        page.FontChoices.Should().Equal("a Mono", "Z Mono", "A Sans", "B Sans");
        page.LoadFontChoices();
        measured.Should().HaveCount(6).And.OnlyHaveUniqueItems();
    }

    [AvaloniaTheory]
    [InlineData("example mono", false)]
    [InlineData("Unknown,  Example Mono ", false)]
    [InlineData("Example Sans, Unknown", false)]
    [InlineData("Unknown", true)]
    [InlineData("Unknown, Also Unknown", true)]
    [InlineData("", false)]
    public void FontWarningRequiresEveryNameToBeMissing(string text, bool missing)
    {
        using var page = new EditorFormattingPageViewModel(_settings, localization: new LocalizationService())
        {
            FontCatalog = new(() => ["Example Mono", "Example Sans"], _ => true),
            FontFamily = text
        };

        if (missing)
        {
            var resolved = new Typeface(page.PreviewFontFamily).GlyphTypeface.FamilyName;
            page.FontWarning.Should().Be($"Not installed here. The code window uses {resolved}.");
        }
        else
        {
            page.FontWarning.Should().BeNull();
        }
    }

    /// <summary>A Japanese Windows can list a font by its Japanese name and still find it by the English one, which is how the font calls itself.</summary>
    [Theory]
    [InlineData("MS Gothic", true)]
    [InlineData("ms gothic", true)]
    [InlineData("ＭＳ ゴシック", true)]
    [InlineData("MS Gothik", false)]
    [InlineData("broken", false)]
    public void A_font_counts_by_the_name_it_is_found_by_too(string name, bool installed)
    {
        var catalog = new EditorFontCatalog(() => ["ＭＳ ゴシック"], _ => true, asked => asked == "broken" ? throw new InvalidOperationException() : "MS Gothic");

        catalog.Contains(name).Should().Be(installed);
    }
}
