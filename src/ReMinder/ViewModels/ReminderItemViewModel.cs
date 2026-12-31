using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed partial class ReminderItemViewModel : ViewModelBase
{
    private readonly Func<ReminderConfig, bool> _trySave;

    public ReminderItemViewModel(ReminderConfig config, Func<ReminderConfig, bool> trySave,
        Action<ReminderItemViewModel> edit, Action<ReminderItemViewModel> delete,
        Action<Guid> confirm)
    {
        Config = config;
        _trySave = trySave;
        EditCommand = new RelayCommand(() => edit(this));
        DeleteCommand = new RelayCommand(() => delete(this));
        ConfirmCommand = new RelayCommand(() => confirm(Config.Id));
    }

    public ReminderConfig Config { get; private set; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ConfirmCommand { get; }

    private string _countdown = string.Empty;
    private bool _isWaiting;

    public string Countdown { get => _countdown; private set => Set(ref _countdown, value); }
    public bool IsWaiting { get => _isWaiting; private set => Set(ref _isWaiting, value); }

    public void Refresh(ReminderState? state, DateTimeOffset nowUtc)
    {
        Countdown = CountdownFormatter.Format(Config, state, nowUtc);
        IsWaiting = Config.IsEnabled && state?.Status == ReminderStatus.WaitingConfirmation;
        UpdateDashboard(state);
    }

    public string Name => Config.Name;
    public string Title => Config.Title;
    public string Recurrence => RecurrenceFormatter.Format(Config);
    public bool IsOneTime => Config.ScheduleType == ScheduleType.OneTime;
    public string ConfirmLabel => LocalizationService.Get(IsOneTime ? "Card_ConfirmOnce" : "Card_Confirm");
    public string ToggleName => $"{LocalizationService.Get("Card_Toggle")}: {Config.Name}";

    public void RefreshLanguage()
    {
        OnPropertyChanged(nameof(Recurrence));
        OnPropertyChanged(nameof(ToggleName));
        OnPropertyChanged(nameof(ConfirmLabel));
    }

    public bool IsEnabled
    {
        get => Config.IsEnabled;
        set
        {
            if (value == Config.IsEnabled) return;
            var updated = Config with { IsEnabled = value };
            if (_trySave(updated)) Config = updated;
            OnPropertyChanged(); // also reverts the switch when saving fails
        }
    }
}
