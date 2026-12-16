namespace ReMinder.Models;

public sealed record ReminderState
{
    public Guid ReminderId { get; init; }
    public ReminderStatus Status { get; init; } = ReminderStatus.Scheduled;
    public DateTimeOffset? NextTriggerUtc { get; init; }
    public DateTimeOffset? LastTriggeredUtc { get; init; }
}
