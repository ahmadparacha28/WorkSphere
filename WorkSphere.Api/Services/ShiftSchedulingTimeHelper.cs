namespace WorkSphere.Api.Services;

public static class ShiftSchedulingTimeHelper
{
    public static TimeSpan CalculateTemplateDuration(
        TimeSpan startTime,
        TimeSpan endTime,
        bool isOvernight)
    {
        if (isOvernight)
        {
            return endTime <= startTime
                ? (TimeSpan.FromDays(1) - startTime) + endTime
                : endTime - startTime;
        }

        return endTime - startTime;
    }

    public static (DateTime ScheduledStart, DateTime ScheduledEnd) BuildShiftWindow(
        DateTime shiftDate,
        TimeSpan startTime,
        TimeSpan endTime,
        bool isOvernight)
    {
        var date = shiftDate.Date;
        var scheduledStart = date + startTime;
        var scheduledEnd = isOvernight && endTime <= startTime
            ? date.AddDays(1) + endTime
            : date + endTime;

        return (scheduledStart, scheduledEnd);
    }

    public static decimal CalculateTotalHours(TimeSpan duration)
    {
        return Math.Round((decimal)duration.TotalHours, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateNetHours(TimeSpan duration, int breakDurationMinutes)
    {
        var netMinutes = Math.Max(0, duration.TotalMinutes - breakDurationMinutes);
        return Math.Round((decimal)(netMinutes / 60.0), 2, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateNetHours(
        DateTime scheduledStart,
        DateTime scheduledEnd,
        int breakDurationMinutes)
    {
        return CalculateNetHours(scheduledEnd - scheduledStart, breakDurationMinutes);
    }

    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }

    public static DateTime ToLocalTime(DateTime utcDateTime, string timeZoneId)
    {
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        var timeZone = ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
    }
}
