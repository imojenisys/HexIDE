using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.VisualTree;
using HexIDE.Addins;
using HexIDE.Bookmarks;
using HexIDE.Projects;
using HexIDE.Lsp;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Forms.Views;
using Avalonia.Controls;
using Avalonia.Threading;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.ViewModels.Options;
using HexIDE.Forms.Views.Options;
using HexIDE.IDE;
using HexIDE.Keymaps;
using HexIDE.Localization;
using HexIDE.Looks;
using HexIDE.Tests.Infrastructure;
using HexIDE.Shared;
using HexIDE.Themes;

namespace HexIDE.Integration.Tests.Views;

public sealed class EditorFormattingTests
{
    // Reflection lets the same tests run against the pre-page branch, rather than fail to compile there.
    private static object Keyword(object page)
    {
        var property = page.GetType().GetProperty("Tokens");
        property.Should().NotBeNull("Formatting must expose the highlighter's tokens");
        return ((IEnumerable)property!.GetValue(page)!).Cast<object>()
            .Single(t => (string)t.GetType().GetProperty("Name")!.GetValue(t)! == "Keyword");
    }

    private static void Set(object target, string name, object value) => target.GetType().GetProperty(name)!.SetValue(target, value);
    private static object? Get(object target, string name) => target.GetType().GetProperty(name)!.GetValue(target);

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConfirmAppliesAndCancelDiscardsColorsAndFont(bool confirm)
    {
        var directory = Path.Combine(TestRunDirectory.Root, "hexide-format-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var themes = new ThemeService(directory);
        themes.Apply("Classic");
        var path = Path.Combine(directory, "settings.json");
        var settings = new SettingsService(path);
        settings.EditorColorOverrides = new() { ["Classic"] = new() { ["String"] = new("#135790") } };
        settings.Save();
        var originalChoices = settings.EditorColorOverrides;
        var originalFile = File.ReadAllText(path);
        SyntaxHighlightingTheme.Configure(settings, themes);
        var before = SyntaxHighlightingTheme.Definition.GetNamedColor("Keyword").Foreground!.GetColor(null!);
        var shell = Shell(settings, themes);
        using var editorVm = Editor(settings);
        var editorView = new CodeEditorView { DataContext = editorVm };
        var editorWindow = new Window { Content = editorView, Width = 800, Height = 600 };
        editorWindow.Show();
        Dispatcher.UIThread.RunJobs();
        var editor = editorView.FindControl<AvaloniaEdit.TextEditor>("TextEditor")!;
        try
        {
            var page = shell.RootNodes.SelectMany(n => n.Children).Select(n => n.Page).OfType<EditorFormattingPageViewModel>().Single();
            var keyword = Keyword(page);
            Set(keyword, "Foreground", "#123456");
            Set(keyword, "Background", "#654321");
            Set(page, "FontFamily", "Monospace");
            page.PreviewFontFamily.Should().Be(CodeFont.Of("Monospace"));
            Set(page, "FontSize", 19d);
            settings.EditorColorOverrides.Should().BeEquivalentTo(originalChoices);
            editor.FontSize.Should().Be(13);
            SyntaxHighlightingTheme.Definition.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(before);
            var preview = (AvaloniaEdit.Highlighting.IHighlightingDefinition)Get(page, "PreviewDefinition")!;
            preview.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(Color.Parse("#123456"));
            if (confirm) shell.OkCommand.Execute(null);
            else shell.CancelCommand.Execute(null);
            editor.FontSize.Should().Be(confirm ? 19 : 13);
            editor.FontFamily.Should().Be(CodeFont.Of(confirm ? "Monospace" : SettingsDefaults.EditorFontFamily));
            if (confirm)
            {
                settings.EditorColorOverrides["Classic"]["Keyword"].Should().Be(new EditorTokenColors("#123456", "#654321"));
                SyntaxHighlightingTheme.Definition.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(Color.Parse("#123456"));
                var reloaded = new SettingsService(path);
                Get(reloaded, "EditorFontFamily").Should().Be("Monospace");
                Get(reloaded, "EditorFontSize").Should().Be(19d);
                reloaded.EditorColorOverrides.Should().BeEquivalentTo(settings.EditorColorOverrides);
            }
            else
            {
                settings.EditorColorOverrides.Should().BeEquivalentTo(originalChoices);
                Get(settings, "EditorFontSize").Should().Be(13d);
                File.ReadAllText(path).Should().Be(originalFile);
                SyntaxHighlightingTheme.Definition.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(before);
            }
        }
        finally
        {
            editorWindow.Close();
            shell.CancelCommand.Execute(null);
            SyntaxHighlightingTheme.Configure(new SettingsService(Path.Combine(directory, "empty.json")), themes);
            themes.Apply("Classic");
            Directory.Delete(directory, true);
        }
    }

    [AvaloniaFact]
    public void PageReadsPerThemeOverridesAndResetRestoresFallbackOnlyForCurrentTheme()
    {
        var directory = Path.Combine(TestRunDirectory.Root, "hexide-format-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var themes = new ThemeService(directory);
        themes.Apply("Classic");
        var settings = new SettingsService(Path.Combine(directory, "settings.json"));
        settings.EditorColorOverrides = new()
        {
            ["Classic"] = new() { ["Keyword"] = new("#123456") },
            ["Dark"] = new() { ["Keyword"] = new("#ABCDEF") }
        };
        var shell = Shell(settings, themes);
        try
        {
            var page = shell.RootNodes.SelectMany(n => n.Children).Select(n => n.Page).OfType<EditorFormattingPageViewModel>().Single();
            Get(Keyword(page), "Foreground").Should().Be("#123456");
            Set(Keyword(page), "Background", "#654321");
            themes.Apply("Dark");
            Get(Keyword(page), "Foreground").Should().Be("#ABCDEF");
            Get(Keyword(page), "Background").Should().BeNull();
            ((System.Windows.Input.ICommand)Get(Keyword(page), "ResetCommand")!).Execute(null);
            Get(Keyword(page), "Foreground").Should().BeNull();
            var preview = (AvaloniaEdit.Highlighting.IHighlightingDefinition)Get(page, "PreviewDefinition")!;
            preview.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(Color.Parse((string)Get(Keyword(page), "ThemeForeground")!));
            themes.Apply("Classic");
            Get(Keyword(page), "Background").Should().Be("#654321");
            ((System.Windows.Input.ICommand)Get(page, "ResetColorsCommand")!).Execute(null);
            Get(Keyword(page), "Foreground").Should().BeNull();
            settings.EditorColorOverrides["Classic"]["Keyword"].Foreground.Should().Be("#123456", "reset is staged");
            shell.OkCommand.Execute(null);
            settings.EditorColorOverrides.Should().BeEmpty();
        }
        finally { shell.CancelCommand.Execute(null); themes.Apply("Classic"); Directory.Delete(directory, true); }
    }

    [AvaloniaFact]
    public void FormattingViewBindsPickersAndFontToAnIndependentPreview()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.ActiveTheme.Returns("Classic");
        settings.TabWidth.Returns(4);
        var shell = Shell(settings, Substitute.For<IThemeService>());
        var page = shell.RootNodes.SelectMany(n => n.Children).Select(n => n.Page).OfType<EditorFormattingPageViewModel>().Single();
        Set(page, "SelectedToken", Keyword(page));
        var view = new HexIDE.Forms.Views.Options.EditorFormattingPageView { DataContext = page };
        view.Resources["Str.Automation.ChooseColor"] = "Choisir une couleur";
        var window = new Avalonia.Controls.Window
        {
            Content = view,
            Width = 500, Height = 700
        };
        try
        {
            window.Show();
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var pickers = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Avalonia.Controls.ColorPicker>().ToArray();
            pickers.Should().HaveCount(2);
            var unnamedButtons = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<Button>()
                .Where(button => Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(button).GetName() == "Avalonia.Controls.Panel")
                .Select(button => $"Name={button.Name}, parent={button.TemplatedParent?.GetType().Name}, attached={Avalonia.Automation.AutomationProperties.GetName(button)}");
            unnamedButtons.Should().BeEmpty("picker buttons need localized accessible names");
            pickers[0].Color = Color.Parse("#123456");
            Color.Parse((string)Get(Keyword(page), "Foreground")!).Should().Be(Color.Parse("#123456"));
            Set(page, "FontSize", 20d);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            var preview = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<AvaloniaEdit.TextEditor>().Single();
            preview.FontSize.Should().Be(20);
            var highlighter = new AvaloniaEdit.Highlighting.DocumentHighlighter(preview.Document, preview.SyntaxHighlighting);
            using (highlighter)
            {
                var shown = Enumerable.Range(1, preview.Document.LineCount)
                    .SelectMany(line => highlighter.HighlightLine(line).Sections).Select(section => section.Color.Name);
                shown.Should().Contain(((IEnumerable)Get(page, "Tokens")!).Cast<object>()
                    .Select(token => (string)Get(token, "Name")!).Except(["Identifier", "Operator"]));
            }
            var samples = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window)
                .OfType<ItemsControl>().Single(control => control.Name == "TokenPreview");
            var labels = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(samples)
                .OfType<TextBlock>().Where(label => label.DataContext?.GetType().Name == "EditorTokenViewModel").ToArray();
            labels.Should().HaveCount(((IEnumerable)Get(page, "Tokens")!).Cast<object>().Count());
            foreach (var label in labels)
            {
                ((SolidColorBrush)label.Foreground!).Color.Should().Be((Color)Get(label.DataContext!, "ForegroundColor")!);
                label.FontSize.Should().Be(20);
            }
            preview.SyntaxHighlighting.GetNamedColor("Keyword").Foreground!.GetColor(null!).Should().Be(Color.Parse("#123456"));
            preview.SyntaxHighlighting.Should().NotBeSameAs(SyntaxHighlightingTheme.Definition);
        }
        finally { window.Close(); shell.CancelCommand.Execute(null); }
    }

    [AvaloniaTheory]
    [InlineData("FontLabel", "Font:")]
    [InlineData("FontSizeLabel", "Size:")]
    public void FontCaptionsRenderWithoutAccessKeyMarkers(string name, string expected)
    {
        WithFormattingPage((_, page) =>
        {
            var caption = page.FindControl<TextBlock>(name)!;
            var drawn = string.Concat(caption.TextLayout.TextLines.SelectMany(line => line.TextRuns)
                .Select(run => run.Text.ToString()));
            drawn.Should().Be(expected);
            caption.Should().BeOfType<AccessText>();
            caption.GetVisualAncestors().OfType<Label>().Should().Contain(label => ReferenceEquals(label.Content, caption));
        });
    }

    [AvaloniaTheory]
    [InlineData("FontLabel", 1, Key.F, PhysicalKey.F, "f")]
    [InlineData("FontSizeLabel", 3, Key.S, PhysicalKey.S, "s")]
    public void FontCaptionAccessKeysFocusTheirInputs(string name, int column, Key key, PhysicalKey physicalKey, string letter)
    {
        WithFormattingPage((window, page) =>
        {
            var caption = page.FindControl<TextBlock>(name)!;
            caption.Text.Should().StartWith("_" + letter.ToUpperInvariant());
            var collisions = window.GetVisualDescendants().OfType<AccessText>()
                .Where(text => text != caption && text.IsEffectivelyVisible &&
                    string.Equals(text.AccessKey, letter, StringComparison.OrdinalIgnoreCase))
                .Select(text => text.Text);
            collisions.Should().BeEmpty($"Alt+{key} belongs to {caption.Text}");

            var start = window.GetVisualDescendants().OfType<Button>().Single(button => button.IsCancel);
            start.Focus().Should().BeTrue();
            var input = FontInput(page, column);
            input.IsKeyboardFocusWithin.Should().BeFalse();
            window.KeyPress(key, RawInputModifiers.Alt, physicalKey, letter);
            window.KeyRelease(key, RawInputModifiers.Alt, physicalKey, letter);
            Dispatcher.UIThread.RunJobs();
            input.IsKeyboardFocusWithin.Should().BeTrue();
        });
    }

    [AvaloniaTheory]
    [InlineData(1, "Font")]
    [InlineData(3, "Size")]
    public void FontInputsKeepTheirAutomationNames(int column, string expected)
    {
        WithFormattingPage((_, page) =>
        {
            var peer = ControlAutomationPeer.CreatePeerForElement(FontInput(page, column))!;
            peer.GetName().Should().Be(expected);
        });
    }

    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void UnknownTypedFontWarnsAndCanBeSavedOrCancelled(bool confirm)
    {
        var settings = FontSettings();
        WithFormattingPage((window, page) =>
        {
            var picker = FontPicker(page);
            var warning = page.FindControl<TextBlock>("FontWarning")!;
            var frame = page.FindControl<Border>("FontWarningFrame")!;
            var input = picker.GetVisualDescendants().OfType<TextBox>().Single();
            var preview = page.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
            var tabWidth = page.FindControl<TextBox>("TabWidthBox")!;
            TypeFont(window, tabWidth, "wrong");
            DataValidationErrors.GetHasErrors(tabWidth).Should().BeTrue();
            var tabWidthFrame = tabWidth.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "border");

            TypeFont(window, input, "Example Mono");
            frame.IsVisible.Should().BeFalse();
            TypeFont(window, input, "Consolass");
            frame.IsVisible.Should().BeTrue();
            frame.BorderBrush.Should().NotBeNull().And.Be(tabWidthFrame.BorderBrush);
            var resolved = new Typeface(preview.FontFamily).GlyphTypeface.FamilyName;
            warning.IsVisible.Should().BeTrue();
            warning.Text.Should().Be($"Not installed here. The code window uses {resolved}.");
            var inputPeer = ControlAutomationPeer.CreatePeerForElement(input)!;
            inputPeer.GetName().Should().Be("Font");
            inputPeer.GetHelpText().Should().Be(warning.Text);
            preview.FontFamily.Should().Be(CodeFont.Of("Consolass"));

            TypeFont(window, input, "Consolass, Example Mono");
            frame.IsVisible.Should().BeFalse();
            warning.IsVisible.Should().BeFalse();
            preview.FontFamily.Should().Be(CodeFont.Of("Consolass, Example Mono"));

            input.SelectAll();
            PressKey(window, Key.Back, PhysicalKey.Backspace);
            input.Text.Should().BeEmpty();
            frame.IsVisible.Should().BeFalse();
            preview.FontFamily.Should().Be(CodeFont.Of(SettingsDefaults.EditorFontFamily));

            TypeFont(window, tabWidth, "4");
            TypeFont(window, input, "Consolass");
            frame.IsVisible.Should().BeTrue();
            var button = window.GetVisualDescendants().OfType<Button>()
                .Single(candidate => confirm ? candidate.IsDefault : candidate.IsCancel);
            Click(window, button);
            settings.EditorFontFamily.Should().Be(confirm ? "Consolass" : "Example Sans");
            if (confirm) settings.Received(1).Save();
            else settings.DidNotReceive().Save();
        }, settings);
    }

    [AvaloniaFact]
    public void ClickingAFontReplacesTheWholeFallbackList()
    {
        WithFormattingPage((window, page) =>
        {
            var picker = FontPicker(page);
            TypeFont(window, picker.GetVisualDescendants().OfType<TextBox>().Single(), "Missing, Example Sans");
            Click(window, picker.GetVisualDescendants().OfType<ToggleButton>().Single());
            picker.IsDropDownOpen.Should().BeTrue();
            picker.Items.Should().Equal("Example Mono", "Example Sans");
            picker.Text.Should().Be("Missing, Example Sans");
            var item = (ComboBoxItem)picker.ContainerFromIndex(0)!;
            Click(TopLevel.GetTopLevel(item)!, item);

            picker.IsDropDownOpen.Should().BeFalse();
            picker.Text.Should().Be("Example Mono");
            ((EditorFormattingPageViewModel)page.DataContext!).FontFamily.Should().Be("Example Mono");
            page.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single().FontFamily.Should().Be(CodeFont.Of("Example Mono"));
        }, FontSettings());
    }

    [AvaloniaFact]
    public void KeyboardNavigationPreviewsAndChoosesAFont()
    {
        WithFormattingPage((window, page) =>
        {
            var picker = FontPicker(page);
            var preview = page.GetVisualDescendants().OfType<AvaloniaEdit.TextEditor>().Single();
            TypeFont(window, picker.GetVisualDescendants().OfType<TextBox>().Single(), "Missing, Example Sans");
            PressKey(window, Key.F4, PhysicalKey.F4);
            picker.IsDropDownOpen.Should().BeTrue();
            PressKey(window, Key.Down, PhysicalKey.ArrowDown);
            var item = (ComboBoxItem)picker.ContainerFromIndex(0)!;
            item.IsFocused.Should().BeTrue();
            var popup = TopLevel.GetTopLevel(item)!;
            preview.FontFamily.Should().Be(CodeFont.Of("Example Mono"));
            picker.Text.Should().Be("Missing, Example Sans");
            PressKey(popup, Key.Down, PhysicalKey.ArrowDown);
            preview.FontFamily.Should().Be(CodeFont.Of("Example Sans"));
            PressKey(popup, Key.Escape, PhysicalKey.Escape);
            picker.IsDropDownOpen.Should().BeFalse();
            preview.FontFamily.Should().Be(CodeFont.Of("Missing, Example Sans"));

            PressKey(window, Key.F4, PhysicalKey.F4);
            PressKey(window, Key.Down, PhysicalKey.ArrowDown);
            PressKey(TopLevel.GetTopLevel((ComboBoxItem)picker.ContainerFromIndex(0)!)!, Key.Enter, PhysicalKey.Enter);
            picker.IsDropDownOpen.Should().BeFalse();
            picker.Text.Should().Be("Example Mono");
            ((EditorFormattingPageViewModel)page.DataContext!).FontFamily.Should().Be("Example Mono");
            preview.FontFamily.Should().Be(CodeFont.Of("Example Mono"));
        }, FontSettings());
    }

    private static ISettingsService FontSettings()
    {
        var settings = Substitute.For<ISettingsService>();
        settings.EditorFontFamily = "Example Sans";
        return settings;
    }

    private static ComboBox FontPicker(EditorFormattingPageView page) =>
        FontInput(page, 1).Should().BeAssignableTo<ComboBox>().Which;

    private static void TypeFont(Window window, TextBox input, string text)
    {
        input.Focus().Should().BeTrue();
        input.SelectAll();
        window.KeyTextInput(text);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void PressKey(TopLevel target, Key key, PhysicalKey physicalKey)
    {
        target.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        // Enter or Escape can close the popup on key-down.
        Dispatcher.UIThread.RunJobs();
        target.UpdateLayout();
    }

    private static void Click(TopLevel target, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), target)!.Value;
        target.MouseDown(point, MouseButton.Left);
        target.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        target.UpdateLayout();
    }

    [AvaloniaFact]
    public void OptionsPagesDoNotDrawAccessKeyMarkersInPlainTextBlocks()
    {
        WithOptions((window, shell) =>
        {
            var offenders = new List<string>();
            foreach (var node in PageNodes(shell.RootNodes))
            {
                shell.SelectedNode = node;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var page = window.GetVisualDescendants().OfType<UserControl>()
                    .FirstOrDefault(view => ReferenceEquals(view.DataContext, node.Page));
                page.Should().NotBeNull($"{node.Title} must be rendered");
                // The Add-Ins page shows the folder they're installed in, and a folder's name may hold an underscore.
                var folder = (node.Page as AddinsOverviewPageViewModel)?.InstallationDirectory;
                offenders.AddRange(page!.GetVisualDescendants().OfType<TextBlock>()
                    .Where(text => text is not AccessText && text.Text is { } value && value != folder && Regex.IsMatch(value, @"_\p{L}"))
                    .Select(text => $"{node.Title}: {text.Name} ({text.Text})"));
            }

            offenders.Should().BeEmpty();
        }, allPages: true);
    }

    private static IEnumerable<OptionsNodeViewModel> PageNodes(IEnumerable<OptionsNodeViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.Page is not null)
                yield return node;
            foreach (var child in PageNodes(node.Children))
                yield return child;
        }
    }

    private static Control FontInput(EditorFormattingPageView page, int column) =>
        page.FindControl<Control>(column == 1 ? "FontBox" : "FontSizeBox")!;

    private static void WithFormattingPage(Action<Window, EditorFormattingPageView> check, ISettingsService? fontSettings = null)
    {
        WithOptions((window, shell) =>
        {
            shell.SelectedNode = PageNodes(shell.RootNodes).Single(node => node.Page is EditorFormattingPageViewModel);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            check(window, window.GetVisualDescendants().OfType<EditorFormattingPageView>().Single());
        }, fontSettings: fontSettings);
    }

    private static void WithOptions(Action<Window, OptionsViewModel> check, bool allPages = false, ISettingsService? fontSettings = null)
    {
        var settings = fontSettings ?? Substitute.For<ISettingsService>();
        settings.ActiveTheme.Returns("Classic");
        settings.TabWidth.Returns(4);
        var themes = Substitute.For<IThemeService>();
        themes.ActiveTheme.Returns("Classic");
        var shell = Shell(settings, themes, new LocalizationService(), allPages);
        if (fontSettings is not null)
        {
            var page = PageNodes(shell.RootNodes).Select(node => node.Page).OfType<EditorFormattingPageViewModel>().Single();
            page.FontCatalog = new(() => ["Example Sans", "Example Mono"], name => name == "Example Mono");
        }
        var window = new DialogWindow { Content = shell, DataContext = shell, Width = 720, Height = 520 };
        window.DataTemplates.Add(new ViewLocator());
        using var stream = AssetLoader.Open(new Uri("avares://HexIDE/Localization/Packs/en.json"));
        var strings = JsonSerializer.Deserialize(stream, LocalizationJsonContext.Default.LanguagePackRecord)!.Strings!;
        foreach (var (key, value) in strings)
            window.Resources[key] = value;
        window.SetRenderScaling(1.5);
        try
        {
            window.Show();
            check(window, shell);
        }
        finally
        {
            window.Close();
            shell.CancelCommand.Execute(null);
        }
    }

    private static CodeEditorViewModel Editor(ISettingsService settings)
    {
        var vm = new CodeEditorViewModel(Substitute.For<IWindowManager>(), Substitute.For<IEditorService>(),
            Substitute.For<IProjectService>(), new EventBus(), Substitute.For<ILspClient>(), settings,
            Substitute.For<IStatusBarService>(), Substitute.For<IBookmarkService>(),
            Substitute.For<HexIDE.Debugging.IBreakpointService>(), Substitute.For<HexIDE.Runtime.Debugging.IDebugController>(),
            Substitute.For<HexIDE.Debugging.IRunScope>(), Substitute.For<ILocalizationService>());
        var project = new ProjectDefinition(VBProjectType.EXE, "P");
        var module = new ModuleDefinition(project, "Module1", ModuleKind.StandardModule);
        module.UpdateCode("Sub Main()\r\nEnd Sub\r\n");
        return vm.Initialize(module);
    }

    private static OptionsViewModel Shell(ISettingsService settings, IThemeService themes,
        ILocalizationService? localization = null, bool allPages = false)
    {
        localization ??= Substitute.For<ILocalizationService>();
        var registry = Substitute.For<IAddinRegistry>();
        registry.GetAll().Returns(allPages ? [new AddinInfo("sample-addin", "Sample Add-in", "", "1.0", "Tester")] : []);
        var language = Substitute.For<ILanguageSwitchService>();
        language.ActiveLanguage.Returns("en");
        language.AvailableLanguages.Returns([new LanguageInfo("en", "English", "ltr")]);
        language.RegionsFor(Arg.Any<string>()).Returns([]);
        var keymaps = Substitute.For<IKeymapService>();
        keymaps.AvailableKeymaps.Returns([]);
        var developerMode = Substitute.For<IDeveloperModeService>();
        developerMode.IsEnabled.Returns(allPages);
        return new OptionsViewModel(settings, themes, keymaps, language, registry, new AddinOptionsService(),
            developerMode, localization, Substitute.For<IEventBus>(), serverChatTools: allPages ? () => [] : null,
            lookPage: allPages ? () => new LookPageViewModel(settings,
                new LookService(settings, new AddinLookService(), themes, new LookStartMark(() => TestRunDirectory.Root), new DockFactoryReference()),
                localization) : null);
    }
}
