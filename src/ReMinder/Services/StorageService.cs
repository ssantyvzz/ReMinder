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

    public void SaveReminders(IEnumerable<ReminderConfig> items)
    {
        lock (_gate) Write(RemindersPath, items.ToList());
    }

    public void SaveStates(IEnumerable<ReminderState> items)
    {
        lock (_gate) Write(StatePath, items.ToList());
    }

    private List<T> Read<T>(string path)
    {
        lock (_gate)
        {
            if (!File.Exists(path)) return [];
            try
            {
                return JsonSerializer.Deserialize<List<T>>(File.ReadAllText(path), Options) ?? [];
            }
            catch (JsonException)
            {
                // Keep the damaged file for recovery and start clean
                File.Move(path, $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
                Write(path, new List<T>());
                return [];
            }
        }
    }

    // Caller must hold _gate
    private void Write<T>(string path, List<T> items)
    {
        Directory.CreateDirectory(_folder);
        var temp = path + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(items, Options)));
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, path, overwrite: true);
    }
}
