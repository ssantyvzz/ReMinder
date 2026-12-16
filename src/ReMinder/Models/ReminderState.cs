namespace ReMinder.Models;

public sealed record ReminderState
{
    public Guid ReminderId { get; init; }
    public ReminderStatus Status { get; init; } = ReminderStatus.Scheduled;
    public DateTimeOffset? NextTriggerUtc { get; init; }
    public DateTimeOffset? LastTriggeredUtc { get; init; }
    public DateTimeOffset? AcknowledgedAtUtc { get; init; }
    public DateTimeOffset? AnchorUtc { get; init; }     // Weekly phase when StartAt is empty
    public string? ScheduleKey { get; init; }           // Detects schedule edits
}
