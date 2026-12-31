namespace ReMinder.Models;

public enum ImportMode { Merge, Replace }

/// <summary>What the user chose in the import dialog. Settings are only restored with Replace.</summary>
public sealed record ImportOptions(ImportMode Mode, bool RestoreSettings);

/// <summary>Facts about a validated backup, shown before importing.</summary>
public sealed record ImportPreview(DateTimeOffset ExportedAtUtc, string AppVersion, int ReminderCount, bool HasSettings);

public sealed record ImportResult(int Imported, int Skipped, int Expired);