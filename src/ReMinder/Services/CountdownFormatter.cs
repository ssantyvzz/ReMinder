using ReMinder.Models;

namespace ReMinder.Services;

public static class CountdownFormatter
{
    public static string Format(ReminderConfig config, ReminderState? state, DateTimeOffset nowUtc)
    {
        if (!config.IsEnabled) return "Paused";
        if (state?.Status == ReminderStatus.WaitingConfirmation) return "Waiting for confirmation";
        if (state?.NextTriggerUtc is not { } next) return "Not scheduled";

        // Round up so it never shows 0 before firing
        var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((next - nowUtc).TotalSeconds)));

        if (state.Status == ReminderStatus.Snoozed)
            return $"Snoozed • Next in {(int)left.TotalMinutes:00}:{left.Seconds:00}";
        if (config.StartAt is { } start && start > nowUtc)
            return $"Starts on {start.ToLocalTime():dd/MM/yyyy HH:mm}";

        return left.TotalDays >= 1
            ? $"Next in {left.Days}d {left.Hours:00}h {left.Minutes:00}m"
            : $"Next in {left.Hours:00}h {left.Minutes:00}m {left.Seconds:00}s";
    }
}
