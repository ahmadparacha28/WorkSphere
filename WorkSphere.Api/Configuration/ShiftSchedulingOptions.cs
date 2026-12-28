namespace WorkSphere.Api.Configuration;

public class ShiftSchedulingOptions
{
    public const string SectionName = "ShiftScheduling";

    public string TimeZoneId { get; set; } = "Pakistan Standard Time";

    public int GracePeriodMinutes { get; set; } = 10;

    public int EarlyDepartureGraceMinutes { get; set; } = 10;

    public int MinimumRestHoursBetweenShifts { get; set; } = 11;

    public int MaxWeeklyScheduledHours { get; set; } = 48;

    public int OvertimeThresholdMinutes { get; set; } = 15;

    public int OvernightCheckoutWindowHours { get; set; } = 16;

    public bool AllowConflictOverride { get; set; } = true;
}
