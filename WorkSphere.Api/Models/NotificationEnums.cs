namespace WorkSphere.Api.Models;

public enum NotificationPriority
{
    Low = 0,
    Normal = 1,
    High = 2,
    Critical = 3
}

public static class NotificationCategories
{
    public const string Leave = "Leave";
    public const string Attendance = "Attendance";
    public const string Payroll = "Payroll";
    public const string Performance = "Performance";
    public const string Recruitment = "Recruitment";
    public const string Onboarding = "Onboarding";
    public const string Expenses = "Expenses";
    public const string Shifts = "Shifts";
    public const string Security = "Security";
    public const string General = "General";

    public static readonly IReadOnlyList<string> All =
    [
        Leave,
        Attendance,
        Payroll,
        Performance,
        Recruitment,
        Onboarding,
        Expenses,
        Shifts,
        Security,
        General
    ];

    public static readonly HashSet<string> MandatoryInApp = new(StringComparer.OrdinalIgnoreCase)
    {
        Security
    };

    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return General;

        var trimmed = raw.Trim();
        return trimmed.ToLowerInvariant() switch
        {
            "leave" => Leave,
            "attendance" => Attendance,
            "payroll" => Payroll,
            "performance" => Performance,
            "recruitment" => Recruitment,
            "onboarding" or "offboarding" => Onboarding,
            "expense" or "expenses" => Expenses,
            "shift" or "shifts" or "shiftswap" or "shiftchange" or "overtime" => Shifts,
            "security" or "authentication" => Security,
            _ => General
        };
    }
}
