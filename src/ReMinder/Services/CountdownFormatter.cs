using ReMinder.Models;

namespace ReMinder.Services;

public static class CountdownFormatter
{
    public static string Format(ReminderConfig config, ReminderState? state, DateTimeOffset nowUtc)
    {
        if (!config.IsEnabled) return "Pausado";
        if (state?.Status == ReminderStatus.WaitingConfirmation) return "Esperando confirmación";
        if (state?.NextTriggerUtc is not { } next) return "Sin programar";
        if (config.StartAt is { } start && start > nowUtc)
            return $"Inicia el {start.ToLocalTime():dd/MM/yyyy HH:mm}";

        // Round up so it never shows 0 before firing
        var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((next - nowUtc).TotalSeconds)));
        return left.TotalDays >= 1
            ? $"En {left.Days}d {left.Hours:00}h {left.Minutes:00}m"
            : $"En {left.Hours:00}h {left.Minutes:00}m {left.Seconds:00}s";
    }
}
