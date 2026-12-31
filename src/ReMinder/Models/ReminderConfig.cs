namespace ReMinder.Models;

public sealed record ReminderConfig
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public bool IsEnabled { get; init; } = true;

    public ScheduleType ScheduleType { get; init; }
    public DateTimeOffset? StartAt { get; init; }   // Delayed start; anchor for Weekly; target for OneTime
    public int MinuteOfHour { get; init; }          // HourlyAtMinute
    public TimeOnly TimeOfDay { get; init; }        // DailyAtTime, Weekly
    public TimeSpan Interval { get; init; }         // Interval
    public int WeekInterval { get; init; } = 1;     // Weekly
    public DayOfWeek DayOfWeek { get; init; }       // Weekly

    public bool RequiresManualAck { get; init; }
    public MissedPolicy MissedPolicy { get; init; }

    public string? IconPath { get; init; }
    public string? SoundPath { get; init; }
    public string? LaunchUri { get; init; }
}
