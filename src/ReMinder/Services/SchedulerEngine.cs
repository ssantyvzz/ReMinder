using System.Diagnostics;
using System.IO;
using ReMinder.Models;

namespace ReMinder.Services;

public sealed class ReminderTriggeredEventArgs(ReminderConfig reminder, ReminderState state) : EventArgs
{
    public ReminderConfig Reminder { get; } = reminder;
    public ReminderState State { get; } = state;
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
    private bool _dirty;
    private bool _firstPass = true;
    private bool _started;

    public event EventHandler<ReminderTriggeredEventArgs>? ReminderTriggered;
    public event EventHandler? Ticked;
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
        lock (_gate)
        {
            var config = _reminders.Find(r => r.Id == id);
            if (config is null || !_states.TryGetValue(id, out var state)
                || state.Status != ReminderStatus.WaitingConfirmation) return false;

            var now = _clock.GetUtcNow();
            _states[id] = state with
            {
                Status = ReminderStatus.Scheduled,
                AcknowledgedAtUtc = now,
                NextTriggerUtc = Next(config, now, now, state.AnchorUtc ?? now)
            };
            _dirty = true;
            Save();
            _history.Add(config, HistoryEventType.Acknowledged, now);
        }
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
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            foreach (var config in _reminders)
            {
                var current = _states.GetValueOrDefault(config.Id);
                var updated = Evaluate(config, current, now, out var trigger);
                if (updated != current)
                {
                    _states[config.Id] = updated;
                    _dirty = true;
                }
                if (trigger) fired.Add(new(config, updated));
            }
            _firstPass = false;
            Save(); // persisted before notifying, so a crash cannot repeat the alert
        }

        foreach (var args in fired) ReminderTriggered?.Invoke(this, args);
        Ticked?.Invoke(this, EventArgs.Empty);
    }

    private ReminderState Evaluate(
        ReminderConfig config, ReminderState? state, DateTimeOffset now, out bool trigger)
    {
        trigger = false;
        var key = ScheduleCalculator.GetKey(config);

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
                NextTriggerUtc = Next(config, now, now, now),
                AnchorUtc = now,
                ScheduleKey = key
            };
        }

        if (state.Status == ReminderStatus.WaitingConfirmation)
        {
            // Manual acknowledgement may have been turned off while waiting
            return config.RequiresManualAck
                ? state
                : state with { Status = ReminderStatus.Scheduled, NextTriggerUtc = Next(config, now, now, state.AnchorUtc ?? now) };
        }

        if (state.NextTriggerUtc is not { } due || due > now) return state;

        var missed = _firstPass || now - due > MissedThreshold;
        if (missed && config.MissedPolicy == MissedPolicy.SkipToNext)
        {
            _history.Add(config, HistoryEventType.MissedSkipped, now);
            return state with
            {
                Status = ReminderStatus.Scheduled,
                NextTriggerUtc = Next(config, now, due, state.AnchorUtc ?? now)
            };
        }

        trigger = true;
        _history.Add(config, missed ? HistoryEventType.MissedTriggered : HistoryEventType.Triggered, now);
        return state with
        {
            Status = config.RequiresManualAck ? ReminderStatus.WaitingConfirmation : ReminderStatus.Scheduled,
            LastTriggeredUtc = now,
            NextTriggerUtc = config.RequiresManualAck ? null : Next(config, now, now, state.AnchorUtc ?? now)
        };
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
