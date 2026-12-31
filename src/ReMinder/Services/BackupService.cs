using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReMinder.Models;

namespace ReMinder.Services;

/// <summary>A backup file that cannot be imported. <see cref="ResourceKey"/> names the localized message to show.</summary>
public sealed class BackupException(string resourceKey) : Exception(resourceKey)
{
    public string ResourceKey { get; } = resourceKey;
}

/// <summary>Exports and imports a single-file backup. Reading validates everything without touching live data.</summary>
public sealed class BackupService
{
    public const int CurrentSchemaVersion = 1;

    private const long MaxFileBytes = 10 * 1024 * 1024;
    private static readonly TimeSpan MaxInterval = TimeSpan.FromHours(1000); // the editor allows up to 999h 59m

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keeps accents readable in the file
        Converters = { new JsonStringEnumConverter() }
    };

    public static string AppVersion { get; } = Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
        .InformationalVersion.Split('+')[0] ?? "?";

    public static string SuggestedFileName(DateTime localNow) =>
        $"ReMinder-Backup-{localNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.json";

    public void Export(string path, IReadOnlyCollection<ReminderConfig> reminders, AppSettings settings)
    {
        var payload = new BackupPayload
        {
            SchemaVersion = CurrentSchemaVersion,
            AppVersion = AppVersion,
            ExportedAtUtc = DateTimeOffset.UtcNow,
            Settings = settings,
            Reminders = [.. reminders]
        };

        // Write next to the target and swap, so a failure never leaves a half-written backup
        var temp = path + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(payload, Options));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            TryDelete(temp);
        }
    }

    /// <summary>Reads and fully validates a backup. Throws <see cref="BackupException"/>; never changes live data.</summary>
    public BackupPayload Read(string path)
    {
        string json;
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes) throw new BackupException("Backup_Invalid");
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new BackupException("Backup_ReadFailed");
        }

        BackupPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<BackupPayload>(json, Options);
        }
        catch (JsonException)
        {
            throw new BackupException("Backup_Invalid");
        }

        if (payload is null || payload.Reminders is null || payload.SchemaVersion < 1)
            throw new BackupException("Backup_Invalid");
        if (payload.SchemaVersion > CurrentSchemaVersion)
            throw new BackupException("Backup_TooNew");

        var ids = new HashSet<Guid>();
        var reminders = new List<ReminderConfig>(payload.Reminders.Count);
        foreach (var item in payload.Reminders)
        {
            if (item is null || !TryNormalize(item, out var reminder) || !ids.Add(reminder.Id))
                throw new BackupException("Backup_Invalid");
            reminders.Add(reminder);
        }

        return payload with
        {
            AppVersion = payload.AppVersion ?? string.Empty,
            Settings = NormalizeSettings(payload.Settings),
            Reminders = reminders
        };
    }

    /// <summary>Reminders from <paramref name="incoming"/> whose id and name are not already present.</summary>
    public static List<ReminderConfig> SelectNew(
        IEnumerable<ReminderConfig> current, IEnumerable<ReminderConfig> incoming)
    {
        var existing = current.ToList();
        var ids = existing.Select(r => r.Id).ToHashSet();
        var names = existing.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = new List<ReminderConfig>();
        foreach (var reminder in incoming)
        {
            if (ids.Contains(reminder.Id) || !names.Add(reminder.Name)) continue;
            ids.Add(reminder.Id);
            added.Add(reminder);
        }
        return added;
    }

    private static bool TryNormalize(ReminderConfig reminder, out ReminderConfig result)
    {
        result = reminder;
        if (reminder.Id == Guid.Empty || string.IsNullOrWhiteSpace(reminder.Name)) return false;
        if (!Enum.IsDefined(reminder.ScheduleType) || !Enum.IsDefined(reminder.MissedPolicy)
            || !Enum.IsDefined(reminder.DayOfWeek)) return false;
        if (reminder.MinuteOfHour is < 0 or > 59 || reminder.WeekInterval is < 1 or > 52) return false;
        if (reminder.ScheduleType == ScheduleType.Interval
            && (reminder.Interval <= TimeSpan.Zero || reminder.Interval >= MaxInterval)) return false;

        if (reminder.ScheduleType == ScheduleType.OneTime && reminder.StartAt is null) return false;

        var uri = reminder.LaunchUri?.Trim();
        if (!string.IsNullOrEmpty(uri))
        {
            if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed)) return false;
            // A shared backup must not be able to start local files when a notification is clicked
            if (parsed.IsFile || parsed.IsUnc) uri = null;
        }

        result = reminder with
        {
            Name = reminder.Name.Trim(),
            Title = reminder.Title?.Trim() ?? string.Empty,
            Message = reminder.Message?.Trim() ?? string.Empty,
            LaunchUri = string.IsNullOrEmpty(uri) ? null : uri,
            IconPath = string.IsNullOrWhiteSpace(reminder.IconPath) ? null : reminder.IconPath,
            SoundPath = string.IsNullOrWhiteSpace(reminder.SoundPath) ? null : reminder.SoundPath
        };
        return true;
    }

    private static AppSettings? NormalizeSettings(AppSettings? settings) =>
        settings is null
            ? null
            : new AppSettings
            {
                Language = settings.Language is LocalizationService.English or LocalizationService.Spanish
                    ? settings.Language : null,
                Theme = Enum.IsDefined(settings.Theme) ? settings.Theme : AppTheme.System,
                MuteIndefinitely = settings.MuteIndefinitely,
                MuteUntilUtc = settings.MuteUntilUtc
            };

    private static void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}