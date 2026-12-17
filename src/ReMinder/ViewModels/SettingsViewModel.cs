using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

/// <summary>Changes apply and persist immediately. Dispose when the window closes.</summary>
public sealed class SettingsViewModel : ViewModelBase, IDisposable
{
    private readonly MainViewModel _main;
    private readonly StorageService _storage;
    private string? _statusKey;

    public SettingsViewModel(MainViewModel main, StorageService storage)
    {
        _main = main;
        _storage = storage;
        SaveNowCommand = new RelayCommand(() => SetStatus(_main.SaveData() ? "Settings_Saved" : null));
        ReloadCommand = new RelayCommand(() => SetStatus(_main.ReloadData() ? "Settings_Reloaded" : null));
        OpenFolderCommand = new RelayCommand(OpenFolder);
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        _main.PropertyChanged += OnMainChanged;
    }

    public ICommand SaveNowCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand OpenFolderCommand { get; }

    public IReadOnlyList<LocalizedOption<AppTheme>> Themes { get; } =
    [
        new(AppTheme.System, "Theme_System"),
        new(AppTheme.Dark, "Theme_Dark"),
        new(AppTheme.Light, "Theme_Light")
    ];

    // 0 = English, 1 = Español
    public int LanguageIndex
    {
        get => LocalizationService.Instance.Language == LocalizationService.Spanish ? 1 : 0;
        set
        {
            if (value < 0 || value == LanguageIndex) return;
            var language = value == 1 ? LocalizationService.Spanish : LocalizationService.English;
            LocalizationService.Instance.SetLanguage(language);
            Persist(_main.Settings with { Language = language });
        }
    }

    public AppTheme Theme
    {
        get => _main.Settings.Theme;
        set
        {
            if (value == Theme) return;
            ThemeService.Apply(value);
            Persist(_main.Settings with { Theme = value });
            OnPropertyChanged();
        }
    }

    public bool StartWithWindows
    {
        get => _main.StartWithWindows;
        set => _main.StartWithWindows = value;
    }

    public string DataFolder => _storage.DataFolder;

    public string Version => LocalizationService.Format("Settings_Version",
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "?");

    public string Status => _statusKey is null ? string.Empty : LocalizationService.Get(_statusKey);

    // The setting stays applied for this session even if it cannot be written
    private void Persist(AppSettings settings)
    {
        _main.Settings = settings;
        _main.Try(() => _storage.SaveSettings(settings));
    }

    private void SetStatus(string? key)
    {
        _statusKey = key;
        OnPropertyChanged(nameof(Status));
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            using var process = Process.Start(new ProcessStartInfo(DataFolder) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException)
        {
            SetStatus("Settings_FolderFailed");
        }
    }

    private void OnMainChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.StartWithWindows)) OnPropertyChanged(nameof(StartWithWindows));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        foreach (var theme in Themes) theme.Refresh();
        OnPropertyChanged(nameof(Version));
        OnPropertyChanged(nameof(Status));
    }

    public void Dispose()
    {
        LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        _main.PropertyChanged -= OnMainChanged;
    }
}
