using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed record ShiftConflictCheckRequest(
    int EmployeeId,
    int DepartmentId,
    int? ShiftTemplateId,
    DateTime ShiftDate,
    DateTime ScheduledStart,
    DateTime ScheduledEnd,
    int BreakDurationMinutes,
    int? ExcludeAssignmentId = null);

public sealed record ShiftConflictCheckResult(
    IReadOnlyList<ShiftConflictDto> Conflicts,
    bool HasHardBlock,
    bool HasCritical,
    bool HasWarning);

public interface IShiftConflictService
{
    Task<ShiftConflictCheckResult> CheckConflictsAsync(
        ShiftConflictCheckRequest request,
        CancellationToken cancellationToken = default);

    ShiftConflictCheckResult EvaluateInMemory(
        ShiftConflictCheckRequest request,
        DateTime todayLocal,
        IReadOnlyCollection<ShiftAssignment> existingAssignments,
        IReadOnlyCollection<LeaveRequest> approvedLeaves,
        IReadOnlyCollection<EmployeeAvailability> availabilities,
        IReadOnlyCollection<EmployeeOffboarding> offboardings,
        StaffingRequirement? staffingRequirement = null,
        int assignedCountForRequirement = 0);

    bool IsHardBlock(ShiftConflictDto conflict);
}
