using ReMinder.Models;
using ReMinder.Services;

namespace ReMinder.ViewModels;

public sealed partial class MainViewModel
{
    /// <summary>
    /// Persists a validated backup and refreshes the dashboard live. Settings are handled by the caller.
    /// Returns null if it could not be saved (the error has already been shown).
    /// </summary>
    public ImportResult? ApplyBackup(BackupPayload backup, ImportMode mode)
    {
        var replace = mode == ImportMode.Replace;
        var current = Reminders.Select(r => r.Config).ToList();

        // One-time reminders from the past would fire or vanish right away, so they are left out
        var now = DateTimeOffset.UtcNow;
        var usable = backup.Reminders.Where(r => !ScheduleCalculator.IsExpired(r, now)).ToList();
        var expired = backup.Reminders.Count - usable.Count;

        List<ReminderConfig> toAdd = replace ? usable : BackupService.SelectNew(current, usable);
        List<ReminderConfig> all = replace ? toAdd : current.Concat(toAdd).ToList();

        // Replace restarts every countdown; Merge keeps the running ones and schedules only the new ones
        if (!Try(() =>
        {
            _storage.SaveReminders(all);
            _scheduler.Reload(resetStates: replace);
        })) return null;

        if (replace) Reminders.Clear();
        foreach (var config in toAdd) Reminders.Add(CreateItem(config));
        RefreshStates();

        return new ImportResult(toAdd.Count, usable.Count - toAdd.Count, expired);
    }
}