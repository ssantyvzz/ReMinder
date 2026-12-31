using System.Globalization;
using ReMinder.Models;

namespace ReMinder.Services;

/// <summary>Pure date calculations, without I/O or clock access.</summary>
public static class ScheduleCalculator
{
    /// <summary>First occurrence strictly after <paramref name="afterUtc"/>, or null if the rule is invalid.</summary>
    /// <param name="config">Reminder rule.</param>
    /// <param name="afterUtc">Exclusive lower bound.</param>
    /// <param name="intervalBaseUtc">Interval only: instant the countdown is measured from.</param>
    /// <param name="anchorUtc">Weekly only: anchor used when StartAt is empty.</param>
    /// <param name="zone">Local time zone.</param>
    public static DateTimeOffset? GetNext(
        ReminderConfig config,
        DateTimeOffset afterUtc,
        DateTimeOffset intervalBaseUtc,
        DateTimeOffset anchorUtc,
        TimeZoneInfo zone)
    {
        // A future StartAt delays the schedule; the tick makes an exact match valid
        var floor = config.StartAt is { } start && start > afterUtc ? start.AddTicks(-1) : afterUtc;

        return config.ScheduleType switch
        {
            ScheduleType.HourlyAtMinute => NextHourly(config, floor, zone),
            ScheduleType.DailyAtTime => NextDaily(config, floor, zone),
            ScheduleType.Interval => NextInterval(config, afterUtc, intervalBaseUtc),
            ScheduleType.Weekly => NextWeekly(config, floor, config.StartAt ?? anchorUtc, zone),
            ScheduleType.OneTime => config.StartAt is { } at && at > afterUtc ? at.ToUniversalTime() : null,
            _ => null
        };
    }

    /// <summary>True for a one-time reminder whose moment has already passed.</summary>
    public static bool IsExpired(ReminderConfig c, DateTimeOffset nowUtc) =>
        c.ScheduleType == ScheduleType.OneTime && !(c.StartAt > nowUtc);

    // Only the fields that affect the schedule; a one-time reminder has just its date
    public static string GetKey(ReminderConfig c) => c.ScheduleType == ScheduleType.OneTime
        ? string.Create(CultureInfo.InvariantCulture, $"{c.ScheduleType}|{c.StartAt?.UtcDateTime:O}")
        : string.Create(CultureInfo.InvariantCulture,
            $"{c.ScheduleType}|{c.StartAt?.UtcDateTime:O}|{c.MinuteOfHour}|{c.TimeOfDay:HH\\:mm}|{c.Interval:c}|{c.WeekInterval}|{c.DayOfWeek}");

    private static DateTimeOffset? NextHourly(ReminderConfig c, DateTimeOffset floor, TimeZoneInfo zone)
    {
        if (c.MinuteOfHour is < 0 or > 59) return null;

        var local = TimeZoneInfo.ConvertTime(floor, zone);
        var next = new DateTimeOffset(local.Year, local.Month, local.Day, local.Hour, c.MinuteOfHour, 0, local.Offset);
        while (next <= floor) next = next.AddHours(1);
        return next.ToUniversalTime();
    }

    private static DateTimeOffset NextDaily(ReminderConfig c, DateTimeOffset floor, TimeZoneInfo zone)
    {
        var date = LocalDate(floor, zone);
        var next = ToUtc(date, c.TimeOfDay, zone);
        while (next <= floor)
        {
            date = date.AddDays(1);
            next = ToUtc(date, c.TimeOfDay, zone);
        }
        return next;
    }

    private static DateTimeOffset? NextInterval(ReminderConfig c, DateTimeOffset afterUtc, DateTimeOffset baseUtc)
    {
        if (c.Interval <= TimeSpan.Zero) return null;

        // StartAt replaces the base only while it is still in the future
        if (c.StartAt is { } start && start > afterUtc) baseUtc = start;

        var next = baseUtc.ToUniversalTime() + c.Interval;
        if (next <= afterUtc)
        {
            // Skip whole cycles so the original phase is preserved
            var cycles = (afterUtc - next).Ticks / c.Interval.Ticks + 1;
            next += TimeSpan.FromTicks(cycles * c.Interval.Ticks);
        }
        return next;
    }

    private static DateTimeOffset NextWeekly(
        ReminderConfig c, DateTimeOffset floor, DateTimeOffset anchor, TimeZoneInfo zone)
    {
        var step = 7 * Math.Max(1, c.WeekInterval);
        var anchorDate = LocalDate(anchor, zone);

        var first = anchorDate.AddDays(((int)c.DayOfWeek - (int)anchorDate.DayOfWeek + 7) % 7);
        if (ToUtc(first, c.TimeOfDay, zone) < anchor) first = first.AddDays(7);

        var elapsed = Math.Max(0, LocalDate(floor, zone).DayNumber - first.DayNumber);
        var date = first.AddDays(elapsed / step * step);
        while (ToUtc(date, c.TimeOfDay, zone) <= floor) date = date.AddDays(step);
        return ToUtc(date, c.TimeOfDay, zone);
    }

    private static DateOnly LocalDate(DateTimeOffset instant, TimeZoneInfo zone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);

    private static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        var local = date.ToDateTime(time);
        if (zone.IsInvalidTime(local)) local = local.AddHours(1); // skipped by DST

        // For a repeated hour, take the first one (largest offset)
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
