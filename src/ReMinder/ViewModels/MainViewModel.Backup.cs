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

        List<ReminderConfig> toAdd = replace ? backup.Reminders : BackupService.SelectNew(current, backup.Reminders);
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

        return new ImportResult(toAdd.Count, backup.Reminders.Count - toAdd.Count);
    }
}