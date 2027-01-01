using Avalonia.Threading;
using HexIDE.Bookmarks;
using HexIDE.Debugging;
using HexIDE.IDE;
using HexIDE.Infrastructure;
using HexIDE.Localization;
using HexIDE.Sidecar;
using HexIDE.Tools.TranslationEditor;

namespace HexIDE.Tests;

public sealed class PersonalSaveFailureTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("hexide-save-8654-");
    private readonly EventBus _events = new();
    private readonly IWindowManager _windows = Substitute.For<IWindowManager>();
    private readonly IStatusBarService _status = Substitute.For<IStatusBarService>();
    private readonly SaveFailureNotifications _notices;

    public PersonalSaveFailureTests()
    {
        var localization = Substitute.For<ILocalizationService>();
        localization.GetString("Str.SaveFailure.Changes").Returns("Couldn't save {0}: {1}");
        _notices = new SaveFailureNotifications(_events, _windows, localization, _status);
    }

    public static bool CanTestSavePermissions => OperatingSystem.IsWindows() || Environment.UserName != "root";

    [AvaloniaTheory(Skip = "Root can write into a read-only folder on Unix.", SkipUnless = nameof(CanTestSavePermissions))]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task TranslationSaveReportsOncePerFileUntilItSucceeds(bool heldOpen, bool reset)
    {
        const string key = "Str.Menu.File";
        var translations = new UserTranslationsService(_directory.FullName) { SaveEvents = _events };
        var path = Path.Combine(_directory.FullName, "de.json");
        translations.SetOverride("de", key, "Datei");
        var original = File.ReadAllText(path);
        var editor = new TranslationEditorViewModel(new LocalizationService(userTranslations: translations), translations, _windows);
        editor.ToLanguage = editor.ToLanguages.Single(language => language.Id == "de");
        var row = editor.Rows.Single(entry => entry.Key == key);
        var otherPath = Path.Combine(_directory.FullName, "fr.json");
        Directory.CreateDirectory(otherPath);

        await Block(path, heldOpen, () =>
        {
            Change();
            Change();
            if (reset)
                translations.GetOverrides("de").Should().BeEmpty();
            else
            {
                row.ToValue.Should().Be("Meine Datei 2");
                translations.GetOverrides("de")[key].Should().Be(row.ToValue);
            }
            BoxMessages().Should().ContainSingle().Which.Should().Contain(path).And.NotEndWith(": ");
            translations.SetOverride("fr", key, "Fichier");
            Dispatcher.UIThread.RunJobs();
            BoxMessages().Should().HaveCount(2).And.Contain(message => message.Contains(otherPath));
            return Task.CompletedTask;
        });
        File.ReadAllText(path).Should().Be(original);

        Change();
        File.Exists(path).Should().Be(!reset);
        if (reset)
            translations.SetOverride("de", key, "Datei");
        else
            new UserTranslationsService(_directory.FullName).GetOverrides("de")[key].Should().Be(row.ToValue);
        await Block(path, heldOpen, () =>
        {
            Change();
            BoxMessages().Count(message => message.Contains(path)).Should().Be(2);
            return Task.CompletedTask;
        });

        void Change()
        {
            if (reset) translations.ResetAll("de");
            else row.ToValue = row.ToValue == "Meine Datei" ? "Meine Datei 2" : "Meine Datei";
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Vb6Format]
    [AvaloniaTheory(Skip = "Root can write into a read-only folder on Unix.", SkipUnless = nameof(CanTestSavePermissions))]
    [InlineData("sidecar", false)]
    [InlineData("sidecar", true)]
    [InlineData("run", false)]
    [InlineData("run", true)]
    public async Task SidecarAndRunRecordFailuresUseTheStatusBarUntilAWriteWorks(string store, bool heldOpen)
    {
        var project = TestHelpers.CreateProject("P");
        var module = new ModuleDefinition(project, "Code", ModuleKind.StandardModule);
        project.AddModule(module);
        project.AbsolutePath = Path.Combine(_directory.FullName, "P.vbp");
        var document = DocumentIdentity.For(module);
        var bookmarks = new BookmarkService();
        var breakpoints = new BreakpointService();
        TaskCompletionSource debounce = new();
        var sidecars = new UserSidecarService(bookmarks, breakpoints, Substitute.For<IProjectManager>())
        {
            Debounce = token => debounce.Task.WaitAsync(token),
            SaveEvents = _events,
        };
        var records = new ProjectRunRecords(_directory.FullName) { SaveEvents = _events };
        var choices = new RunChoiceStore(records);
        var path = Path.Combine(_directory.FullName, store == "sidecar" ? "P.user.hexproj"
            : ProjectRunRecords.Key(project.AbsolutePath) + ".json");
        await sidecars.LoadAsync(project);
        await Change(1);
        var original = File.ReadAllText(path);

        await Block(path, heldOpen, async () =>
        {
            await Change(2);
            await Change(3);
            StatusMessages().Should().ContainSingle().Which.Should().Contain(path).And.NotEndWith(": ");
            BoxMessages().Should().BeEmpty();
            if (store == "sidecar")
                bookmarks.GetBookmarks(document).Should().Equal(3);
            else
                choices.Get(project).Should().Be("choice 3");
        });
        File.ReadAllText(path).Should().Be(original);

        await Change(4);
        File.ReadAllText(path).Should().NotBe(original);
        await Block(path, heldOpen, async () =>
        {
            await Change(5);
            StatusMessages().Should().HaveCount(2);
        });

        async Task Change(int value)
        {
            if (store == "sidecar")
            {
                bookmarks.SetBookmarks(document, [value]);
                breakpoints.Toggle(document, value);
                debounce.SetResult();
                await sidecars.SettledAsync();
                debounce = new TaskCompletionSource();
            }
            else
                choices.Set(project, "choice " + value);
            Dispatcher.UIThread.RunJobs();
        }
    }

    [Vb6Format]
    [AvaloniaFact]
    public async Task FailedWritesWhileClosingStayQuietIncludingAnAlreadyQueuedNotice()
    {
        var translations = new UserTranslationsService(_directory.FullName) { SaveEvents = _events };
        var records = new ProjectRunRecords(_directory.FullName) { SaveEvents = _events };
        var project = TestHelpers.CreateProject("P");
        project.AbsolutePath = Path.Combine(_directory.FullName, "P.vbp");
        var bookmarks = new BookmarkService();
        var sidecars = new UserSidecarService(bookmarks, new BreakpointService(), Substitute.For<IProjectManager>())
        {
            Debounce = token => Task.Delay(Timeout.Infinite, token),
            SaveEvents = _events,
        };
        var module = new ModuleDefinition(project, "Code", ModuleKind.StandardModule);
        project.AddModule(module);
        await sidecars.LoadAsync(project);
        Directory.CreateDirectory(Path.Combine(_directory.FullName, "de.json"));
        Directory.CreateDirectory(Path.Combine(_directory.FullName, "P.user.hexproj"));
        Directory.CreateDirectory(Path.Combine(_directory.FullName, ProjectRunRecords.Key(project.AbsolutePath) + ".json"));

        translations.SetOverride("de", "Str.Menu.File", "Datei");
        var projects = Substitute.For<IProjectService>();
        string[]? boxesDuringClose = null;
        string[]? statusDuringClose = null;
        projects.UnloadAllProjects(closingIde: true).Returns(async _ =>
        {
            records.SetRunWith(project.AbsolutePath, "choice");
            bookmarks.SetBookmarks(DocumentIdentity.For(module), [1]);
            sidecars.FlushAll();
            Dispatcher.UIThread.RunJobs();
            boxesDuringClose = BoxMessages().ToArray();
            statusDuringClose = StatusMessages().ToArray();
            await sidecars.SettledAsync();
            throw new OperationCanceledException();
        });
        var closed = false;
        await MainWindowClose.ConfirmThenCloseAsync(Substitute.For<IProjectRunnerService>(), projects, () => false,
            () => Task.CompletedTask, false, () => closed = true, _notices);
        closed.Should().BeFalse();
        boxesDuringClose.Should().NotBeNull().And.BeEmpty();
        statusDuringClose.Should().NotBeNull().And.BeEmpty();

        translations.SetOverride("de", "Str.Menu.File", "Datei");
        records.SetRunWith(project.AbsolutePath, "choice");
        await sidecars.SaveAsync(project);
        Dispatcher.UIThread.RunJobs();
        BoxMessages().Should().ContainSingle();
        StatusMessages().Should().ContainSingle("both failures belong to the same project");

        var otherProject = Path.Combine(_directory.FullName, "Q.vbp");
        Directory.CreateDirectory(Path.Combine(_directory.FullName, ProjectRunRecords.Key(otherProject) + ".json"));
        records.SetRunWith(otherProject, "choice");
        Dispatcher.UIThread.RunJobs();
        StatusMessages().Should().HaveCount(2, "another project can show its own failure");
    }

    [Vb6Format]
    [AvaloniaFact]
    public async Task RecoveryLeavesSettingsAndTranslationsUnwrittenAndSavesWhatBelongsToTheProject()
    {
        var previous = Static.IsRecoveryMode;
        Static.IsRecoveryMode = true;
        try
        {
            var settings = new SettingsService(Path.Combine(_directory.FullName, "settings.json")) { TabWidth = 9 };
            settings.Save();
            var translations = new UserTranslationsService(_directory.FullName) { SaveEvents = _events };
            translations.SetOverride("de", "Str.Menu.File", "Datei");
            var records = new ProjectRunRecords(_directory.FullName) { SaveEvents = _events };
            var project = TestHelpers.CreateProject("P");
            project.AbsolutePath = Path.Combine(_directory.FullName, "P.vbp");
            records.SetRunWith(project.AbsolutePath, "choice");
            var module = new ModuleDefinition(project, "Code", ModuleKind.StandardModule);
            project.AddModule(module);
            var bookmarks = new BookmarkService();
            var sidecars = new UserSidecarService(bookmarks, new BreakpointService(), Substitute.For<IProjectManager>()) { SaveEvents = _events };
            await sidecars.LoadAsync(project);
            bookmarks.SetBookmarks(DocumentIdentity.For(module), [1]);
            sidecars.FlushAll();
            await sidecars.SettledAsync();
            Dispatcher.UIThread.RunJobs();

            _directory.GetFileSystemInfos().Select(entry => entry.Name).Should()
                .BeEquivalentTo("P.user.hexproj", ProjectRunRecords.Key(project.AbsolutePath) + ".json");
            settings.TabWidth.Should().Be(9);
            translations.GetOverrides("de")["Str.Menu.File"].Should().Be("Datei");
            records.RunWith(project.AbsolutePath).Should().Be("choice");
            bookmarks.GetBookmarks(DocumentIdentity.For(module)).Should().Equal(1);
            BoxMessages().Should().BeEmpty();
            StatusMessages().Should().BeEmpty();
        }
        finally { Static.IsRecoveryMode = previous; }
    }

    private IEnumerable<string> BoxMessages() => _windows.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IWindowManager.MessageBox))
        .Select(call => (string)call.GetArguments()[0]!);

    private IEnumerable<string> StatusMessages() => _status.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(IStatusBarService.SetTemporaryMessage))
        .Select(call => (string)call.GetArguments()[0]!);

    private static async Task Block(string path, bool heldOpen, Func<Task> whileBlocked)
    {
        if (heldOpen)
        {
            using var hold = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            await whileBlocked();
        }
        else if (OperatingSystem.IsWindows())
        {
            File.SetAttributes(path, FileAttributes.ReadOnly);
            try { await whileBlocked(); }
            finally { File.SetAttributes(path, FileAttributes.Normal); }
        }
        else
        {
            var folder = Path.GetDirectoryName(path)!;
            var mode = File.GetUnixFileMode(folder);
            File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            try { await whileBlocked(); }
            finally { File.SetUnixFileMode(folder, mode); }
        }
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
