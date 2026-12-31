using ReMinder.Models;

namespace ReMinder.Services;

public static class CountdownFormatter
{
    public static string Format(ReminderConfig config, ReminderState? state, DateTimeOffset nowUtc)
    {
        if (!config.IsEnabled) return LocalizationService.Get("Status_Paused");
        if (state?.Status == ReminderStatus.WaitingConfirmation) return LocalizationService.Get("Status_Waiting");
        if (state?.NextTriggerUtc is not { } next) return LocalizationService.Get("Status_NotScheduled");

        // Round up so it never shows 0 before firing
        var left = TimeSpan.FromSeconds(Math.Max(0, Math.Ceiling((next - nowUtc).TotalSeconds)));

        if (state.Status == ReminderStatus.Snoozed)
            return LocalizationService.Format("Status_Snoozed", (int)left.TotalMinutes, left.Seconds);
        if (config.ScheduleType != ScheduleType.OneTime && config.StartAt is { } start && start > nowUtc)
            return LocalizationService.Format("Status_Starts", start.ToLocalTime().DateTime);

        return left.TotalDays >= 1
            ? LocalizationService.Format("Status_NextDays", left.Days, left.Hours, left.Minutes)
            : LocalizationService.Format("Status_Next", left.Hours, left.Minutes, left.Seconds);
    }
}
