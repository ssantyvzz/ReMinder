using System.Diagnostics;
using System.IO;
using ReMinder.Models;

namespace ReMinder.Services;

public sealed class ReminderTriggeredEventArgs(ReminderConfig reminder, ReminderState state, bool muted) : EventArgs
{
    public ReminderConfig Reminder { get; } = reminder;
    public ReminderState State { get; } = state;
    public bool Muted { get; } = muted;
}

/// <summary>Events are raised on a background thread; UI subscribers must use the Dispatcher.</summary>
public sealed class SchedulerEngine : IDisposable
{
    // Anything later than this is a missed reminder (app closed or PC asleep)
    private static readonly TimeSpan MissedThreshold = TimeSpan.FromMinutes(1);

    private readonly StorageService _storage;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Dictionary<Guid, ReminderState> _states = [];
    private List<ReminderConfig> _reminders = [];
    // One-time reminders already removed (id -> schedule), in case a stale list is saved again
    private readonly Dictionary<Guid, string> _completed = [];
    private bool _dirty;
    private bool _muted;

    /// <summary>Only affects alerts and history; scheduling never pauses.</summary>
    public Func<DateTimeOffset, bool> IsMuted { get; init; } = _ => false;
    private bool _firstPass = true;
    private bool _started;

    public event EventHandler<ReminderTriggeredEventArgs>? ReminderTriggered;
    public event EventHandler? Ticked;
    /// <summary>A one-time reminder finished and was deleted from disk.</summary>
    public event EventHandler<ReminderConfig>? ReminderCompleted;
    private readonly HistoryService _history;

    public SchedulerEngine(StorageService storage, HistoryService history, TimeProvider? clock = null)
    {
        _storage = storage;
        _history = history;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Loads data, applies missed policies and starts the 1 s loop. Subscribe to events first.</summary>
    public void Start()
    {
        if (_started) return;
        _started = true;

        lock (_gate)
        {
            foreach (var state in _storage.LoadStates()) _states[state.ReminderId] = state;
        }
        Reload();
        _ = RunAsync(_cts.Token);
    }

    /// <summary>Call after saving reminders.json (create, edit, toggle, delete or import).</summary>
    /// <param name="resetStates">Discards every runtime state, so all reminders are scheduled again from now.</param>
    public void Reload(bool resetStates = false)
    {
        lock (_gate)
        {
            if (resetStates)
            {
                _states.Clear();
                _dirty = true;
            }
            _reminders = _storage.LoadReminders();
            if (_reminders.RemoveAll(IsAlreadyCompleted) > 0) TryRemoveFromDisk(IsAlreadyCompleted);
            var ids = _reminders.Select(r => r.Id).ToHashSet();
            foreach (var orphan in _states.Keys.Where(id => !ids.Contains(id)).ToList())
            {
                _states.Remove(orphan);
                _dirty = true;
            }
        }
        Tick();
    }

    public ReminderState? GetState(Guid id)
    {
        lock (_gate) return _states.GetValueOrDefault(id);
    }

    public bool AcknowledgeReminder(string id) =>
        Guid.TryParse(id, out var guid) && AcknowledgeReminder(guid);

    public bool AcknowledgeReminder(Guid id)
    {
        List<ReminderConfig> completed;
        lock (_gate)
        {
            var config = _reminders.Find(r => r.Id == id);
            if (config is null || !_states.TryGetValue(id, out var state)
                || state.Status != ReminderStatus.WaitingConfirmation) return false;

            var now = _clock.GetUtcNow();
            var oneTime = config.ScheduleType == ScheduleType.OneTime;
            _states[id] = state with
            {
                Status = oneTime ? ReminderStatus.Completed : ReminderStatus.Scheduled,
                AcknowledgedAtUtc = now,
                NextTriggerUtc = oneTime ? null : Next(config, now, now, state.AnchorUtc ?? now)
            };
            _dirty = true;
            _history.Add(config, HistoryEventType.Acknowledged, now);
            Save();
            completed = PurgeCompleted();
        }
        NotifyCompleted(completed);
        Ticked?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool SnoozeReminder(string id, TimeSpan duration)
    {
        if (!Guid.TryParse(id, out var guid) || duration <= TimeSpan.Zero) return false;

        lock (_gate)
        {
            var config = _reminders.Find(r => r.Id == guid);
            if (config is not { IsEnabled: true } || !_states.TryGetValue(guid, out var state)) return false;

            _states[guid] = state with
            {
                Status = ReminderStatus.Snoozed,
                NextTriggerUtc = _clock.GetUtcNow() + duration
            };
            _dirty = true;
            Save();
            _history.Add(config, HistoryEventType.Snoozed, _clock.GetUtcNow(), $"{(int)duration.TotalMinutes} min");
        }
        Ticked?.Invoke(this, EventArgs.Empty);
        return true;
    }
    
    /// <summary>Evaluates every reminder once.</summary>
    public void Tick()
    {
        List<ReminderTriggeredEventArgs> fired = [];
        List<ReminderConfig> completed;
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            _muted = IsMuted(now);
            
foreach (var config in _reminders)
            {
                var current = _states.GetValueOrDefault(config.Id);
                var updated = Evaluate(config, current, now, out var trigger);
                if (updated != current)
                {
                    _states[config.Id] = updated;
                    _dirty = true;
                }
                if (trigger) fired.Add(new(config, updated, _muted));
            }
            _firstPass = false;
            Save(); // persisted before notifying, so a crash cannot repeat the alert
            completed = PurgeCompleted();
        }

        foreach (var args in fired) ReminderTriggered?.Invoke(this, args);
        NotifyCompleted(completed);
        Ticked?.Invoke(this, EventArgs.Empty);
    }

    private ReminderState Evaluate(
        ReminderConfig config, ReminderState? state, DateTimeOffset now, out bool trigger)
    {
        trigger = false;
        var key = ScheduleCalculator.GetKey(config);
        var oneTime = config.ScheduleType == ScheduleType.OneTime;

        // Waiting to be deleted: it must never fire again
        if (state is { Status: ReminderStatus.Completed } && state.ScheduleKey == key) return state;

        if (!config.IsEnabled)
        {
            return state is { Status: ReminderStatus.Paused } && state.ScheduleKey == key
                ? state
                : new() { ReminderId = config.Id, Status = ReminderStatus.Paused, ScheduleKey = key };
        }

        // New, re-enabled or rescheduled reminder
        if (state is null || state.Status == ReminderStatus.Paused || state.ScheduleKey != key)
        {
            return new()
            {
                ReminderId = config.Id,
                // A past one-time date is kept, so the missed policy decides what to do with it
                NextTriggerUtc = oneTime ? config.StartAt?.ToUniversalTime() : Next(config, now, now, now),
                AnchorUtc = now,
                ScheduleKey = key
            };
        }

        if (state.Status == ReminderStatus.WaitingConfirmation)
        {
            // Manual acknowledgement may have been turned off while waiting
            if (config.RequiresManualAck) return state;
            return oneTime
                ? state with { Status = ReminderStatus.Completed }
                : state with { Status = ReminderStatus.Scheduled, NextTriggerUtc = Next(config, now, now, state.AnchorUtc ?? now) };
        }

        if (state.NextTriggerUtc is not { } due || due > now) return state;

        var missed = _firstPass || now - due > MissedThreshold;
        // A snoozed one-time alert was already delivered once: it is never discarded silently
        var skip = missed && config.MissedPolicy == MissedPolicy.SkipToNext
            && !(oneTime && state.Status == ReminderStatus.Snoozed);
        if (skip)
        {
            _history.Add(config, HistoryEventType.MissedSkipped, now);
            if (oneTime) return state with { Status = ReminderStatus.Completed, NextTriggerUtc = null };
            return state with
            {
                Status = ReminderStatus.Scheduled,
                NextTriggerUtc = Next(config, now, due, state.AnchorUtc ?? now)
            };
        }

        trigger = true;
        _history.Add(config, missed ? HistoryEventType.MissedTriggered : HistoryEventType.Triggered, now, muted: _muted);
        var finished = oneTime && !config.RequiresManualAck;
        return state with
        {
            Status = config.RequiresManualAck ? ReminderStatus.WaitingConfirmation
                : finished ? ReminderStatus.Completed
                : ReminderStatus.Scheduled,
            LastTriggeredUtc = now,
            NextTriggerUtc = config.RequiresManualAck || finished ? null : Next(config, now, now, state.AnchorUtc ?? now)
        };
    }

    // Caller must hold _gate. The Completed state is already saved, so a crash here cannot repeat the alert
    private List<ReminderConfig> PurgeCompleted()
    {
        var done = _reminders
            .Where(r => _states.GetValueOrDefault(r.Id) is { Status: ReminderStatus.Completed })
            .ToList();
        if (done.Count == 0) return done;

        var keys = done.ToDictionary(r => r.Id, ScheduleCalculator.GetKey);
        if (!TryRemoveFromDisk(r => keys.TryGetValue(r.Id, out var key) && key == ScheduleCalculator.GetKey(r)))
            return []; // retried on the next tick

        foreach (var (id, key) in keys)
        {
            _completed[id] = key;
            _states.Remove(id);
        }
        _reminders.RemoveAll(r => keys.ContainsKey(r.Id));
        _dirty = true;
        Save();
        return done;
    }

    private bool IsAlreadyCompleted(ReminderConfig r) =>
        _completed.TryGetValue(r.Id, out var key) && key == ScheduleCalculator.GetKey(r);

    private bool TryRemoveFromDisk(Predicate<ReminderConfig> match)
    {
        try
        {
            _storage.RemoveReminders(match);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not update reminders.json: {ex.Message}");
            return false;
        }
    }

    private void NotifyCompleted(List<ReminderConfig> completed)
    {
        foreach (var config in completed) ReminderCompleted?.Invoke(this, config);
    }

    private static DateTimeOffset? Next(
        ReminderConfig config, DateTimeOffset after, DateTimeOffset intervalBase, DateTimeOffset anchor) =>
        ScheduleCalculator.GetNext(config, after, intervalBase, anchor, TimeZoneInfo.Local);

    // Caller must hold _gate. On failure the state stays dirty and is retried on the next tick
    private void Save()
    {
        if (!_dirty) return;
        try
        {
            _storage.SaveStates(_states.Values);
            _dirty = false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not save state.json: {ex.Message}");
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                // A bad reminder (e.g. hand-edited JSON) must not stop the loop for good
                try { Tick(); }
                catch (Exception ex) { Debug.WriteLine($"Scheduler tick failed: {ex.Message}"); }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
