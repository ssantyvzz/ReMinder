using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed record Option<T>(T Value, string Label);

public sealed partial class ReminderEditorViewModel : ViewModelBase
{
    private readonly ReminderConfig _original;
    private ScheduleType _scheduleType;
    private DayOfWeek _dayOfWeek;
    private int _minuteOfHour, _hour, _minute, _startHour, _startMinute;
    private string _name, _launchUri, _intervalHours, _intervalMinutes, _weekInterval;
    private bool _requiresManualAck, _hasStartAt;
    private DateTime? _startDate;
    private string? _iconPath;
    private string _error = "", _nameError = "", _uriError = "", _intervalError = "", _weeksError = "", _startError = "";
    private string _summary = "", _nextText = "";
    private bool _isValid;

    public ReminderEditorViewModel(ReminderConfig? config, AudioPlayerService audio,
        Func<string, string?> pickFile, Action<ReminderConfig> testNotification)
    {
        IsNew = config is null;
        var c = _original = config ?? new ReminderConfig
        {
            ScheduleType = ScheduleType.Interval,
            Interval = TimeSpan.FromHours(1),
            TimeOfDay = new TimeOnly(9, 0),
            DayOfWeek = DayOfWeek.Monday
        };
        _scheduleType = c.ScheduleType;
        (_name, Title, Message, _launchUri) = (c.Name, c.Title, c.Message, c.LaunchUri ?? "");
        (_minuteOfHour, _hour, _minute) = (c.MinuteOfHour, c.TimeOfDay.Hour, c.TimeOfDay.Minute);
        _intervalHours = ((int)c.Interval.TotalHours).ToString();
        _intervalMinutes = c.Interval.Minutes.ToString();
        _weekInterval = c.WeekInterval.ToString();
        (_dayOfWeek, _requiresManualAck, MissedPolicy) = (c.DayOfWeek, c.RequiresManualAck, c.MissedPolicy);
        _iconPath = c.IconPath;
        (_audio, _pickFile) = (audio, pickFile);
        SoundOptions = CreateSoundOptions(c.SoundPath);

        var start = c.StartAt?.ToLocalTime().DateTime;
        _hasStartAt = start is not null;
        _startDate = start?.Date ?? DateTime.Today;
        (_startHour, _startMinute) = (start?.Hour ?? 9, start?.Minute ?? 0);

        PickIconCommand = new RelayCommand(() =>
            IconPath = pickFile($"{LocalizationService.Get("Editor_ImageFilter")} (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg") ?? IconPath);
        ClearIconCommand = new RelayCommand(() => IconPath = null);
        PickSoundCommand = new RelayCommand(() => PickCustomSound(_selectedSound));
        TestSoundCommand = new RelayCommand(() => SoundError = audio.TryPlay(SoundPath) ?? "");
        TestNotificationCommand = new RelayCommand(() => testNotification(_original with
        {
            Name = Name.Trim(), Title = Title.Trim(), Message = Message.Trim(),
            LaunchUri = string.IsNullOrWhiteSpace(LaunchUri) ? null : LaunchUri.Trim(),
            RequiresManualAck = RequiresManualAck,
            IconPath = IconPath, SoundPath = SoundPath
        }));
        SaveCommand = new RelayCommand(Save);

        HourlyPresetCommand = Preset(ScheduleType.HourlyAtMinute, () => MinuteOfHour = 0);
        HalfHourPresetCommand = Preset(ScheduleType.Interval, () => (IntervalHours, IntervalMinutes) = ("0", "30"));
        DailyPresetCommand = Preset(ScheduleType.DailyAtTime, () => (Hour, Minute) = (9, 0));
        WeeklyPresetCommand = Preset(ScheduleType.Weekly, () => SetWeekly(1));
        BiweeklyPresetCommand = Preset(ScheduleType.Weekly, () => SetWeekly(2));
        Update();
    }

    public event Action? Saved;
    public ReminderConfig? Result { get; private set; }
    public bool IsNew { get; }
    public string WindowTitle => LocalizationService.Get(IsNew ? "Editor_New" : "Editor_Edit");

    public string Name { get => _name; set => Change(ref _name, value); }
    public string Title { get; set; }
    public string Message { get; set; }
    public string LaunchUri { get => _launchUri; set => Change(ref _launchUri, value); }
    public int MinuteOfHour { get => _minuteOfHour; set => Change(ref _minuteOfHour, value); }
    public int Hour { get => _hour; set => Change(ref _hour, value); }
    public int Minute { get => _minute; set => Change(ref _minute, value); }
    public string IntervalHours { get => _intervalHours; set => Change(ref _intervalHours, value); }
    public string IntervalMinutes { get => _intervalMinutes; set => Change(ref _intervalMinutes, value); }
    public string WeekInterval { get => _weekInterval; set => Change(ref _weekInterval, value); }
    public DayOfWeek DayOfWeek { get => _dayOfWeek; set => Change(ref _dayOfWeek, value); }
    public bool RequiresManualAck { get => _requiresManualAck; set => Change(ref _requiresManualAck, value); }
    public MissedPolicy MissedPolicy { get; set; }
    public bool HasStartAt
    {
        get => _hasStartAt;
        set
        {
            Change(ref _hasStartAt, value);
            OnPropertyChanged(nameof(ShowStartFields));
        }
    }
    public DateTime? StartDate { get => _startDate; set => Change(ref _startDate, value); }
    public int StartHour { get => _startHour; set => Change(ref _startHour, value); }
    public int StartMinute { get => _startMinute; set => Change(ref _startMinute, value); }

    public ScheduleType ScheduleType
    {
        get => _scheduleType;
        set
        {
            if (value == _scheduleType) return;
            if (value == ScheduleType.OneTime) SuggestOneTimeStart();
            Change(ref _scheduleType, value);
            OnPropertyChanged(nameof(IsHourly));
            OnPropertyChanged(nameof(IsInterval));
            OnPropertyChanged(nameof(IsWeekly));
            OnPropertyChanged(nameof(HasTime));
            OnPropertyChanged(nameof(IsOneTime));
            OnPropertyChanged(nameof(IsRecurring));
            OnPropertyChanged(nameof(ShowStartFields));
            OnPropertyChanged(nameof(ManualAckLabel));
            OnPropertyChanged(nameof(MissedPolicies));
            OnPropertyChanged(nameof(MissedPolicy)); // the list changed, so select the value again
        }
    }

    public bool IsHourly => ScheduleType == ScheduleType.HourlyAtMinute;
    public bool IsInterval => ScheduleType == ScheduleType.Interval;
    public bool IsWeekly => ScheduleType == ScheduleType.Weekly;
    public bool HasTime => ScheduleType is ScheduleType.DailyAtTime or ScheduleType.Weekly;

    public bool IsOneTime => ScheduleType == ScheduleType.OneTime;
    public bool IsRecurring => !IsOneTime;
    public bool ShowStartFields => IsOneTime || HasStartAt;
    public string ManualAckLabel => LocalizationService.Get(IsOneTime ? "Editor_ManualAckOnce" : "Editor_ManualAck");

    public string? IconPath
    {
        get => _iconPath;
        set { if (Set(ref _iconPath, value)) OnPropertyChanged(nameof(IconName)); }
    }

    public string IconName => Path.GetFileName(IconPath) is { Length: > 0 } n ? n : LocalizationService.Get("Editor_NoImage");
    public string Error { get => _error; private set => Set(ref _error, value); }
    public string NameError { get => _nameError; private set => Set(ref _nameError, value); }
    public string UriError { get => _uriError; private set => Set(ref _uriError, value); }
    public string IntervalError { get => _intervalError; private set => Set(ref _intervalError, value); }
    public string WeeksError { get => _weeksError; private set => Set(ref _weeksError, value); }
    public string StartError { get => _startError; private set => Set(ref _startError, value); }
    public string Summary { get => _summary; private set => Set(ref _summary, value); }
    public string NextText { get => _nextText; private set => Set(ref _nextText, value); }
    public bool IsValid { get => _isValid; private set => Set(ref _isValid, value); }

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
        new(ScheduleType.Weekly, LocalizationService.Get("Schedule_Weekly")),
        new(ScheduleType.OneTime, LocalizationService.Get("Schedule_Once"))
    ];
    // A one-time reminder has no next occurrence: skipping it means discarding it
    public IReadOnlyList<Option<MissedPolicy>> MissedPolicies =>
    [
        new(MissedPolicy.FireImmediately, LocalizationService.Get("Missed_Fire")),
        new(MissedPolicy.SkipToNext, LocalizationService.Get(IsOneTime ? "Missed_Discard" : "Missed_Skip"))
    ];

    public ICommand PickIconCommand { get; }
    public ICommand ClearIconCommand { get; }
    public ICommand PickSoundCommand { get; }    
    public ICommand TestSoundCommand { get; }
    public ICommand TestNotificationCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand HourlyPresetCommand { get; }
    public ICommand DailyPresetCommand { get; }
    public ICommand HalfHourPresetCommand { get; }
    public ICommand WeeklyPresetCommand { get; }
    public ICommand BiweeklyPresetCommand { get; }

    private RelayCommand Preset(ScheduleType type, Action apply) => new(() =>
    {
        ScheduleType = type;
        (RequiresManualAck, HasStartAt) = (false, false);
        apply();
    });

    // Mondays at 09:00; a longer cycle is anchored to the next Monday so its phase is predictable
    private void SetWeekly(int weeks)
    {
        (Hour, Minute, DayOfWeek, WeekInterval) = (9, 0, DayOfWeek.Monday, weeks.ToString());
        if (weeks == 1) return;

        var date = DateTime.Today;
        while (date.DayOfWeek != DayOfWeek.Monday || date.AddHours(9) <= DateTime.Now) date = date.AddDays(1);
        (StartDate, StartHour, StartMinute, HasStartAt) = (date, 9, 0, true);
    }

    // Avoids opening a new one-time reminder with an error because the default time already passed
    private void SuggestOneTimeStart()
    {
        var current = (_startDate ?? DateTime.Today).Date.AddHours(_startHour).AddMinutes(_startMinute);
        if (current > DateTime.Now) return;

        var next = DateTime.Now.AddHours(2);
        (StartDate, StartHour, StartMinute) = (next.Date, next.Hour, 0);
    }

    private void Change<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (Set(ref field, value, name)) Update();
    }

    // Validates every field and refreshes the preview
    private void Update()
    {
        var interval = _original.Interval;
        var weeks = _original.WeekInterval;
        var uri = LaunchUri.Trim();

        NameError = string.IsNullOrWhiteSpace(Name) ? LocalizationService.Get("Validation_Name") : "";
        UriError = uri.Length > 0 && !Uri.TryCreate(uri, UriKind.Absolute, out _)
            ? LocalizationService.Get("Validation_Uri") : "";

        var intervalError = "";
        if (IsInterval)
        {
            if (!int.TryParse(IntervalHours, out var h) || h is < 0 or > 999 ||
                !int.TryParse(IntervalMinutes, out var m) || m is < 0 or > 59)
                intervalError = LocalizationService.Get("Validation_Interval");
            else if (h == 0 && m == 0) intervalError = LocalizationService.Get("Validation_IntervalZero");
            else interval = new TimeSpan(h, m, 0);
        }
        IntervalError = intervalError;
        WeeksError = IsWeekly && (!int.TryParse(WeekInterval, out weeks) || weeks is < 1 or > 52)
            ? LocalizationService.Get("Validation_Weeks") : "";

        DateTimeOffset? startAt = null;
        StartError = ShowStartFields && StartDate is null ? LocalizationService.Get("Validation_StartDate") : "";
        if (ShowStartFields && StartDate is { } date)
        {
            var local = date.Date.AddHours(StartHour).AddMinutes(StartMinute);
            if (TimeZoneInfo.Local.IsInvalidTime(local)) local = local.AddHours(1); // skipped by DST
            startAt = new DateTimeOffset(local);
        }

        var config = _original with
        {
            ScheduleType = ScheduleType, StartAt = startAt, MinuteOfHour = MinuteOfHour,
            TimeOfDay = new TimeOnly(Hour, Minute), Interval = interval,
            WeekInterval = weeks, DayOfWeek = DayOfWeek, RequiresManualAck = RequiresManualAck
        };
        // An unchanged past date is allowed, so a pending reminder can still be edited
        if (IsOneTime && startAt is not null && ScheduleCalculator.IsExpired(config, DateTimeOffset.UtcNow)
            && (IsNew || ScheduleCalculator.GetKey(config) != ScheduleCalculator.GetKey(_original)))
            StartError = LocalizationService.Get("Validation_Past");

        var scheduleValid = IntervalError + WeeksError + StartError == "";
        IsValid = scheduleValid && NameError + UriError == "";
        Result = IsValid ? config : null;

        Summary = scheduleValid ? RecurrenceFormatter.Format(config) : LocalizationService.Get("Preview_Invalid");
        NextText = scheduleValid ? DescribeNext(config) : "";
    }

    private string DescribeNext(ReminderConfig config)
    {
        if (config.ScheduleType == ScheduleType.OneTime && config.StartAt is { } at
            && !ScheduleCalculator.IsExpired(config, DateTimeOffset.UtcNow))
        {
            var local = at.ToLocalTime().DateTime;
            var key = config.RequiresManualAck ? "Preview_OnceAck" : "Preview_Once";
            if (local.Hour == 1) key += "_One"; // Spanish says "a la 01:00"
            return LocalizationService.Format(key, RecurrenceFormatter.FormatDate(local),
                local.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        // The engine keeps the running countdown when the schedule does not change
        if (!IsNew && ScheduleCalculator.GetKey(config) == ScheduleCalculator.GetKey(_original))
            return LocalizationService.Get("Preview_Unchanged");

        var now = DateTimeOffset.UtcNow;
        return ScheduleCalculator.GetNext(config, now, now, now, TimeZoneInfo.Local) is { } next
            ? LocalizationService.Format("Preview_Next", next.ToLocalTime().DateTime)
            : LocalizationService.Get("Status_NotScheduled");
    }

    private void Save()
    {
        Update();
        if (Result is null) return;

        var uri = LaunchUri.Trim();
        Result = Result with
        {
            Name = Name.Trim(), Title = Title.Trim(), Message = Message.Trim(),
            LaunchUri = uri.Length > 0 ? uri : null,
            MissedPolicy = MissedPolicy, IconPath = IconPath, SoundPath = SoundPath
        };
        Saved?.Invoke();
    }
}
