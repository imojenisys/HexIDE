using System.Text;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.Components;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Sidecar;
using HexIDE.VisualDesigner;

namespace HexIDE.Tests.Projects;

/// <summary>
/// A form whose <c>Begin</c> line and <c>Attribute VB_Name</c> name different forms is opened as VB6 opens it: under the
/// <c>Begin</c> line's name, with a warning, and with the attribute rewritten to match so the next save writes it so
/// (#1407). HexIDE took the right name but said nothing, and saved the contradiction back.
/// </summary>
/// <remarks>
/// Measured on the oracle (the oracle's "A form whose two names disagree"). vb6.exe builds such a form under the
/// <c>Begin</c> line's name and logs "Conflicting names were found in '…\Form1.frm'.  The name 'frmRenamed' will be
/// used." The VB6 IDE shows that message as the project opens, and its next save writes
/// <c>Attribute VB_Name = "frmRenamed"</c>.
/// </remarks>
public class ConflictingFormNamesTests : IDisposable
{
    private readonly string dir = Path.Join(Path.GetTempPath(), "hexide-conflicting-names-" + Guid.NewGuid().ToString("N"));
    private readonly List<ProjectDefinition> loaded = new();
    private readonly IWindowManager windowManager = Substitute.For<IWindowManager>();
    private readonly EventBus bus = new();
    private readonly IDocumentDockService dock = Substitute.For<IDocumentDockService>();

    public ConflictingFormNamesTests() => Directory.CreateDirectory(dir);

    public void Dispose()
    {
        try { Directory.Delete(dir, recursive: true); } catch (IOException) { }
    }

    private ProjectService MakeService()
    {
        var projectManager = Substitute.For<IProjectManager>();
        projectManager.LoadedProjects.Returns(_ => loaded);
        projectManager.When(m => m.AddProject(Arg.Any<ProjectDefinition>()))
                      .Do(ci => loaded.Add(ci.Arg<ProjectDefinition>()));

        windowManager.ShowDialog(Arg.Any<IDialog>()).Returns(ci =>
        {
            if (ci.Arg<IDialog>() is SaveChangesViewModel vm) vm.Yes();
            return Task.FromResult(true);
        });

        var sidecar = Substitute.For<IUserSidecarService>();
        sidecar.LoadAsync(Arg.Any<ProjectDefinition>()).Returns(Task.CompletedTask);
        sidecar.SaveAsync(Arg.Any<ProjectDefinition>()).Returns(Task.CompletedTask);

        var localization = Substitute.For<HexIDE.Localization.ILocalizationService>();
        localization.GetString("Str.Dialog.ConflictingNames")
            .Returns("Conflicting names were found in '{0}'. The name '{1}' will be used.");

        dock.OpenDocuments.Returns([]);
        return new ProjectService(            () => throw new InvalidOperationException("new-project dialog must not be reached"),
            windowManager,
            bus,
            projectManager,
            Substitute.For<IRecentProjectsService>(),
            Substitute.For<IReferenceLibraryService>(),
            sidecar,
            new FileBaselineStore(),
            localization,
            new HeaderRefresher(bus, dock, new BreakpointService(), new BookmarkService()), InBoxRegistry.Create());
    }

    private async Task<string> Stage(string beginName, string vbName, string fileName = "Form1.frm")
    {
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Join(dir, fileName),
            "VERSION 5.00\r\n" +
            $"Begin VB.Form {beginName} \r\n" +
            "   Caption         =   \"Orders\"\r\n" +
            "   ClientHeight    =   1200\r\n" +
            "   ClientLeft      =   60\r\n" +
            "   ClientTop       =   450\r\n" +
            "   ClientWidth     =   3000\r\n" +
            "   LinkTopic       =   \"Form1\"\r\n" +
            "   ScaleHeight     =   1200\r\n" +
            "   ScaleWidth      =   3000\r\n" +
            "End\r\n" +
            $"Attribute VB_Name = \"{vbName}\"\r\n" +
            "Attribute VB_GlobalNameSpace = False\r\n" +
            "Attribute VB_Creatable = False\r\n" +
            "Attribute VB_PredeclaredId = True\r\n" +
            "Attribute VB_Exposed = False\r\n" +
            "Option Explicit\r\n", token);
        var vbp = Path.Join(dir, "P.vbp");
        await File.WriteAllTextAsync(vbp,
            $"Type=Exe\r\nForm={fileName}\r\nStartup=\"{beginName}\"\r\nName=\"P\"\r\n", token);
        return vbp;
    }

    private void Edit(ProjectService service, FormDefinition form, PropertyClass property, string value)
    {
        var loc = Substitute.For<ILocalizationService>();
        using var designer = new FormEditViewModel(null!, bus, service, Substitute.For<IEditorService>(),
            windowManager, Substitute.For<ISettingsService>(), loc).Initialize(form);
        var grid = new PropertiesToolViewModel(dock, bus, windowManager, loc);
        dock.ActiveDocument.Returns(designer);
        dock.PropertyChanged += Raise.Event<PropertyChangedEventHandler>(dock, new PropertyChangedEventArgs(nameof(dock.ActiveDocument)));
        grid.UpdateValue(property, value);
    }

    [Fact]
    public async Task A_form_whose_names_disagree_takes_its_Begin_name_and_says_so()
    {
        var vbp = await Stage("frmRenamed", "Form1");
        var svc = MakeService();

        await svc.OpenProject(vbp);

        var form = loaded.Single().Forms.Single();
        form.Name.Should().Be("frmRenamed");
        await windowManager.Received(1).MessageBox(
            $"Conflicting names were found in '{Path.Join(dir, "Form1.frm")}'. The name 'frmRenamed' will be used.",
            Arg.Any<string?>(), Arg.Any<MessageBoxButtons>(), MessageBoxIcon.Warning, Arg.Any<Avalonia.Controls.Window?>());
    }

    [Fact]
    public async Task Its_VB_Name_is_made_to_agree_and_the_form_comes_up_edited()
    {
        var vbp = await Stage("frmRenamed", "Form1");
        var svc = MakeService();

        await svc.OpenProject(vbp);

        var form = loaded.Single().Forms.Single();
        form.Code.Should().StartWith("Attribute VB_Name = \"frmRenamed\"\r\nAttribute VB_GlobalNameSpace = False\r\n");
        svc.HasUnsavedChanges(form).Should().BeTrue("the file on disk still says Form1, and only a save makes it agree");

        await svc.SaveProject(loaded.Single(), saveAs: false);
        (await File.ReadAllTextAsync(Path.Join(dir, "Form1.frm"), TestContext.Current.CancellationToken))
            .Should().Contain("Begin VB.Form frmRenamed \r\n")
            .And.Contain("Attribute VB_Name = \"frmRenamed\"\r\n")
            .And.Contain("LinkTopic       =   \"Form1\"\r\n", "VB6's save left LinkTopic as it was");
    }

    [Fact]
    public async Task Names_that_differ_only_in_case_open_unedited()
    {
        // Measured: vb6.exe logs the same warning for VB_Name "FRMRENAMED" beside Begin frmRenamed, and uses frmRenamed.
        var vbp = await Stage("frmRenamed", "FRMRENAMED");
        var svc = MakeService();

        await svc.OpenProject(vbp);

        // That was /make. SP6's IDE keeps both spellings on save (#9173), so there's no repair to announce.
        var form = loaded.Single().Forms.Single();
        form.Name.Should().Be("frmRenamed");
        form.Code.Should().StartWith("Attribute VB_Name = \"FRMRENAMED\"\r\n");
        svc.HasUnsavedChanges(form).Should().BeFalse();
        await windowManager.DidNotReceiveWithAnyArgs().MessageBox(default!);
    }

    // VB6 SP6, #9173. Only the fourth pair names two different forms. Save Form writes even an unedited file.
    [AvaloniaTheory]
    [InlineData("form1", "Form1", "Form1", true)]
    [InlineData("Form1", "form1", "form1", true)]
    [InlineData("FORM1", "Form1", "Form1", true)]
    [InlineData("Other", "Form1", "Other", true)]
    [InlineData("form1", "Form1", "Form1", false)]
    [InlineData("Form1", "form1", "form1", false)]
    [InlineData("FORM1", "Form1", "Form1", false)]
    [InlineData("Other", "Form1", "Other", false)]
    public async Task Save_keeps_both_spellings_of_the_same_name(string begin, string attribute, string saved, bool edit)
    {
        var vbp = await Stage(begin, attribute);
        var path = Path.Join(dir, "Form1.frm");
        var expected = File.ReadAllText(path).Replace($"Attribute VB_Name = \"{attribute}\"", $"Attribute VB_Name = \"{saved}\"");
        var svc = MakeService();
        await svc.OpenProject(vbp);
        var form = loaded.Single().Forms.Single();
        if (edit)
        {
            Edit(svc, form, VBProperties.CaptionProperty, "Invoices");
            expected = expected.Replace("\"Orders\"", "\"Invoices\"");
        }

        (await svc.SaveForm(form, saveAs: false)).Should().BeTrue();

        File.ReadAllBytes(path).Should().Equal(Encoding.ASCII.GetBytes(expected));
    }

    [AvaloniaTheory]
    [InlineData("FORM1")]
    [InlineData("Invoices")]
    public async Task An_explicit_rename_sets_both_spellings(string name)
    {
        var vbp = await Stage("Form1", "form1");
        var path = Path.Join(dir, "Form1.frm");
        var expected = File.ReadAllText(path).Replace("Begin VB.Form Form1", $"Begin VB.Form {name}")
            .Replace("Attribute VB_Name = \"form1\"", $"Attribute VB_Name = \"{name}\"");
        var svc = MakeService();
        await svc.OpenProject(vbp);

        Edit(svc, loaded.Single().Forms.Single(), VBProperties.NameProperty, name);
        await svc.SaveProject(loaded.Single(), saveAs: false);

        File.ReadAllBytes(path).Should().Equal(Encoding.ASCII.GetBytes(expected));
    }

    [AvaloniaFact]
    public async Task A_reload_takes_the_attribute_spelling_from_the_new_file()
    {
        var vbp = await Stage("Form1", "Form1");
        var svc = MakeService();
        await svc.OpenProject(vbp);
        var form = loaded.Single().Forms.Single();
        var path = Path.Join(dir, "Form1.frm");
        var changed = File.ReadAllText(path).Replace("Attribute VB_Name = \"Form1\"", "Attribute VB_Name = \"form1\"");
        File.WriteAllText(path, changed);

        (await svc.ReloadFormFromDisk(form)).Should().BeTrue();
        Edit(svc, form, VBProperties.CaptionProperty, "Invoices");
        (await svc.SaveForm(form, saveAs: false)).Should().BeTrue();

        File.ReadAllBytes(path).Should().Equal(Encoding.ASCII.GetBytes(changed.Replace("\"Orders\"", "\"Invoices\"")));
    }

    [AvaloniaFact]
    public async Task The_project_file_spelling_decides_neither_name()
    {
        var vbp = await Stage("form1", "Form1", "FoRm1.frm");
        var path = Path.Join(dir, "FoRm1.frm");
        var expected = File.ReadAllText(path).Replace("\"Orders\"", "\"Invoices\"");
        var svc = MakeService();
        await svc.OpenProject(vbp);

        Edit(svc, loaded.Single().Forms.Single(), VBProperties.CaptionProperty, "Invoices");
        await svc.SaveProject(loaded.Single(), saveAs: false);

        File.ReadAllBytes(path).Should().Equal(Encoding.ASCII.GetBytes(expected));
        File.ReadAllText(vbp).Should().Contain("Form=FoRm1.frm\r\n");
    }

    private async Task<string> StageControl(string attribute)
    {
        var token = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Join(dir, "Dial.ctl"),
            "VERSION 5.00\r\nBegin VB.UserControl ucBegin \r\n   ClientHeight    =   735\r\n   ClientLeft      =   0\r\n" +
            "   ClientTop       =   0\r\n   ClientWidth     =   1215\r\n   ScaleHeight     =   735\r\n   ScaleWidth      =   1215\r\n" +
            $"End\r\nAttribute VB_Name = \"{attribute}\"\r\nAttribute VB_GlobalNameSpace = False\r\nAttribute VB_Creatable = True\r\n" +
            "Attribute VB_PredeclaredId = False\r\nAttribute VB_Exposed = False\r\n", token);
        var vbp = Path.Join(dir, "P.vbp");
        await File.WriteAllTextAsync(vbp, "Type=Exe\r\nUserControl=Dial.ctl\r\nStartup=\"(None)\"\r\nName=\"P\"\r\n", token);
        return vbp;
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_UserControl_keeps_the_attribute_spelling_until_renamed(bool rename)
    {
        var vbp = await StageControl("UCBEGIN");
        var svc = MakeService();
        await svc.OpenProject(vbp);
        var control = loaded.Single().Modules.Single();
        control.Code.Should().StartWith("Attribute VB_Name = \"UCBEGIN\"\r\n");
        svc.HasUnsavedChanges(control).Should().BeFalse();
        await windowManager.DidNotReceiveWithAnyArgs().MessageBox(default!);

        if (rename)
            Edit(svc, control.FormPart!, VBProperties.NameProperty, "ucbegin");
        else
            Edit(svc, control.FormPart!, VBProperties.WidthProperty, "1500");
        (await svc.SaveModule(control, saveAs: false)).Should().BeTrue();

        var saved = File.ReadAllText(Path.Join(dir, "Dial.ctl"));
        if (!rename)
            saved.Should().Contain("ClientWidth     =   1500\r\n");
        saved.Should().Contain(rename ? "Begin VB.UserControl ucbegin \r\n" : "Begin VB.UserControl ucBegin \r\n")
            .And.Contain(rename ? "Attribute VB_Name = \"ucbegin\"\r\n" : "Attribute VB_Name = \"UCBEGIN\"\r\n");
    }

    [Fact]
    public async Task A_UserControl_whose_names_disagree_takes_its_Begin_name_and_is_repaired_too()
    {
        // Measured (#1411): the VB6 IDE warns "Conflicting names were found in '…\Dial.ctl'.  The name 'ucBegin' will be
        // used." on opening, and its next save writes Attribute VB_Name = "ucBegin". The file keeps its name.
        var vbp = await StageControl("Gauge");
        var svc = MakeService();

        await svc.OpenProject(vbp);

        var control = loaded.Single().Modules.Single();
        control.Name.Should().Be("ucBegin");
        control.Code.Should().StartWith("Attribute VB_Name = \"ucBegin\"\r\n");
        svc.HasUnsavedChanges(control).Should().BeTrue();
        await windowManager.Received(1).MessageBox(
            $"Conflicting names were found in '{Path.Join(dir, "Dial.ctl")}'. The name 'ucBegin' will be used.",
            Arg.Any<string?>(), Arg.Any<MessageBoxButtons>(), MessageBoxIcon.Warning, Arg.Any<Avalonia.Controls.Window?>());

        await svc.SaveProject(loaded.Single(), saveAs: false);
        var token = TestContext.Current.CancellationToken;
        (await File.ReadAllTextAsync(Path.Join(dir, "Dial.ctl"), token))
            .Should().Contain("Begin VB.UserControl ucBegin \r\n").And.Contain("Attribute VB_Name = \"ucBegin\"\r\n");
        (await File.ReadAllTextAsync(vbp, token)).Should().Contain("UserControl=Dial.ctl\r\n");
    }

    [Fact]
    public async Task A_form_whose_names_agree_opens_unedited_and_unremarked()
    {
        var vbp = await Stage("frmOrders", "frmOrders");
        var svc = MakeService();

        await svc.OpenProject(vbp);

        svc.HasUnsavedChanges(loaded.Single().Forms.Single()).Should().BeFalse();
        await windowManager.DidNotReceiveWithAnyArgs().MessageBox(default!);
    }
}
