using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System.Security.AccessControl;
using HexIDE.Addins;
using HexIDE.Events;
using HexIDE.Forms.ViewModels;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Projects;
using HexIDE.Runtime.ProjectElements;
using HexIDE.Runtime.Serialization;
using HexIDE.Sidecar;
using HexIDE.Tests.Projects;
using HexIDE.Utils;

namespace HexIDE.Tests.ViewModels;

public partial class MainViewViewModelTests
{
    public static TheoryData<string, string, bool, bool> FailedProjectOpens()
    {
        var cases = new TheoryData<string, string, bool, bool>();
        foreach (var entry in new[] { "picker", "menu recent", "new existing", "new recent" })
            foreach (var failure in new[] { "folder missing", "file missing", "locked", "broken" })
                foreach (var group in new[] { false, true })
                    cases.Add(entry, failure, group, group || failure is "locked" or "broken");
        return cases;
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory, MemberData(nameof(FailedProjectOpens))]
    public async Task Refused_project_open_preserves_the_workspace(string entry, string failure, bool group, bool edited)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group);
        var path = workspace.PathOf(failure == "folder missing" ? Path.Join("gone", "Incoming.vbp") : "Incoming.vbp");
        if (failure is "locked")
            File.WriteAllText(path, "Type=Exe\r\nName=\"Incoming\"\r\n");
        if (failure is "broken")
            File.WriteAllText(path, "garbage");
        using var locked = failure is "locked"
            ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            : null;
        if (edited)
            workspace.Manager.LoadedProjects[0].Modules.Single().UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");

        var projects = workspace.Manager.LoadedProjects.ToArray();
        var oldGroup = workspace.Manager.CurrentGroup;
        var startup = workspace.Manager.StartupProject;
        var unloads = 0;
        workspace.Manager.ProjectUnloaded += _ => unloads++;
        var reloads = 0;
        workspace.Manager.ReloadStarted += () => reloads++;

        await workspace.Open(entry, path);

        workspace.Manager.LoadedProjects.Should().Equal(projects);
        workspace.Manager.CurrentGroup.Should().BeSameAs(oldGroup);
        if (group)
        {
            oldGroup!.Name.Should().Be("Together");
            oldGroup.AbsolutePath.Should().Be(workspace.PathOf("Together.vbg"));
        }
        workspace.Manager.StartupProject.Should().BeSameAs(startup);
        unloads.Should().Be(0, "the existing editors and their state belong to the still-open projects");
        reloads.Should().Be(0);
        workspace.SaveQuestions.Should().Be(0);
        workspace.Editor.DidNotReceive().SaveOpenDocuments(Arg.Any<ProjectDefinition>());
        workspace.Editor.DidNotReceive().ForgetPlaces();
        workspace.Service.HasUnsavedChanges(projects[0].Modules.Single()).Should().Be(edited);
        projects.Should().OnlyContain(project => !workspace.Service.HasUnsavedChanges(project));
        var notice = workspace.Notices.Should().ContainSingle().Which;
        notice.Text.Should().Contain(Path.GetFileName(path)).And.Contain(failure switch
        {
            "folder missing" or "file missing" => "no longer exists",
            "locked" => OperatingSystem.IsWindows() || OperatingSystem.IsLinux() ? "in use" : "Could not open",
            _ => "empty or damaged",
        });
        if (entry.EndsWith("recent", StringComparison.Ordinal) && failure.EndsWith("missing", StringComparison.Ordinal))
        {
            notice.Text.Should().Contain(path);
            notice.Buttons.Should().Be(MessageBoxButtons.YesNo);
            notice.Layout.Should().HaveFlag(MessageBoxLayout.SecondButtonDefault);
            workspace.Recent.GetRecent().Should().Contain(path);
        }
        else
            notice.Buttons.Should().Be(MessageBoxButtons.Ok);
    }

    public static bool CanDenyProjectRead => OperatingSystem.IsWindows()
        ? HexIDE.Tests.IDE.WindowsRightsOnSaveTests.IsRefused : !Environment.IsPrivilegedProcess;

    [Trait("Issue", "8488")]
    [AvaloniaTheory(Skip = "This process can read any file", SkipUnless = nameof(CanDenyProjectRead))]
    [InlineData("picker")]
    [InlineData("menu recent")]
    [InlineData("new existing")]
    [InlineData("new recent")]
    public async Task A_project_the_user_cannot_read_names_lack_of_permission(string entry)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var current = workspace.Manager.CurrentGroup;
        var path = workspace.PathOf("Restricted.vbp");
        File.WriteAllText(path, "Type=Exe\r\nName=\"Restricted\"\r\n");
        if (OperatingSystem.IsWindows())
        {
            var security = new FileSecurity();
            security.SetSecurityDescriptorSddlForm("D:P(A;;0x10116;;;OW)", AccessControlSections.Access);
            new FileInfo(path).SetAccessControl(security);
        }
        else
            File.SetUnixFileMode(path, UnixFileMode.UserWrite);

        try
        {
            await workspace.Open(entry, path);

            workspace.Manager.CurrentGroup.Should().BeSameAs(current);
            var notice = workspace.Notices.Should().ContainSingle().Which;
            notice.Text.Should().Contain("permission to read Restricted.vbp");
            notice.Buttons.Should().Be(MessageBoxButtons.Ok);
            workspace.Recent.GetRecent().Should().Contain(path);
        }
        finally { File.Delete(path); }
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("menu recent")]
    [InlineData("new recent")]
    public async Task Missing_recent_project_is_removed_only_after_yes(string entry)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var path = workspace.PathOf("Gone.vbp");
        workspace.RecentAnswer = MessageBoxResult.Yes;

        await workspace.Open(entry, path);

        workspace.Notices.Should().ContainSingle().Which.Buttons.Should().Be(MessageBoxButtons.YesNo);
        workspace.Recent.GetRecent().Should().NotContain(path);
        workspace.Manager.LoadedProjects.Select(project => project.Name).Should().Equal("First", "Second");
        workspace.Chooser?.RecentProjects.Should().NotContain(project => project.FullPath == path);
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("picker", false, false)]
    [InlineData("menu recent", false, false)]
    [InlineData("new existing", false, false)]
    [InlineData("new recent", false, false)]
    [InlineData("picker", true, false)]
    [InlineData("menu recent", true, false)]
    [InlineData("new existing", true, false)]
    [InlineData("new recent", true, false)]
    [InlineData("picker", false, true)]
    public async Task Replacement_uses_the_read_file_and_asks_about_unsaved_work_once(string entry, bool cancel, bool groupFile)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var group = workspace.Manager.CurrentGroup;
        var oldProjects = workspace.Manager.LoadedProjects.ToArray();
        var startup = workspace.Manager.StartupProject;
        var module = oldProjects[0].Modules.Single();
        module.UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        var path = workspace.PathOf(groupFile ? "Incoming.vbg" : "Incoming.vbp");
        File.WriteAllText(path, groupFile ? "VBGROUP 5.0\r\nStartupProject=Second.vbp\r\n" : "Type=Exe\r\nName=\"Incoming\"\r\n");
        workspace.OnSave = dialog =>
        {
            if (cancel)
                return false;
            File.Move(path, workspace.PathOf("Moved" + Path.GetExtension(path)));
            dialog.No();
            return true;
        };

        await workspace.Open(entry, path);

        workspace.SaveQuestions.Should().Be(1);
        workspace.Notices.Should().BeEmpty();
        if (cancel)
        {
            workspace.Manager.LoadedProjects.Should().Equal(oldProjects);
            workspace.Manager.CurrentGroup.Should().BeSameAs(group);
            workspace.Manager.StartupProject.Should().BeSameAs(startup);
            workspace.Service.HasUnsavedChanges(module).Should().BeTrue();
            workspace.Editor.DidNotReceive().ForgetPlaces();
        }
        else if (groupFile)
        {
            workspace.Manager.LoadedProjects.Should().ContainSingle().Which.Name.Should().Be("Second");
            workspace.Manager.CurrentGroup!.Name.Should().Be("Incoming");
        }
        else
        {
            workspace.Manager.LoadedProjects.Should().ContainSingle().Which.Name.Should().Be("Incoming");
            workspace.Manager.CurrentGroup.Should().BeNull();
        }
    }

    // The new project is read before the question. A save that the question brings writes files the new one has as well, and it opens with what they hold then.
    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("picker", "First.vbp")]
    [InlineData("menu recent", "First.vbp")]
    [InlineData("new existing", "First.vbp")]
    [InlineData("new recent", "First.vbp")]
    [InlineData("picker", "Sharing.vbp")]
    [InlineData("menu recent", "Sharing.vbp")]
    [InlineData("picker", "Together.vbg")]
    [InlineData("picker", "Sharing.testproj")]
    public async Task What_is_saved_on_the_way_is_what_the_new_project_opens_with(string entry, string file)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: false);
        File.WriteAllText(workspace.PathOf("Sharing.vbp"), "Type=Exe\r\nName=\"Sharing\"\r\nModule=Main; Main.bas\r\n");
        File.WriteAllText(workspace.PathOf("Sharing.testproj"), "Sharing");
        using var registration = workspace.Types.Register(new AddinProjectType("Test projects")
        {
            FileNames = ["*.testproj"],
            OpenAsync = async (path, _, token) => new AddinProjectContent(await File.ReadAllTextAsync(path, token))
            {
                Members = [new AddinProjectMember(workspace.PathOf("Main.bas"), AddinMemberKind.StandardModule)],
            },
        }, new AddinOrigin("test.open", "Test Project Reader"));
        workspace.Manager.LoadedProjects[0].Modules.Single().UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        workspace.OnSave = dialog =>
        {
            dialog.Yes();
            return true;
        };

        await workspace.Open(entry, workspace.PathOf(file));

        workspace.SaveQuestions.Should().Be(1);
        File.ReadAllText(workspace.PathOf("Main.bas")).Should().Contain("Beep", "the premise");
        var module = workspace.Manager.LoadedProjects[0].Modules.Single();
        module.Code.Should().Contain("Beep");
        workspace.Service.HasUnsavedChanges(module).Should().BeFalse();
        workspace.Notices.Should().BeEmpty();
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("Incoming.vbp")]
    [InlineData("Incoming.vbg")]
    [InlineData("Incoming.testproj")]
    public async Task A_new_project_that_is_gone_after_the_save_leaves_the_old_one_open(string file)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: false);
        var path = workspace.PathOf(file);
        File.WriteAllText(path, Path.GetExtension(file) == ".vbg" ? "VBGROUP 5.0\r\nStartupProject=Second.vbp\r\n" : "Type=Exe\r\nName=\"Incoming\"\r\n");
        using var registration = RegisterTestProjects(workspace, async (read, _, token) => new AddinProjectContent(await File.ReadAllTextAsync(read, token)));
        var project = workspace.Manager.LoadedProjects.Single();
        project.Modules.Single().UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        workspace.OnSave = dialog =>
        {
            File.Delete(path);
            dialog.Yes();
            return true;
        };

        await workspace.Open("picker", path);

        workspace.Manager.LoadedProjects.Should().Equal(project);
        workspace.Notices.Should().ContainSingle().Which.Text.Should().Contain(path).And.Contain("no longer exists");
        File.ReadAllText(workspace.PathOf("Main.bas")).Should().Contain("Beep");
    }

    [Trait("Issue", "8488")]
    [AvaloniaFact]
    public async Task What_is_typed_while_the_new_project_is_read_again_is_asked_about_too()
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: false);
        var module = workspace.Manager.LoadedProjects.Single().Modules.Single();
        module.UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        var path = workspace.PathOf("Sharing.testproj");
        File.WriteAllText(path, "Sharing");
        var reads = 0;
        using var registration = RegisterTestProjects(workspace, (_, _, _) =>
        {
            if (++reads == 2)
                module.UpdateCode("Sub Main()\r\n    Beep\r\n    Stop\r\nEnd Sub\r\n");
            return Task.FromResult(new AddinProjectContent("Sharing")
            {
                Members = [new AddinProjectMember(workspace.PathOf("Main.bas"), AddinMemberKind.StandardModule)],
            });
        });
        workspace.OnSave = dialog =>
        {
            dialog.Yes();
            return true;
        };

        await workspace.Open("picker", path);

        workspace.SaveQuestions.Should().Be(2);
        reads.Should().Be(3);
        File.ReadAllText(workspace.PathOf("Main.bas")).Should().Contain("Stop");
        workspace.Manager.LoadedProjects.Should().ContainSingle().Which.Modules.Single().Code.Should().Contain("Stop");
    }

    // The project opens as it was read, so its code is judged by the marks its files had then.
    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("Incoming.vbp")]
    [InlineData("Incoming.testproj")]
    public async Task A_download_mark_counts_as_it_was_when_the_file_was_read(string file)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: false);
        var path = workspace.PathOf(file);
        var code = workspace.PathOf("Fetched.bas");
        File.WriteAllText(path, "Type=Exe\r\nName=\"Incoming\"\r\nModule=Fetched; Fetched.bas\r\n");
        File.WriteAllText(code, "Attribute VB_Name = \"Fetched\"\r\nSub Main()\r\nEnd Sub\r\n");
        workspace.Marked.Add(code);
        using var registration = RegisterTestProjects(workspace, (_, _, _) => Task.FromResult(new AddinProjectContent("Incoming")
        {
            Members = [new AddinProjectMember(code, AddinMemberKind.StandardModule)],
        }));
        workspace.Manager.LoadedProjects.Single().Modules.Single().UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        workspace.OnSave = dialog =>
        {
            workspace.Marked.Clear();
            dialog.No();
            return true;
        };

        await workspace.Open("picker", path);

        var project = workspace.Manager.LoadedProjects.Should().ContainSingle().Which;
        project.Modules.Single().Name.Should().Be("Fetched");
        workspace.Trust.Unapproved(project).Should().ContainSingle().Which.Path.Should().Be(code);
    }

    // Nothing tells an add-in that it can be asked for a project that it still has open.
    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task An_addins_project_that_is_open_already_is_closed_before_it_is_opened_again(bool missing)
    {
        using var workspace = new OpenWorkspace(this);
        var path = workspace.PathOf("Its.testproj");
        File.WriteAllText(path, "Its");
        var opened = new List<IAddinProjectChanges>();
        var openBeside = 0;
        using var registration = RegisterTestProjects(workspace, (_, changes, _) =>
        {
            openBeside += opened.Count(other => !other.Closed.IsCancellationRequested);
            opened.Add(changes);
            return Task.FromResult(new AddinProjectContent("Its"));
        });
        await workspace.Service.OpenProject(path);
        var project = workspace.Manager.LoadedProjects.Single();
        if (missing)
            File.Delete(path);

        await workspace.Open("menu recent", path);

        openBeside.Should().Be(0);
        opened.Should().HaveCount(missing ? 1 : 2);
        opened[^1].Closed.IsCancellationRequested.Should().BeFalse("it's the project that's open now");
        if (missing)
        {
            workspace.Manager.LoadedProjects.Should().Equal(project);
            workspace.Notices.Should().ContainSingle().Which.Buttons.Should().Be(MessageBoxButtons.YesNo);
        }
        else
        {
            workspace.Manager.LoadedProjects.Should().ContainSingle().Which.Should().NotBeSameAs(project);
            workspace.Notices.Should().BeEmpty();
        }
    }

    private static IDisposable RegisterTestProjects(OpenWorkspace workspace,
        Func<string, IAddinProjectChanges, CancellationToken, Task<AddinProjectContent>> open) =>
        workspace.Types.Register(new AddinProjectType("Test projects") { FileNames = ["*.testproj"], OpenAsync = open },
            new AddinOrigin("test.open", "Test Project Reader"));

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("picker", "folder missing")]
    [InlineData("picker", "locked")]
    [InlineData("menu recent", "broken")]
    [InlineData("new existing", "broken")]
    [InlineData("new recent", "file missing")]
    public async Task Unreadable_group_file_leaves_the_old_group_open(string entry, string failure)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var current = workspace.Manager.CurrentGroup;
        var oldProjects = workspace.Manager.LoadedProjects.ToArray();
        var startup = workspace.Manager.StartupProject;
        var path = workspace.PathOf(failure == "folder missing" ? Path.Join("gone", "Incoming.vbg") : "Incoming.vbg");
        if (failure is "locked")
            File.WriteAllText(path, "VBGROUP 5.0\r\nStartupProject=First.vbp\r\n");
        if (failure is "broken")
            File.WriteAllText(path, "not a group");
        using var locked = failure == "locked" ? new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None) : null;

        await workspace.Open(entry, path);

        workspace.Manager.CurrentGroup.Should().BeSameAs(current);
        workspace.Manager.LoadedProjects.Should().Equal(oldProjects);
        workspace.Manager.StartupProject.Should().BeSameAs(startup);
        workspace.SaveQuestions.Should().Be(0);
        workspace.Notices.Should().ContainSingle().Which.Text.Should().Contain(Path.GetFileName(path));
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("menu recent", "twinproj")]
    [InlineData("new recent", "twinproj")]
    [InlineData("new existing", "twinproj")]
    [InlineData("menu recent", "xlsm")]
    [InlineData("new recent", "xlsm")]
    [InlineData("new existing", "xlsm")]
    public async Task A_container_opens_alongside_the_current_group(string entry, string extension)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var current = workspace.Manager.CurrentGroup;
        var oldProjects = workspace.Manager.LoadedProjects.ToArray();
        var startup = workspace.Manager.StartupProject;
        var path = workspace.PathOf("Container." + extension);
        if (extension == "xlsm")
            File.Copy(OfficeProjectBrowsingTests.CorpusFile("basic.xlsm"), path);
        else
        {
            using var writer = new BinaryWriter(File.Create(path));
            writer.Write(0xEA0BA51Cu);
            writer.Write((short)1);
            writer.Write(7u);
            writer.Write(System.Text.Encoding.UTF8.GetBytes("Project"));
            writer.Write(1ul);
            writer.Write(0u);
            writer.Write((byte)0);
            writer.Write(0u);
        }

        await workspace.Open(entry, path);

        workspace.Manager.CurrentGroup.Should().BeSameAs(current);
        workspace.Manager.LoadedProjects.Should().Equal(oldProjects);
        workspace.Manager.StartupProject.Should().BeSameAs(startup);
        workspace.Archives.Projects.Should().ContainSingle().Which.ContainerPath.Should().Be(path);
        workspace.SaveQuestions.Should().Be(0);
    }

    [Trait("Issue", "8488")]
    [AvaloniaFact]
    public async Task A_group_still_opens_with_an_invalid_member()
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var path = workspace.PathOf("Incoming.vbg");
        File.WriteAllText(path, "VBGROUP 5.0\r\nProject=Broken.vbp\r\nStartupProject=Second.vbp\r\n");
        File.WriteAllText(workspace.PathOf("Broken.vbp"), "not a project");

        await workspace.Open("picker", path);

        var current = workspace.Manager.CurrentGroup!;
        current.Name.Should().Be("Incoming");
        current.AbsolutePath.Should().Be(path);
        current.UnknownLines.Should().Contain("Project=Broken.vbp");
        var loaded = workspace.Manager.LoadedProjects.Should().ContainSingle().Which;
        loaded.Name.Should().Be("Second");
        workspace.Manager.StartupProject.Should().BeSameAs(loaded);
        workspace.Notices.Should().ContainSingle().Which.Text.Should().Contain("Broken.vbp");
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task The_picker_reads_an_addins_project_before_it_can_close_the_group(bool broken)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var current = workspace.Manager.CurrentGroup;
        var first = workspace.Manager.LoadedProjects[0];
        first.Modules.Single().UpdateCode("Sub Main()\r\n    Beep\r\nEnd Sub\r\n");
        var path = workspace.PathOf("Incoming.testproj");
        File.WriteAllText(path, broken ? "" : "Incoming");
        var reads = 0;
        using var registration = workspace.Types.Register(new AddinProjectType("Test projects")
        {
            FileNames = ["*.testproj"],
            OpenAsync = async (file, _, token) =>
            {
                reads++;
                var name = await File.ReadAllTextAsync(file, token);
                if (name.Length == 0)
                    throw new InvalidDataException("Missing project name.");
                return new AddinProjectContent(name);
            },
        }, new AddinOrigin("test.open", "Test Project Reader"));
        workspace.OnSave = dialog =>
        {
            File.Move(path, workspace.PathOf("Moved.testproj"));
            dialog.No();
            return true;
        };

        await workspace.Open("picker", path);

        reads.Should().Be(1);
        if (broken)
        {
            workspace.Manager.CurrentGroup.Should().BeSameAs(current);
            workspace.Manager.LoadedProjects[0].Should().BeSameAs(first);
            workspace.SaveQuestions.Should().Be(0);
            workspace.Notices.Should().ContainSingle().Which.Text.Should().Contain("Incoming.testproj").And.Contain("Missing project name.");
        }
        else
        {
            workspace.Manager.LoadedProjects.Should().ContainSingle().Which.Name.Should().Be("Incoming");
            workspace.SaveQuestions.Should().Be(1);
            workspace.Notices.Should().BeEmpty();
        }
    }

    [Trait("Issue", "8488")]
    [AvaloniaTheory]
    [InlineData("menu recent", "twinproj")]
    [InlineData("menu recent", "xlsm")]
    [InlineData("new recent", "twinproj")]
    [InlineData("new recent", "xlsm")]
    public async Task A_missing_recent_container_offers_removal_and_keeps_the_group(string entry, string extension)
    {
        using var workspace = new OpenWorkspace(this);
        await workspace.Load(group: true);
        var current = workspace.Manager.CurrentGroup;
        var path = workspace.PathOf("Gone." + extension);

        await workspace.Open(entry, path);

        workspace.Manager.CurrentGroup.Should().BeSameAs(current);
        var notice = workspace.Notices.Should().ContainSingle().Which;
        notice.Text.Should().Contain(path);
        notice.Buttons.Should().Be(MessageBoxButtons.YesNo);
        notice.Layout.Should().HaveFlag(MessageBoxLayout.SecondButtonDefault);
        workspace.Recent.GetRecent().Should().Contain(path);
    }

    private sealed class OpenWorkspace : IDisposable
    {
        private readonly MainViewViewModelTests owner;
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("hexide-project-open-");
        private readonly IWindowManager windows = Substitute.For<IWindowManager>();
        public ProjectManager Manager { get; }
        public IEditorService Editor { get; } = Substitute.For<IEditorService>();
        public ProjectService Service { get; }
        public RecentProjectsService Recent { get; }
        public ContributedProjects Types { get; } = new();
        public ArchiveProjectService Archives { get; }
        public NewProjectViewModel? Chooser { get; private set; }
        public HashSet<string> Marked { get; } = [];
        public CodeTrust Trust { get; }
        public MessageBoxResult RecentAnswer { get; set; } = MessageBoxResult.No;
        public Func<SaveChangesViewModel, bool>? OnSave { get; set; }
        public int SaveQuestions { get; private set; }
        public List<(string Text, MessageBoxButtons Buttons, MessageBoxLayout Layout)> Notices { get; } = [];

        public OpenWorkspace(MainViewViewModelTests owner)
        {
            this.owner = owner;
            Recent = new RecentProjectsService(directory.FullName);
            var localization = new LocalizationService();
            windows.MessageBox(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<MessageBoxButtons>(), Arg.Any<MessageBoxIcon>(),
                    Arg.Any<Window?>(), Arg.Any<MessageBoxLayout>())
                .Returns(call =>
                {
                    Notices.Add((call.ArgAt<string>(0), call.Arg<MessageBoxButtons>(), call.Arg<MessageBoxLayout>()));
                    return call.Arg<MessageBoxButtons>() == MessageBoxButtons.YesNo ? RecentAnswer : MessageBoxResult.Ok;
                });
            var events = new EventBus();
            var documents = Substitute.For<IDocumentDockService>();
            Manager = new ProjectManager(Editor, events);
            Archives = new ArchiveProjectService(documents, Recent, localization, windows, Substitute.For<HexIDE.Language.ILanguageEditing>());
            var profile = Substitute.For<IProfileService>();
            Vb6Types.Register(Types, new Vb6ProjectFileFormat());
            Trust = new CodeTrust(windows, localization, Marked.Contains);
            Service = new ProjectService(
                () => Chooser = new NewProjectViewModel(windows, Recent, owner._settingsService, profile, localization, null,
                    new FileBrowserViewModel(localization, directory.FullName)),
                windows, events, Manager, Recent, Substitute.For<IReferenceLibraryService>(), Substitute.For<IUserSidecarService>(),
                new FileBaselineStore(), localization, Substitute.For<IHeaderRefresher>(), InBoxRegistry.Create(), Archives,
                contributed: Types, documents: documents, trust: Trust);
            File.WriteAllText(PathOf("First.vbp"), "Type=Exe\r\nName=\"First\"\r\nModule=Main; Main.bas\r\n");
            File.WriteAllText(PathOf("Main.bas"), "Attribute VB_Name = \"Main\"\r\nSub Main()\r\nEnd Sub\r\n");
            File.WriteAllText(PathOf("Second.vbp"), "Type=Exe\r\nName=\"Second\"\r\n");
            File.WriteAllText(PathOf("Together.vbg"), "VBGROUP 5.0\r\nProject=First.vbp\r\nStartupProject=Second.vbp\r\n");
        }

        public string PathOf(string file) => Path.Join(directory.FullName, file);
        public Task Load(bool group) => Service.OpenProject(PathOf(group ? "Together.vbg" : "First.vbp"));
        public void Dispose() => directory.Delete(recursive: true);

        public async Task Open(string entry, string path)
        {
            Recent.Add(path);
            owner._recentProjects.GetRecent().Returns(Recent.GetRecent());
            windows.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns(new[] { path });
            windows.ShowDialog(Arg.Any<IDialog>()).Returns(call => Answer(call.Arg<IDialog>()));
            try
            {
                switch (entry)
                {
                    case "picker":
                        await Service.OpenProject();
                        break;
                    case "menu recent":
                        var shell = owner.Build(owner._runnerService, projects: Service);
                        var command = shell.RecentProjects.First().Command;
                        command.Execute(null);
                        if (command is IRunningCommand { ExecutionTask: { } open })
                            await open;
                        break;
                    default:
                        await Service.CreateNewProject(replaceExisting: true);
                        break;
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (Notices.Count == 0 && ex is (IOException or UnauthorizedAccessException))
            {
                // The unfixed picker lets its read error escape after closing the workspace.
            }

            async Task<bool> Answer(IDialog dialog)
            {
                if (dialog is SaveChangesViewModel save)
                {
                    SaveQuestions++;
                    return OnSave?.Invoke(save) ?? No(save);
                }
                var chooser = (NewProjectViewModel)dialog;
                var confirmed = false;
                chooser.CloseRequested += answer => confirmed = answer;
                var recent = entry == "new recent";
                var command = recent ? chooser.OkRecent : chooser.OkExisting;
                if (recent)
                    chooser.SelectedRecentProject = chooser.RecentProjects.First();
                else
                    chooser.FileBrowser.FileName = path;
                command.Execute(null);
                if (command.ExecutionTask is { } opening)
                    await opening;
                return confirmed;
            }

            static bool No(SaveChangesViewModel save)
            {
                save.No();
                return true;
            }
        }
    }
}
