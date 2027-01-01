using System;
using System.Text.Json;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HexIDE.IDE;
using HexIDE.Localization;
using HexIDE.Lsp;
using Serilog;

namespace HexIDE.Forms.ViewModels.Options;

public sealed partial class AddinServerSettingsViewModel : ObservableObject, IDisposable
{
    private readonly AddinServerConnection _connection;
    private readonly ISettingsService _settings;
    private readonly ILocalizationService _localization;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private bool _disposed;
    private readonly Dispatcher _dispatcher;

    public AddinServerSettingsViewModel(string name, AddinServerConnection connection, ISettingsService settings)
        : this(name, connection, settings, new LocalizationService())
    {
    }

    internal AddinServerSettingsViewModel(string name, AddinServerConnection connection, ISettingsService settings,
        ILocalizationService localization)
    {
        _dispatcher = Dispatcher.UIThread;
        Name = name;
        _connection = connection;
        _settings = settings;
        _localization = localization;
        _settings.PropertyChanged += OnSettingsChanged;
    }

    public string Name { get; }
    public string Json => _connection.GetSettings() is { } value ? JsonSerializer.Serialize(value, JsonOptions) : "";
    public bool IsNone => _connection.GetSettings() is null;
    public bool IsDefault => !CanReset && !IsNone;
    public bool CanReset => _settings.HasLanguageServerSettings(_connection.Id);
    [ObservableProperty] private string? _resetError;

    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != "LanguageServerSettings") return;
        if (_dispatcher.CheckAccess()) Refresh();
        else _dispatcher.Post(Refresh);
    }

    private void Refresh()
    {
        if (_disposed) return;
        OnPropertyChanged(nameof(Json));
        OnPropertyChanged(nameof(IsNone));
        OnPropertyChanged(nameof(IsDefault));
        OnPropertyChanged(nameof(CanReset));
        ResetCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanReset))]
    private async Task Reset()
    {
        ResetError = null;
        try { await _connection.ResetSettingsAsync(); }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not reset the settings for {Server}", _connection.Id);
            ResetError = string.Format(_localization.GetString("Str.Options.Addin.ServerSettingsResetFailed"), Name, ex.Message);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _settings.PropertyChanged -= OnSettingsChanged;
    }
}
