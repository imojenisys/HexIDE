using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using Avalonia.Threading;
using Avalonia.VisualTree;
using HexIDE.Controls;
using HexIDE.Forms.ViewModels;
using HexIDE.Forms.Views;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Runtime.BuiltinTypes;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;

namespace HexIDE.Integration.Tests.Views;

public class FontDialogFamilyTests
{
    public static TheoryData<string> LiteralNames => new()
    {
        " ", "#", ",", ",a", "a,b", "a#b", @"C:\nope\x.ttf#Foo", "avares://x#y", "",
        new string('x', 300), "before\nafter", "HexIDE missing font #912"
    };

    [AvaloniaTheory]
    [MemberData(nameof(LiteralNames))]
    public void An_uninstalled_family_is_shown_without_a_selection_and_kept_on_OK(string family)
    {
        var vm = new FontDialogViewModel(new FontDialogResult(family, FontStyle.Italic, FontWeight.Bold, 8.25));
        var view = new FontDialog { DataContext = vm };
        var window = new Window { Content = view };
        window.Show();
        try
        {
            vm.FontFamilies.Should().BeInAscendingOrder(StringComparer.OrdinalIgnoreCase).And.NotContain(family);
            CheckStartingName(view, family);
            FontDialogResult? answer = null;
            vm.AcceptRequested += result => answer = result;
            Click(window, view.FindControl<Button>("OkButton")!);
            answer.Should().NotBeNull();
            answer!.FamilyName.Should().Be(family);
            answer.Size.Should().Be(8.25);
            answer.Style.Should().Be(FontStyle.Italic);
            answer.Weight.Should().Be(FontWeight.Bold);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [MemberData(nameof(LiteralNames))]
    public Task ProgramHost_opens_and_round_trips_the_literal_font_name(string family) =>
        WithOwner(async owner =>
        {
            var localization = Substitute.For<ILocalizationService>();
            var host = new ProgramHost(new WindowManager(localization), localization);
            var initial = new VbFontChoice(family, 8.25f, true, true);
            var pending = host.FontDialog(initial);
            var (window, view) = OpenedFontDialog(owner, pending);
            CheckStartingName(view, family);
            Click(window, view.FindControl<Button>("OkButton")!);
            (await DialogAnswer(pending)).Should().Be(initial);
        });

    [AvaloniaTheory]
    [MemberData(nameof(LiteralNames))]
    public Task Property_picker_OK_preserves_the_font_and_the_form_file(string family) =>
        WithOwner(async owner =>
        {
            var project = new ProjectDefinition(VBProjectType.EXE, "P") { Format = new Vb6ProjectFileFormat() };
            var deserializer = new FormDeserializer();
            var form = deserializer.Deserialize(project, """
            VERSION 5.00
            Begin VB.Form Form1
            End
            Attribute VB_Name = "Form1"
            """.ReplaceLineEndings("\r\n"), new Sink())!;
            var font = new VBFont(family, 8.25, italic: true, charset: 128, underline: true, strikethrough: true, weight: 600);
            form.Components.Single().SetProperty(VBProperties.FontProperty, font);
            var dir = Directory.CreateTempSubdirectory("hexide-font-dialog-");
            var composition = new DISetup();
            var oldRoot = Static.RootViewModel;
            var oldWritten = RunningProgram.WrittenHandlers;
            try
            {
                var path = Path.Join(dir.FullName, "Form1.frm");
                var service = (ProjectService)composition.ProjectService;
                var hasLineBreak = family.Contains('\n');
                byte[]? before = null;
                if (!hasLineBreak)
                {
                    service.SerializeFormToFile(form, path, adoptHeader: false).Should().BeTrue();
                    before = File.ReadAllBytes(path);
                    form = deserializer.Deserialize(project, Vb6TextFile.ReadDocument(before).Text, new Sink())!;
                }
                var component = form.Components.Single();
                var picker = new PropertyFontBox
                {
                    Font = component.GetPropertyOrDefault(VBProperties.FontProperty),
                    Template = new FuncControlTemplate<PropertyFontBox>((_, scope) =>
                        new Button { Name = "PART_OpenFontWindowButton" }.RegisterInNameScope(scope))
                };
                picker.Font.Should().Be(font);
                Static.RootViewModel = composition.Root;
                owner.Content = picker;
                Dispatcher.UIThread.RunJobs();
                var opener = picker.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_OpenFontWindowButton");
                Click(owner, opener);
                var (window, view) = OpenedFontDialog(owner);
                CheckStartingName(view, family);
                Click(window, view.FindControl<Button>("OkButton")!);
                picker.Font.Should().Be(font);
                component.SetProperty(VBProperties.FontProperty, picker.Font);
                if (hasLineBreak)
                {
                    var save = () => service.SerializeFormToFile(form, path, adoptHeader: false);
                    save.Should().Throw<QuotedTextRefusal>();
                    File.Exists(path).Should().BeFalse();
                }
                else
                {
                    service.SerializeFormToFile(form, path, adoptHeader: false).Should().BeTrue();
                    File.ReadAllBytes(path).Should().Equal(before!);
                }

                Click(owner, opener);
                (window, view) = OpenedFontDialog(owner);
                var list = view.FindControl<ListBox>("FontList")!;
                list.SelectedIndex = 0;
                var chosen = (string)list.SelectedItem!;
                Click(window, view.GetVisualDescendants().OfType<Button>().Single(button => button.IsCancel));
                picker.Font.Should().Be(font);

                Click(owner, opener);
                (window, view) = OpenedFontDialog(owner);
                view.FindControl<ListBox>("FontList")!.SelectedItem = chosen;
                Click(window, view.FindControl<Button>("OkButton")!);
                picker.Font.FontFamilyName.Should().Be(chosen);
            }
            finally
            {
                Static.RootViewModel = oldRoot;
                RunningProgram.WrittenHandlers = oldWritten;
                dir.Delete(recursive: true);
                await composition.LspClient.DisposeAsync();
            }
        });

    [AvaloniaTheory]
    [InlineData("Fixture, Serif")]
    [InlineData(@"C:\nope\fixture.ttf#Serif")]
    public void Choosing_an_installed_punctuated_name_returns_the_list_text(string family)
    {
        var vm = new FontDialogViewModel(new FontDialogResult(family, FontStyle.Normal, FontWeight.Normal, 12),
            _ => FontCodePageCoverage.None, ["Arial", family]);
        vm.SelectedFamily.Should().Be(family);
        vm.SelectedFamily = "Arial";
        vm.SelectedFamily = family;
        vm.FamilyText.Should().Be(family);
        FontDialogResult? answer = null;
        vm.AcceptRequested += result => answer = result;
        vm.Accept().Should().BeNull();
        answer!.FamilyName.Should().Be(family);
    }

    [AvaloniaFact]
    public Task ProgramHost_returns_the_chosen_list_name_and_Cancel_returns_no_choice() =>
        WithOwner(async owner =>
        {
            var localization = Substitute.For<ILocalizationService>();
            var host = new ProgramHost(new WindowManager(localization), localization);
            var initial = new VbFontChoice("a,b", 8.25f, false, false);
            var pending = host.FontDialog(initial);
            var (window, view) = OpenedFontDialog(owner, pending);
            var list = view.FindControl<ListBox>("FontList")!;
            list.SelectedIndex = 0;
            var chosen = (string)list.SelectedItem!;
            Click(window, view.FindControl<Button>("OkButton")!);
            (await DialogAnswer(pending)).Should().Be(initial with { Name = chosen });

            pending = host.FontDialog(initial);
            (window, view) = OpenedFontDialog(owner, pending);
            Click(window, view.GetVisualDescendants().OfType<Button>().Single(button => button.IsCancel));
            (await DialogAnswer(pending)).Should().BeNull();
        });

    [AvaloniaFact]
    public void The_property_picker_passes_the_plain_font_name()
    {
        var picker = new PropertyFontBox { Font = VBFont.Default };
        picker.InitialFont.FamilyName.Should().Be(VBFont.Default.FontFamilyName);
    }

    internal static void CheckStartingName(FontDialog view, string name)
    {
        Dispatcher.UIThread.RunJobs();
        view.FindControl<TextBox>("FontNameBox")!.Text.Should().Be(name);
        view.FindControl<ListBox>("FontList")!.SelectedItem.Should().BeNull();
        view.FindControl<TextBlock>("SamplePreview")!.FontFamily.Name.Should().NotBeEmpty();
    }

    private static (Window Window, FontDialog View) OpenedFontDialog(Window owner, Task? pending = null)
    {
        Dispatcher.UIThread.RunJobs();
        if (pending?.IsFaulted == true) pending.GetAwaiter().GetResult();
        var window = owner.OwnedWindows.Should().ContainSingle().Subject;
        var view = window.GetVisualDescendants().OfType<FontDialog>().Should().ContainSingle().Subject;
        return (window, view);
    }

    private static Task<VbFontChoice?> DialogAnswer(Task<VbFontChoice?> pending) =>
        pending.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

    internal static void Click(Window window, Button button)
    {
        Dispatcher.UIThread.RunJobs();
        var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    private static async Task WithOwner(Func<Window, Task> check)
    {
        var owner = new Window();
        var app = Application.Current!;
        var lifetimeField = typeof(Application).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == typeof(IApplicationLifetime));
        var previous = lifetimeField.GetValue(app);
        var desktop = Substitute.For<IClassicDesktopStyleApplicationLifetime>();
        desktop.MainWindow.Returns(owner);
        desktop.Windows.Returns(new[] { owner });
        lifetimeField.SetValue(app, desktop);
        try
        {
            owner.Show();
            await check(owner);
        }
        finally
        {
            foreach (var dialog in owner.OwnedWindows.ToArray()) dialog.Close();
            owner.Close();
            lifetimeField.SetValue(app, previous);
        }
    }

    private sealed class Sink : IDeserializeErrorSink
    {
        public void LogError(string error) => throw new InvalidOperationException(error);
    }
}
