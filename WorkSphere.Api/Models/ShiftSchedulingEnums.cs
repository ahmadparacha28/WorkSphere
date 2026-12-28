namespace WorkSphere.Api.Models;

public enum ShiftAssignmentStatus
{
    Scheduled,
    Confirmed,
    InProgress,
    Completed,
    Cancelled,
    Missed
}

public enum ShiftRequestStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled
}

public enum OvertimeApprovalStatus
{
    Pending,
    Approved,
    Rejected
}

public enum ShiftRecurrenceType
{
    None,
    Daily,
    Weekdays,
    Weekly,
    CustomRange
}

public enum ShiftConflictSeverity
{
    Warning,
    Critical
}

public enum StaffingCoverageStatus
{
    FullyStaffed,
    Understaffed,
    Overstaffed
}
