using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using AvaloniaEdit.Utils;
using HexIDE.Addins;
using HexIDE.Projects;
using HexIDE.Utils;
using HexIDE.IDE;
using HexIDE.Localization;
using CommunityToolkit.Mvvm.ComponentModel;
using PropertyChanged.SourceGenerator;

namespace HexIDE.Forms.ViewModels;

public partial class NewProjectViewModel : ObservableObject, IDialog
{
    private readonly IRecentProjectsService _recentProjectsService;
    private readonly ISettingsService _settingsService;
    private readonly ILocalizationService _localization;
    private readonly IWindowManager _windowManager;

    public string Title => _localization.GetString("Str.NewProject.Msg.Title");
    public bool CanResize => false;
    public event Action<bool>? CloseRequested;

    [Notify] private ProjectTemplateViewModel? selectedTemplate;
    [Notify] private int selectedTabIndex;
    [Notify] private RecentProjectEntryViewModel? selectedRecentProject;
    [Notify] private bool dontShowOnStartup;

    /// <summary>
    /// When the dialog closes with OK, this is set to a .vbp file path
    /// if the user chose "Existing" or "Recent" tab. Null means "New" tab.
    /// </summary>
    public string? ResultFilePath { get; private set; }
    internal Func<string, bool, Task<Func<Task>?>>? PrepareFile { get; set; }
    internal Func<Task>? OpenPreparedFile { get; private set; }
    private bool preparingFile;

    public bool HasNoTemplates => Templates.Count == 0;
    public bool HasNoInstalledTemplates { get; }

    public ObservableCollection<ProjectTemplateViewModel> Templates { get; } = new();
    public ObservableCollection<RecentProjectEntryViewModel> RecentProjects { get; } = new();
    public FileBrowserViewModel FileBrowser { get; }

    public DelegateCommand OkNew { get; }
    public DelegateCommand OkExisting { get; }
    public DelegateCommand OkRecent { get; }
    public DelegateCommand Cancel { get; }

    public NewProjectViewModel(IWindowManager windowManager, IRecentProjectsService recentProjectsService, ISettingsService settingsService, IProfileService profileService, ILocalizationService localization, AddinProjectTemplateService? addinProjectTemplateService = null)
        : this(windowManager, recentProjectsService, settingsService, profileService, localization,
            addinProjectTemplateService, new FileBrowserViewModel(localization))
    {
    }

    internal NewProjectViewModel(IWindowManager windowManager, IRecentProjectsService recentProjectsService,
        ISettingsService settingsService, IProfileService profileService, ILocalizationService localization,
        AddinProjectTemplateService? addinProjectTemplateService, FileBrowserViewModel fileBrowser)
    {
        _recentProjectsService = recentProjectsService;
        _settingsService = settingsService;
        _localization = localization;
        _windowManager = windowManager;
        FileBrowser = fileBrowser;
        HasNoInstalledTemplates = addinProjectTemplateService is { HasTemplates: false };
        DontShowOnStartup = !settingsService.PromptForProjectOnStartup;
        // New tab
        OkNew = new DelegateCommand(() =>
        {
            if (preparingFile)
                return;
            if (SelectedTemplate?.Supported == false)
            {
                windowManager.MessageBox(string.Format(_localization.GetString("Str.NewProject.Msg.VersionDoesNotSupport"), SelectedTemplate.DisplayName), Distribution.DisplayName, MessageBoxButtons.Ok, MessageBoxIcon.Information);
                return;
            }
            ResultFilePath = null;
            CloseRequested?.Invoke(true);
        }, () => SelectedTemplate != null);

        // Existing tab
        OkExisting = new DelegateCommand(async () =>
        {
            // A folder's name is where to look, not what to open.
            if (FileBrowser.ShowTypedFolder())
                return;
            var path = PrepareFile is null ? FileBrowser.ResolveSelectedFile() : FileBrowser.SelectedPath();
            if (path == null)
            {
                await windowManager.MessageBox(_localization.GetString("Str.NewProject.Msg.FileNotFound"), _localization.GetString("Str.NewProject.Msg.OpenProjectTitle"), MessageBoxButtons.Ok, MessageBoxIcon.Information);
                return;
            }
            await ChooseFile(path, fromRecent: false);
        }, () => !string.IsNullOrWhiteSpace(FileBrowser.FileName));

        // Recent tab
        OkRecent = new DelegateCommand(async () =>
        {
            if (SelectedRecentProject is { } entry)
                await ChooseFile(entry.FullPath, fromRecent: true);
        }, () => SelectedRecentProject != null);

        Cancel = new DelegateCommand(() => CloseRequested?.Invoke(false), () => true);

        // Populate templates
        Templates.AddRange(profileService.AvailableProjectTypes.Select(template => new ProjectTemplateViewModel(template, _localization)));
        if (addinProjectTemplateService is not null)
            Templates.AddRange(addinProjectTemplateService.Templates.Select(template => new ProjectTemplateViewModel(template)));
        SelectedTemplate = Templates.FirstOrDefault();

        // Populate recent projects
        foreach (var path in recentProjectsService.GetRecent())
            RecentProjects.Add(new RecentProjectEntryViewModel(path));

        // Wire file name changes to OkExisting can-execute
        FileBrowser.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(FileBrowser.FileName))
                OkExisting.RaiseCanExecutedChanged();
        };
    }

    private async Task ChooseFile(string path, bool fromRecent)
    {
        if (preparingFile)
            return;
        preparingFile = true;
        try
        {
            if (PrepareFile is { } prepare)
            {
                OpenPreparedFile = await prepare(path, fromRecent);
                if (OpenPreparedFile is null)
                {
                    if (fromRecent && !_recentProjectsService.GetRecent().Contains(path))
                    {
                        var entry = RecentProjects.FirstOrDefault(item => item.FullPath == path);
                        if (entry is not null)
                            RecentProjects.Remove(entry);
                    }
                    return;
                }
            }
            ResultFilePath = path;
            CloseRequested?.Invoke(true);
        }
        finally
        {
            preparingFile = false;
        }
    }

    private void OnSelectedTemplateChanged()
    {
        OkNew.RaiseCanExecutedChanged();
    }

    private void OnSelectedTabIndexChanged()
    {
        if (SelectedTabIndex == 1)
            FileBrowser.Show();
    }

    private void OnSelectedRecentProjectChanged()
    {
        OkRecent.RaiseCanExecutedChanged();
    }

    private void OnDontShowOnStartupChanged()
    {
        _settingsService.PromptForProjectOnStartup = !DontShowOnStartup;
        if (_settingsService.Save() is { } failure)
            _ = SaveFailureNotifications.ShowAsync(_windowManager, _localization, "Str.SaveFailure.Options",
                failure.Path, failure.Reason);
    }
}
