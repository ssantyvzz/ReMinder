using System.Globalization;
using System.Windows.Input;
using ReMinder.Models;

namespace ReMinder.ViewModels;

public sealed class ReminderItemViewModel : ViewModelBase
{
    private readonly Func<ReminderConfig, bool> _trySave;

    public ReminderItemViewModel(ReminderConfig config, Func<ReminderConfig, bool> trySave,
        Action<ReminderItemViewModel> edit, Action<ReminderItemViewModel> delete)
    {
        Config = config;
        _trySave = trySave;
        EditCommand = new RelayCommand(() => edit(this));
        DeleteCommand = new RelayCommand(() => delete(this));
    }

    public ReminderConfig Config { get; private set; }
    public ICommand EditCommand { get; }
    public ICommand DeleteCommand { get; }

    public string Name => Config.Name;
    public string Title => Config.Title;
    public string Recurrence => Describe(Config);
    public string Status => Config.IsEnabled ? "Countdown not available yet" : "Paused";

    public bool IsEnabled
    {
        get => Config.IsEnabled;
        set
        {
            if (value == Config.IsEnabled) return;
            var updated = Config with { IsEnabled = value };
            if (_trySave(updated)) Config = updated;
            OnPropertyChanged(); // also reverts the switch when saving fails
            OnPropertyChanged(nameof(Status));
        }
    }

    private static string Describe(ReminderConfig c)
    {
        var time = c.TimeOfDay.ToString("HH:mm", CultureInfo.InvariantCulture);
        var hours = (int)c.Interval.TotalHours;
        var minutes = c.Interval.Minutes;
        var text = c.ScheduleType switch
        {
            ScheduleType.HourlyAtMinute => $"Every hour at :{c.MinuteOfHour:00}",
            ScheduleType.DailyAtTime => $"Daily at {time}",
            ScheduleType.Interval when hours == 0 => $"Every {minutes}m",
            ScheduleType.Interval when minutes == 0 => $"Every {hours}h",
            ScheduleType.Interval => $"Every {hours}h {minutes}m",
            ScheduleType.Weekly when c.WeekInterval == 1 => $"Every week on {c.DayOfWeek} at {time}",
            ScheduleType.Weekly => $"Every {c.WeekInterval} weeks on {c.DayOfWeek} at {time}",
            _ => "Unknown schedule"
        };
        return c.RequiresManualAck ? $"{text} • Manual Confirmation" : text;
    }
}
