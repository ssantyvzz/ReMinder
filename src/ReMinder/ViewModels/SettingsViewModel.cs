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
    private readonly BackupService _backup;
    private Func<string>? _status;
    private bool _statusIsError;

    public SettingsViewModel(MainViewModel main, StorageService storage, BackupService backup)
    {
        _main = main;
        _storage = storage;
        _backup = backup;
        SaveNowCommand = new RelayCommand(() => SetStatus(_main.SaveData() ? "Settings_Saved" : null));
        ReloadCommand = new RelayCommand(() => SetStatus(_main.ReloadData() ? "Settings_Reloaded" : null));
        OpenFolderCommand = new RelayCommand(OpenFolder);
        ExportBackupCommand = new RelayCommand(ExportBackup);
        ImportBackupCommand = new RelayCommand(ImportBackup);
        LocalizationService.Instance.LanguageChanged += OnLanguageChanged;
        _main.PropertyChanged += OnMainChanged;
    }

    // Set by the view, so the view model never creates dialogs
    public Func<string, string?> PickExportFile { get; set; } = _ => null;
    public Func<string?> PickImportFile { get; set; } = () => null;
    public Func<ImportPreview, ImportOptions?> AskImportOptions { get; set; } = _ => null;

    public ICommand SaveNowCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand ExportBackupCommand { get; }
    public ICommand ImportBackupCommand { get; }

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

    public bool IsMuted
    {
        get => _main.IsMuted;
        set
        {
            if (value == _main.IsMuted) return;
            if (value) _main.Mute(null);
            else _main.Unmute();
        }
    }

    public string MuteText => _main.MuteText;

    public string DataFolder => _storage.DataFolder;

    public string Version => LocalizationService.Format("Settings_Version",
        Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
            .InformationalVersion.Split('+')[0] ?? "?");

    public string Status => _status?.Invoke() ?? string.Empty;
    public bool StatusIsError => _statusIsError;

    // The setting stays applied for this session even if it cannot be written
    private void Persist(AppSettings settings)
    {
        _main.Settings = settings;
        _main.Try(() => _storage.SaveSettings(settings));
    }

    private void SetStatus(string? key) =>
        SetStatus(key is null ? null : () => LocalizationService.Get(key), isError: false);

    // The text is a function so it follows the language if it changes while it is visible
    private void SetStatus(Func<string>? text, bool isError)
    {
        _status = text;
        _statusIsError = isError;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusIsError));
    }

    private void ExportBackup()
    {
        var path = PickExportFile(BackupService.SuggestedFileName(DateTime.Now));
        if (path is null) return;

        try
        {
            _backup.Export(path, _main.Reminders.Select(r => r.Config).ToList(), _main.Settings);
            SetStatus("Backup_Exported");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var reason = ex.Message;
            SetStatus(() => LocalizationService.Format("Backup_ExportFailed", reason), isError: true);
        }
    }

    private void ImportBackup()
    {
        var path = PickImportFile();
        if (path is null) return;

        BackupPayload backup;
        try
        {
            backup = _backup.Read(path); // validates everything before any live data changes
        }
        catch (BackupException ex)
        {
            var key = ex.ResourceKey;
            SetStatus(() => LocalizationService.Get(key), isError: true);
            return;
        }

        var preview = new ImportPreview(backup.ExportedAtUtc, backup.AppVersion,
            backup.Reminders.Count, backup.Settings is not null);
        if (AskImportOptions(preview) is not { } options) return;

        if (_main.ApplyBackup(backup, options.Mode) is not { } result)
        {
            SetStatus(null); // the save error was already reported by the main view model
            return;
        }

        if (options is { Mode: ImportMode.Replace, RestoreSettings: true } && backup.Settings is { } settings)
            RestoreSettings(settings);

        SetStatus(() => DescribeImport(result), isError: false);
    }

    private void RestoreSettings(AppSettings settings)
    {
        LocalizationService.Instance.SetLanguage(settings.Language); // null follows the system language
        ThemeService.Apply(settings.Theme);
        Persist(settings);
        OnPropertyChanged(nameof(LanguageIndex));
        OnPropertyChanged(nameof(Theme));
    }

    private static string DescribeImport(ImportResult result)
    {
        if (result is { Imported: 0, Expired: 0, Skipped: > 0 }) return LocalizationService.Get("Backup_NothingNew");

        var text = result.Imported == 1
            ? LocalizationService.Get("Backup_ImportedOne")
            : LocalizationService.Format("Backup_ImportedMany", result.Imported);
        if (result.Skipped > 0) text = $"{text} {LocalizationService.Format("Backup_Skipped", result.Skipped)}";
        if (result.Expired > 0) text = $"{text} {LocalizationService.Format("Backup_Expired", result.Expired)}";
        return text;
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
        if (e.PropertyName is nameof(IsMuted) or nameof(MuteText)) OnPropertyChanged(e.PropertyName);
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