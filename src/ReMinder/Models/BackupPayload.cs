namespace ReMinder.Models;

/// <summary>Single-file backup envelope. Runtime state (state.json) is deliberately not included.</summary>
public sealed record BackupPayload
{
    public required int SchemaVersion { get; init; }
    public string AppVersion { get; init; } = string.Empty;
    public DateTimeOffset ExportedAtUtc { get; init; }
    public AppSettings? Settings { get; init; }
    public required List<ReminderConfig> Reminders { get; init; }
}