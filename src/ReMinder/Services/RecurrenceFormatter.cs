using System.Globalization;
using ReMinder.Models;

namespace ReMinder.Services;

public static class RecurrenceFormatter
{
    public static string Format(ReminderConfig c)
    {
        var time = c.TimeOfDay.ToString("HH:mm", CultureInfo.InvariantCulture);
        var day = LocalizationService.Instance.Culture.DateTimeFormat.GetDayName(c.DayOfWeek);
        var hours = (int)c.Interval.TotalHours;
        var minutes = c.Interval.Minutes;

        var text = c.ScheduleType switch
        {
            ScheduleType.HourlyAtMinute => LocalizationService.Format("Recurrence_Hourly", c.MinuteOfHour),
            ScheduleType.DailyAtTime => LocalizationService.Format("Recurrence_Daily", time),
            ScheduleType.Interval when hours == 0 => LocalizationService.Format("Recurrence_Minutes", minutes),
            ScheduleType.Interval when minutes == 0 => LocalizationService.Format("Recurrence_Hours", hours),
            ScheduleType.Interval => LocalizationService.Format("Recurrence_HoursMinutes", hours, minutes),
            ScheduleType.Weekly when c.WeekInterval == 1 => LocalizationService.Format("Recurrence_Weekly", day, time),
            ScheduleType.Weekly => LocalizationService.Format("Recurrence_Weeks", day, time, c.WeekInterval),
            _ => LocalizationService.Get("Recurrence_Unknown")
        };
        return c.RequiresManualAck ? $"{text} • {LocalizationService.Get("Recurrence_Manual")}" : text;
    }
}
