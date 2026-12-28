using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IShiftAttendanceService
{
    Task<ShiftAssignment?> GetActiveShiftForDateAsync(
        int employeeId,
        DateTime localDate,
        CancellationToken cancellationToken = default);

    Task<string> DetermineCheckInStatusAsync(
        int employeeId,
        DateTime localDate,
        DateTime utcCheckIn,
        TimeSpan fallbackShiftStart,
        TimeSpan fallbackGracePeriod,
        CancellationToken cancellationToken = default);

    Task MarkShiftInProgressIfScheduledAsync(
        int employeeId,
        DateTime localDate,
        CancellationToken cancellationToken = default);

    Task MarkShiftCompletedIfInProgressAsync(
        int employeeId,
        DateTime shiftDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShiftAttendanceComparisonDto>> GetAttendanceComparisonAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default);

    ShiftAttendanceComparisonDto EvaluateComparison(
        DateTime date,
        Employee employee,
        ShiftAssignment? shift,
        Attendance? attendance,
        bool hasApprovedLeave,
        DateTime nowLocal);
}
