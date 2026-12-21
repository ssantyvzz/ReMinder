using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed class ImportOptionsViewModel : ViewModelBase
{
    private bool _isReplace;   // Merge is the default: it never deletes anything
    private bool _restoreSettings;

    public ImportOptionsViewModel(ImportPreview preview)
    {
        HasSettings = preview.HasSettings;
        Summary = LocalizationService.Format("Import_Summary",
            preview.ReminderCount,
            preview.ExportedAtUtc.ToLocalTime().DateTime,
            string.IsNullOrWhiteSpace(preview.AppVersion) ? "?" : preview.AppVersion);
        ConfirmCommand = new RelayCommand(Confirm);
    }

    public event Action? Confirmed;

    public ImportOptions? Result { get; private set; }
    public string Summary { get; }
    public bool HasSettings { get; }
    public ICommand ConfirmCommand { get; }

    public bool IsReplace
    {
        get => _isReplace;
        set
        {
            if (!Set(ref _isReplace, value)) return;
            OnPropertyChanged(nameof(IsMerge));
            OnPropertyChanged(nameof(CanRestoreSettings));
        }
    }

    public bool IsMerge
    {
        get => !_isReplace;
        set => IsReplace = !value;
    }

    public bool RestoreSettings
    {
        get => _restoreSettings;
        set => Set(ref _restoreSettings, value);
    }

    public bool CanRestoreSettings => IsReplace && HasSettings;

    private void Confirm()
    {
        Result = new ImportOptions(
            IsReplace ? ImportMode.Replace : ImportMode.Merge,
            IsReplace && HasSettings && RestoreSettings);
        Confirmed?.Invoke();
    }
}