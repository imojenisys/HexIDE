using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using HexIDE.IDE;
using HexIDE.Themes;

namespace HexIDE.Forms.ViewModels.Options;

/// <summary>
/// Environment &#8594; Theme: IDE chrome theme selection. This is the one page that
/// previews live — picking a theme applies it immediately so the change is visible;
/// the shell reverts to the original theme on Cancel.
/// </summary>
public partial class ThemePageViewModel : ObservableObject, IOptionsPage
{
    private readonly ISettingsService _settings;
    private readonly IThemeService _themeService;
    private readonly ProfileThemeOption? _profileTheme;
    private bool _loading;
    private bool _themeChanged;

    public ThemePageViewModel(ISettingsService settings, IThemeService themeService)
    {
        _settings = settings;
        _themeService = themeService;
        if (themeService is ThemeService { ProfileThemeName: { } name })
            _profileTheme = new(name, themeService.AvailableThemes.Contains(name, StringComparer.OrdinalIgnoreCase));
        AvailableThemes = _profileTheme is null
            ? themeService.AvailableThemes
            : [.. themeService.AvailableThemes, _profileTheme];
        LoadFromSettings();
    }

    public string Title => "Theme";

    public IReadOnlyList<object> AvailableThemes { get; }

    [ObservableProperty] private object? _selectedTheme = "Classic";

    partial void OnSelectedThemeChanged(object? value)
    {
        // Only a genuine user change previews; loading the current value must not re-apply.
        if (_loading || value is null) return;
        _themeChanged = true;
        if (value is ProfileThemeOption && _themeService is ThemeService themes)
            themes.ApplyProfileTheme();
        else if (value is string name)
            _themeService.Apply(name);
    }

    public void LoadFromSettings()
    {
        _loading = true;
        SelectedTheme = _themeService is ThemeService { IsProfileThemeActive: true } ? _profileTheme
            : _profileTheme is not null || _themeService.ActiveTheme is "HighContrastLight" or "HighContrastDark"
                ? _themeService.ActiveTheme
                : _settings.ActiveTheme;
        _loading = false;
        _themeChanged = false;
    }

    public void SaveToSettings()
    {
        if (!_themeChanged) return;
        if (SelectedTheme is string name)
        {
            _settings.ActiveTheme = name;
            if (_settings is SettingsService settings) settings.RecordExplicitThemeChoice();
        }
        else if (SelectedTheme is ProfileThemeOption && _settings is SettingsService settings
            && _themeService is ThemeService themes)
        {
            if (settings.TryClearExplicitThemeChoice() || !settings.HasExplicitThemeChoice)
                themes.RefreshPlatformContrast();
            else
                themes.Apply(settings.ActiveTheme);
        }
    }

    // Setting SelectedTheme applies the default theme live (preview), reverted on Cancel.
    public void RestoreDefaults() => SelectedTheme = (object?)_profileTheme ?? SettingsDefaults.ActiveTheme;
}

// A profile can use any pack name, so its row has a different identity from a shipped or installed pack ID.
internal sealed record ProfileThemeOption(string Name, bool SharesName)
{
    public override string ToString() => Name;
}
