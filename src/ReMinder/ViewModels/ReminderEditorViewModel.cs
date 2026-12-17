using System.IO;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed record Option<T>(T Value, string Label);

public sealed class ReminderEditorViewModel : ViewModelBase
{
    private readonly ReminderConfig _original;
    private ScheduleType _scheduleType;
    private string? _iconPath;
    private string? _soundPath;
    private string _error = string.Empty;

    public ReminderEditorViewModel(ReminderConfig? config, AudioPlayerService audio,
        Func<string, string?> pickFile, Action<ReminderConfig> testNotification)
    {
        IsNew = config is null;
        _original = config ?? new ReminderConfig
        {
            ScheduleType = ScheduleType.Interval,
            Interval = TimeSpan.FromHours(1),
            TimeOfDay = new TimeOnly(9, 0),
            DayOfWeek = DayOfWeek.Monday
        };
        var c = _original;
        _scheduleType = c.ScheduleType;
        (Name, Title, Message, LaunchUri) = (c.Name, c.Title, c.Message, c.LaunchUri ?? "");
        (MinuteOfHour, Hour, Minute) = (c.MinuteOfHour, c.TimeOfDay.Hour, c.TimeOfDay.Minute);
        IntervalHours = ((int)c.Interval.TotalHours).ToString();
        IntervalMinutes = c.Interval.Minutes.ToString();
        WeekInterval = c.WeekInterval.ToString();
        (DayOfWeek, RequiresManualAck, MissedPolicy) = (c.DayOfWeek, c.RequiresManualAck, c.MissedPolicy);
        (_iconPath, _soundPath) = (c.IconPath, c.SoundPath);

        var start = c.StartAt?.ToLocalTime().DateTime;
        HasStartAt = start is not null;
        StartDate = start?.Date ?? DateTime.Today;
        (StartHour, StartMinute) = (start?.Hour ?? 9, start?.Minute ?? 0);

        PickIconCommand = new RelayCommand(() =>
            IconPath = pickFile($"{LocalizationService.Get("Editor_ImageFilter")} (*.png;*.jpg;*.ico)|*.png;*.jpg;*.ico") ?? IconPath);
        ClearIconCommand = new RelayCommand(() => IconPath = null);
        PickSoundCommand = new RelayCommand(() =>
            SoundPath = pickFile($"{LocalizationService.Get("Editor_SoundFilter")} (*.wav)|*.wav") ?? SoundPath);
        ClearSoundCommand = new RelayCommand(() => { audio.Stop(); SoundPath = null; });
        TestSoundCommand = new RelayCommand(() => Error = audio.TryPlay(SoundPath) ?? "");
        TestNotificationCommand = new RelayCommand(() => testNotification(_original with
        {
            Name = Name.Trim(), Title = Title.Trim(), Message = Message.Trim(),
            LaunchUri = string.IsNullOrWhiteSpace(LaunchUri) ? null : LaunchUri.Trim(),
            RequiresManualAck = RequiresManualAck,
            IconPath = IconPath, SoundPath = SoundPath
        }));
        SaveCommand = new RelayCommand(Save);
    }

    public event Action? Saved;
    public ReminderConfig? Result { get; private set; }

    public bool IsNew { get; }
    public string WindowTitle => LocalizationService.Get(IsNew ? "Editor_New" : "Editor_Edit");

    public string Name { get; set; }
    public string Title { get; set; }
    public string Message { get; set; }
    public string LaunchUri { get; set; }
    public int MinuteOfHour { get; set; }
    public int Hour { get; set; }
    public int Minute { get; set; }
    public string IntervalHours { get; set; }
    public string IntervalMinutes { get; set; }
    public string WeekInterval { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public bool RequiresManualAck { get; set; }
    public MissedPolicy MissedPolicy { get; set; }

    public bool HasStartAt { get; set; }
    public DateTime? StartDate { get; set; }
    public int StartHour { get; set; }
    public int StartMinute { get; set; }

    public ScheduleType ScheduleType
    {
        get => _scheduleType;
        set
        {
            if (!Set(ref _scheduleType, value)) return;
            OnPropertyChanged(nameof(IsHourly));
            OnPropertyChanged(nameof(IsInterval));
            OnPropertyChanged(nameof(IsWeekly));
            OnPropertyChanged(nameof(HasTime));
        }
    }

    public bool IsHourly => ScheduleType == ScheduleType.HourlyAtMinute;
    public bool IsInterval => ScheduleType == ScheduleType.Interval;
    public bool IsWeekly => ScheduleType == ScheduleType.Weekly;
    public bool HasTime => ScheduleType is ScheduleType.DailyAtTime or ScheduleType.Weekly;

    public string? IconPath
    {
        get => _iconPath;
        set { if (Set(ref _iconPath, value)) OnPropertyChanged(nameof(IconName)); }
    }

    public string? SoundPath
    {
        get => _soundPath;
        set { if (Set(ref _soundPath, value)) OnPropertyChanged(nameof(SoundName)); }
    }

    public string IconName => Path.GetFileName(IconPath) is { Length: > 0 } n ? n : LocalizationService.Get("Editor_NoImage");
    public string SoundName => Path.GetFileName(SoundPath) is { Length: > 0 } n ? n : LocalizationService.Get("Editor_NoSound");

    public string Error { get => _error; private set => Set(ref _error, value); }

    public IReadOnlyList<int> Hours { get; } = Enumerable.Range(0, 24).ToList();
    public IReadOnlyList<int> Minutes { get; } = Enumerable.Range(0, 60).ToList();
    public IReadOnlyList<Option<DayOfWeek>> Days { get; } = Enum.GetValues<DayOfWeek>().Select(day =>
    {
        var culture = LocalizationService.Instance.Culture;
        return new Option<DayOfWeek>(day, culture.TextInfo.ToTitleCase(culture.DateTimeFormat.GetDayName(day)));
    }).ToList();
    public IReadOnlyList<Option<ScheduleType>> ScheduleTypes { get; } =
    [
        new(ScheduleType.HourlyAtMinute, LocalizationService.Get("Schedule_Hourly")),
        new(ScheduleType.DailyAtTime, LocalizationService.Get("Schedule_Daily")),
        new(ScheduleType.Interval, LocalizationService.Get("Schedule_Interval")),
        new(ScheduleType.Weekly, LocalizationService.Get("Schedule_Weekly"))
    ];
    public IReadOnlyList<Option<MissedPolicy>> MissedPolicies { get; } =
    [
        new(MissedPolicy.FireImmediately, LocalizationService.Get("Missed_Fire")),
        new(MissedPolicy.SkipToNext, LocalizationService.Get("Missed_Skip"))
    ];

    public ICommand PickIconCommand { get; }
    public ICommand ClearIconCommand { get; }
    public ICommand PickSoundCommand { get; }
    public ICommand ClearSoundCommand { get; }
    public ICommand TestSoundCommand { get; }
    public ICommand TestNotificationCommand { get; }
    public ICommand SaveCommand { get; }

    private void Save()
    {
        var interval = _original.Interval;
        var weeks = _original.WeekInterval;
        var uri = LaunchUri.Trim();

        if (string.IsNullOrWhiteSpace(Name)) { Error = LocalizationService.Get("Validation_Name"); return; }
        if (IsInterval)
        {
            if (!int.TryParse(IntervalHours, out var h) || h is < 0 or > 999 ||
                !int.TryParse(IntervalMinutes, out var m) || m is < 0 or > 59)
            { Error = LocalizationService.Get("Validation_Interval"); return; }
            if (h == 0 && m == 0) { Error = LocalizationService.Get("Validation_IntervalZero"); return; }
            interval = new TimeSpan(h, m, 0);
        }
        if (IsWeekly && (!int.TryParse(WeekInterval, out weeks) || weeks is < 1 or > 52))
        { Error = LocalizationService.Get("Validation_Weeks"); return; }
        if (uri.Length > 0 && !Uri.TryCreate(uri, UriKind.Absolute, out _))
        { Error = LocalizationService.Get("Validation_Uri"); return; }

        DateTimeOffset? startAt = null;
        if (HasStartAt)
        {
            if (StartDate is not { } date) { Error = LocalizationService.Get("Validation_StartDate"); return; }
            var local = date.Date.AddHours(StartHour).AddMinutes(StartMinute);
            if (TimeZoneInfo.Local.IsInvalidTime(local)) local = local.AddHours(1); // skipped by DST
            startAt = new DateTimeOffset(local);
        }

        Result = _original with
        {
            Name = Name.Trim(), Title = Title.Trim(), Message = Message.Trim(),
            LaunchUri = uri.Length > 0 ? uri : null,
            ScheduleType = ScheduleType, StartAt = startAt, MinuteOfHour = MinuteOfHour,
            TimeOfDay = new TimeOnly(Hour, Minute), Interval = interval,
            WeekInterval = weeks, DayOfWeek = DayOfWeek,
            RequiresManualAck = RequiresManualAck, MissedPolicy = MissedPolicy,
            IconPath = IconPath, SoundPath = SoundPath
        };
        Saved?.Invoke();
    }
}
