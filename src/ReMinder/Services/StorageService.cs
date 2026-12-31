using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReMinder.Models;

namespace ReMinder.Services;

public sealed class StorageService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lock _gate = new();
    private readonly string _folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReMinder");

    public string DataFolder => _folder;

    private string SettingsPath => Path.Combine(_folder, "settings.json");
    private string RemindersPath => Path.Combine(_folder, "reminders.json");
    private string StatePath => Path.Combine(_folder, "state.json");

    public void Initialize()
    {
        lock (_gate)
        {
            Directory.CreateDirectory(_folder);
            if (!File.Exists(RemindersPath)) Write(RemindersPath, new List<ReminderConfig>());
            if (!File.Exists(StatePath)) Write(StatePath, new List<ReminderState>());
        }
    }

    public List<ReminderConfig> LoadReminders() => Read<ReminderConfig>(RemindersPath);
    public List<ReminderState> LoadStates() => Read<ReminderState>(StatePath);

    public AppSettings LoadSettings() => ReadFile(SettingsPath, new AppSettings());

    public void SaveSettings(AppSettings settings)
    {
        lock (_gate) Write(SettingsPath, settings);
    }

    public void SaveReminders(IEnumerable<ReminderConfig> items)
    {
        lock (_gate) Write(RemindersPath, items.ToList());
    }

    /// <summary>Reads, filters and writes under one lock, so a concurrent save is never lost.</summary>
    public void RemoveReminders(Predicate<ReminderConfig> match)
    {
        lock (_gate)
        {
            var items = LoadReminders();
            if (items.RemoveAll(match) > 0) Write(RemindersPath, items);
        }
    }

    public void SaveStates(IEnumerable<ReminderState> items)
    {
        lock (_gate) Write(StatePath, items.ToList());
    }

    private List<T> Read<T>(string path) => ReadFile(path, new List<T>());

    private T ReadFile<T>(string path, T fallback)
    {
        lock (_gate)
        {
            if (!File.Exists(path)) return fallback;
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? fallback;
            }
            catch (JsonException)
            {
                // Keep the damaged file for recovery and start clean
                File.Move(path, $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
                Write(path, fallback);
                return fallback;
            }
        }
    }

    // Caller must hold _gate
    private void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(_folder);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value, Options)));
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }
}
