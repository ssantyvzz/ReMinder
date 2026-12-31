namespace ReMinder.Models;

public enum HistoryEventType { Triggered, Acknowledged, Snoozed, MissedSkipped, MissedTriggered }

public sealed record HistoryEntry
{
    public string Id { get; init; } = Guid.NewGuid().ToString();
    public string ReminderId { get; init; } = string.Empty;
    public string ReminderName { get; init; } = string.Empty;   // Snapshot: survives deletion
    public HistoryEventType EventType { get; init; }
    public DateTimeOffset TimestampUtc { get; init; }
    public string? Details { get; init; }
    public bool IsOneTime { get; init; }
    public bool IsMuted { get; init; }
}
