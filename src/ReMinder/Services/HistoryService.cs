using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using ReMinder.Models;

namespace ReMinder.Services;

/// <summary>Newest-first event log. All file access runs on a serialized background queue.</summary>
public sealed class HistoryService : IDisposable
{
    private const int MaxEntries = 100;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly Lock _gate = new();   // guards memory only, never held during I/O
    private readonly List<HistoryEntry> _entries = [];
    private readonly string _path;
    private Task _queue = Task.CompletedTask;
    private bool _loaded;

    public HistoryService(string folder)
    {
        _path = Path.Combine(folder, "history.json");
        Enqueue(Load);
    }

    /// <summary>May be raised on a background thread.</summary>
    public event EventHandler? Changed;

    public IReadOnlyList<HistoryEntry> GetAll()
    {
        lock (_gate) return _entries.ToList();
    }

    public void Add(ReminderConfig config, HistoryEventType type, DateTimeOffset timestampUtc, string? details = null, bool muted = false)
    {
        lock (_gate)
        {
            _entries.Insert(0, new()
            {
                ReminderId = config.Id.ToString(),
                ReminderName = config.Name,
                EventType = type,
                TimestampUtc = timestampUtc,
                Details = details,
                IsOneTime = config.ScheduleType == ScheduleType.OneTime,
                IsMuted = muted
            });
            Trim();
        }
        Enqueue(Save);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
            _loaded = true; // whatever is on disk is being discarded
        }
        Enqueue(Save);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // A faulted step (locked file, no permission) never stops the queue or the app
    private void Enqueue(Action work)
    {
        lock (_gate)
            _queue = _queue.ContinueWith(_ => work(), CancellationToken.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
    }

    private void Load()
    {
        lock (_gate) if (_loaded) return;

        List<HistoryEntry> stored = [];
        if (File.Exists(_path))
        {
            try
            {
                stored = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(_path), Options) ?? [];
            }
            catch (JsonException)
            {
                File.Move(_path, $"{_path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmssfff}");
            }
        }

        lock (_gate)
        {
            if (_loaded) return;
            _entries.AddRange(stored);
            Trim();
            _loaded = true;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Save()
    {
        Load(); // never overwrite a file that could not be read yet
        List<HistoryEntry> snapshot;
        lock (_gate)
        {
            if (!_loaded) return;
            snapshot = _entries.ToList();
        }
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(snapshot, Options));
        File.Move(temp, _path, overwrite: true);
    }

    // Caller must hold _gate
    private void Trim()
    {
        if (_entries.Count > MaxEntries) _entries.RemoveRange(MaxEntries, _entries.Count - MaxEntries);
    }

    // Gives pending writes a moment to finish; WaitAny does not throw
    public void Dispose()
    {
        Task pending;
        lock (_gate) pending = _queue;
        Task.WaitAny([pending], TimeSpan.FromSeconds(2));
    }
}
