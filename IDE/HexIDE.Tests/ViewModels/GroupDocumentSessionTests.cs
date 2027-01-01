using Dock.Model.Core;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;

namespace HexIDE.Tests.ViewModels;

public sealed class GroupDocumentSessionTests : CompositionTestBase
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "hexide-group-session-" + Guid.NewGuid().ToString("N"));
    private static readonly string[] Names = ["First", "Middle", "Last"];

    [AvaloniaTheory]
    [InlineData("First")]
    [InlineData("Middle")]
    [InlineData("Last")]
    [InlineData(null)]
    public async Task Closing_the_group_records_every_session_before_closing_any_tabs(string? front)
    {
        var (group, store) = WriteGroup(Names);
        await OpenGroup(group, Names);
        var manager = Composition.ProjectManager;
        var tabs = Composition.DocumentDockService;
        foreach (var project in manager.LoadedProjects)
            Composition.EditorService.EditCode(project.Modules.Single());
        if (front is null)
            Composition.Root.OpenObjectBrowserTool();
        else
            tabs.TryActivateAny(tab => ProjectOf(tab)?.Name == front).Should().BeTrue();

        IReadOnlyList<OpenDocumentState>[]? sessionsAtFirstClose = null;
        using var beforeClose = Composition.EventBus.Subscribe<ProjectUnloadedEvent>(_ =>
        {
            // The bus catches subscriber exceptions, so record what was actually on disk before the first close.
            sessionsAtFirstClose ??= Names.Select(name => store.Load(ProjectPath(name))).ToArray();
        });
        await Composition.ProjectService.UnloadAllProjects();

        sessionsAtFirstClose.Should().NotBeNull();
        foreach (var (name, entries) in Names.Zip(sessionsAtFirstClose!))
            entries.Should().ContainSingle().Which.Should().Be(new OpenDocumentState("code", ModulePath(name), name == front));
        foreach (var name in Names)
            store.Load(ProjectPath(name)).Should().ContainSingle().Which.Active.Should().Be(name == front);
        await OpenGroup(group, Names);
        ProjectOf(tabs.ActiveTab)!.Name.Should().Be(front ?? "Last");
    }

    [AvaloniaTheory]
    [InlineData("First", null, false, "First")]
    [InlineData("Middle", null, false, "Middle")]
    [InlineData("Last", null, false, "Last")]
    [InlineData(null, null, false, "Last")]
    [InlineData("First", null, true, "Last")]
    [InlineData("First", "Middle", false, "First")]
    [InlineData("First", "Middle", true, "Middle")]
    public async Task Opening_the_group_selects_its_first_available_saved_active_tab(
        string? first, string? second, bool missing, string front)
    {
        var (group, store) = WriteGroup(Names);
        foreach (var name in Names)
            store.Save(ProjectPath(name), [new("code", ModulePath(name), name == first && !missing || name == second)]);
        if (missing)
            store.Save(ProjectPath(first!), [new("code", Path.Combine(directory, "gone.bas"), true),
                new("code", ModulePath(first!), false)]);

        await OpenGroup(group, Names);

        var tabs = Composition.DocumentDockService;
        tabs.AllTabs.Select(tab => ProjectOf(tab)!.Name).Should().Equal(Names);
        ProjectOf(tabs.ActiveTab)!.Name.Should().Be(front);
    }

    [AvaloniaFact]
    public async Task Removing_one_project_saves_its_tabs_and_leaves_the_other_sessions_alone()
    {
        var (group, store) = WriteGroup(Names);
        await OpenGroup(group, Names);
        var manager = Composition.ProjectManager;
        var tabs = Composition.DocumentDockService;
        foreach (var project in manager.LoadedProjects)
            Composition.EditorService.EditCode(project.Modules.Single());
        tabs.TryActivateAny(tab => ProjectOf(tab)?.Name == "First").Should().BeTrue();

        await Composition.ProjectService.UnloadProject(manager.LoadedProjects[0]);

        store.Load(ProjectPath("First")).Should().ContainSingle().Which.Active.Should().BeTrue();
        store.Load(ProjectPath("Middle")).Should().BeEmpty();
        store.Load(ProjectPath("Last")).Should().BeEmpty();
        manager.LoadedProjects.Select(project => project.Name).Should().Equal("Middle", "Last");
        manager.CurrentGroup!.Name.Should().Be("Work");
        manager.StartupProject!.Name.Should().Be("Middle");
    }

    [AvaloniaFact]
    public async Task Opening_a_second_project_by_itself_still_brings_its_saved_tab_forward()
    {
        string[] names = ["First", "Middle"];
        var (group, store) = WriteGroup(names);
        foreach (var name in names)
            store.Save(ProjectPath(name), [new("code", ModulePath(name), true), new("project", ProjectPath(name), false)]);
        await OpenGroup(group, names);
        var manager = Composition.ProjectManager;
        await Composition.ProjectService.UnloadProject(manager.LoadedProjects[1]);
        store.Save(ProjectPath("Middle"), [new("code", ModulePath("Middle"), true), new("project", ProjectPath("Middle"), false)]);
        Composition.DocumentDockService.TryActivateAny(tab => ProjectOf(tab)?.Name == "First").Should().BeTrue();

        await Composition.ProjectService.OpenProject(ProjectPath("Middle"));

        var active = Composition.DocumentDockService.ActiveTab.Should().BeOfType<CodeEditorViewModel>().Subject;
        active.OpenDocument!.Project.Should().BeSameAs(manager.LoadedProjects[1]);
    }

    private (string Group, DocumentSessionStore Store) WriteGroup(string[] names)
    {
        Directory.CreateDirectory(directory);
        var store = new DocumentSessionStore(Path.Combine(directory, "sessions"));
        ((EditorService)Composition.EditorService).DocumentSessions = store;
        foreach (var name in names)
        {
            File.WriteAllText(ModulePath(name), $"Attribute VB_Name = \"{name}\"\r\n");
            File.WriteAllText(ProjectPath(name), $"Type=Exe\r\nName=\"{name}\"\r\nModule={name}; {name}.bas\r\n");
        }
        var path = Path.Combine(directory, "Work.vbg");
        File.WriteAllLines(path, ["VBGROUP 5.0", .. names.Select(name =>
            (name == "Middle" ? "StartupProject=" : "Project=") + name + ".vbp")]);
        return (path, store);
    }

    private async Task OpenGroup(string group, string[] names)
    {
        _ = Composition.Root;
        await Composition.ProjectService.OpenProject(group);
        var manager = Composition.ProjectManager;
        manager.CurrentGroup!.Name.Should().Be("Work");
        manager.CurrentGroup.AbsolutePath.Should().Be(group);
        manager.LoadedProjects.Select(project => project.Name).Should().Equal(names);
        manager.StartupProject.Should().BeSameAs(manager.LoadedProjects[1]);
        Composition.ProjectService.CaptureUnsavedWork().Should().BeEmpty();
    }

    private static ProjectDefinition? ProjectOf(IDockable? tab) =>
        (tab as CodeEditorViewModel)?.OpenDocument?.Project ?? (tab as ProjectDocumentViewModel)?.Project;

    private string ProjectPath(string name) => Path.Combine(directory, name + ".vbp");
    private string ModulePath(string name) => Path.Combine(directory, name + ".bas");

    public override async ValueTask DisposeAsync()
    {
        try { Composition.ProjectManager.UnloadAllProjects(); }
        finally
        {
            await base.DisposeAsync();
            Directory.Delete(directory, recursive: true);
        }
    }
}
