using System.ComponentModel.DataAnnotations;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.DTOs;

// =========================================
// COMMON / PAGINATION / CONFLICTS
// =========================================

public record PagedResponse<T>(
    IReadOnlyList<T> Data,
    int CurrentPage,
    int PageSize,
    int TotalRecords,
    int TotalPages);

public record ShiftConflictDto(
    string Code,
    string Severity,
    string Message,
    int? EmployeeId = null,
    DateTime? Date = null,
    int? ConflictingAssignmentId = null);

// =========================================
// SHIFT TEMPLATES
// =========================================

public class ShiftTemplateCreateDto : IValidatableObject
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public TimeSpan StartTime { get; set; }

    [Required]
    public TimeSpan EndTime { get; set; }

    [Range(0, 720)]
    public int BreakDurationMinutes { get; set; }

    public bool IsOvernight { get; set; }

    public bool IsActive { get; set; } = true;

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartTime < TimeSpan.Zero || StartTime >= TimeSpan.FromDays(1))
        {
            yield return new ValidationResult(
                "StartTime must be between 00:00 and 23:59:59.",
                [nameof(StartTime)]);
        }

        if (EndTime < TimeSpan.Zero || EndTime >= TimeSpan.FromDays(1))
        {
            yield return new ValidationResult(
                "EndTime must be between 00:00 and 23:59:59.",
                [nameof(EndTime)]);
        }

        if (BreakDurationMinutes < 0)
        {
            yield return new ValidationResult(
                "Break duration cannot be negative.",
                [nameof(BreakDurationMinutes)]);
        }

        TimeSpan duration;
        if (IsOvernight)
        {
            duration = EndTime <= StartTime
                ? (TimeSpan.FromDays(1) - StartTime) + EndTime
                : EndTime - StartTime;
        }
        else
        {
            if (EndTime <= StartTime)
            {
                yield return new ValidationResult(
                    "EndTime must be after StartTime for non-overnight shifts. Enable IsOvernight for shifts crossing midnight.",
                    [nameof(EndTime), nameof(IsOvernight)]);
                yield break;
            }

            duration = EndTime - StartTime;
        }

        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromHours(24))
        {
            yield return new ValidationResult(
                "Shift duration must be greater than 0 and no more than 24 hours.",
                [nameof(StartTime), nameof(EndTime)]);
        }
        else if (BreakDurationMinutes >= duration.TotalMinutes)
        {
            yield return new ValidationResult(
                "Break duration must be less than the total shift duration.",
                [nameof(BreakDurationMinutes)]);
        }
    }
}

public class ShiftTemplateUpdateDto : ShiftTemplateCreateDto
{
}

public record ShiftTemplateResponseDto(
    int Id,
    string Name,
    string Description,
    TimeSpan StartTime,
    TimeSpan EndTime,
    int BreakDurationMinutes,
    bool IsOvernight,
    decimal TotalDurationHours,
    decimal NetWorkingHours,
    bool IsActive,
    int? DepartmentId,
    string? DepartmentName,
    DateTime CreatedAt,
    DateTime UpdatedAt);

// =========================================
// SHIFT ASSIGNMENTS & BULK SCHEDULING
// =========================================

public class ShiftAssignmentCreateDto : IValidatableObject
{
    [Required]
    [Range(1, int.MaxValue)]
    public int EmployeeId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ShiftTemplateId { get; set; }

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; set; }

    [Required]
    public DateTime ShiftDate { get; set; }

    public DateTime? ScheduledStart { get; set; }

    public DateTime? ScheduledEnd { get; set; }

    [Range(0, 720)]
    public int? BreakDurationMinutes { get; set; }

    public bool? IsOvernight { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public bool AllowOverride { get; set; }

    [StringLength(500)]
    public string? OverrideReason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!ShiftTemplateId.HasValue && (!ScheduledStart.HasValue || !ScheduledEnd.HasValue))
        {
            yield return new ValidationResult(
                "Either ShiftTemplateId or both ScheduledStart and ScheduledEnd must be provided.",
                [nameof(ShiftTemplateId), nameof(ScheduledStart), nameof(ScheduledEnd)]);
        }

        if (ScheduledStart.HasValue && ScheduledEnd.HasValue)
        {
            if (ScheduledEnd.Value <= ScheduledStart.Value)
            {
                yield return new ValidationResult(
                    "ScheduledEnd must be after ScheduledStart.",
                    [nameof(ScheduledEnd)]);
            }

            var minutes = (ScheduledEnd.Value - ScheduledStart.Value).TotalMinutes;
            if (minutes > 24 * 60)
            {
                yield return new ValidationResult(
                    "A single shift assignment cannot exceed 24 hours.",
                    [nameof(ScheduledEnd)]);
            }

            if (BreakDurationMinutes.HasValue && BreakDurationMinutes.Value >= minutes)
            {
                yield return new ValidationResult(
                    "Break duration must be less than the shift duration.",
                    [nameof(BreakDurationMinutes)]);
            }
        }

        if (AllowOverride && string.IsNullOrWhiteSpace(OverrideReason))
        {
            yield return new ValidationResult(
                "OverrideReason is required when AllowOverride is enabled.",
                [nameof(OverrideReason)]);
        }
    }
}

public class ShiftAssignmentUpdateDto : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int? EmployeeId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ShiftTemplateId { get; set; }

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; set; }

    [Required]
    public DateTime ShiftDate { get; set; }

    public DateTime? ScheduledStart { get; set; }

    public DateTime? ScheduledEnd { get; set; }

    [Range(0, 720)]
    public int? BreakDurationMinutes { get; set; }

    public bool? IsOvernight { get; set; }

    public ShiftAssignmentStatus? Status { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public bool AllowOverride { get; set; }

    [StringLength(500)]
    public string? OverrideReason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ScheduledStart.HasValue && ScheduledEnd.HasValue)
        {
            if (ScheduledEnd.Value <= ScheduledStart.Value)
            {
                yield return new ValidationResult(
                    "ScheduledEnd must be after ScheduledStart.",
                    [nameof(ScheduledEnd)]);
            }

            var minutes = (ScheduledEnd.Value - ScheduledStart.Value).TotalMinutes;
            if (minutes > 24 * 60)
            {
                yield return new ValidationResult(
                    "A single shift assignment cannot exceed 24 hours.",
                    [nameof(ScheduledEnd)]);
            }

            if (BreakDurationMinutes.HasValue && BreakDurationMinutes.Value >= minutes)
            {
                yield return new ValidationResult(
                    "Break duration must be less than the shift duration.",
                    [nameof(BreakDurationMinutes)]);
            }
        }

        if (AllowOverride && string.IsNullOrWhiteSpace(OverrideReason))
        {
            yield return new ValidationResult(
                "OverrideReason is required when AllowOverride is enabled.",
                [nameof(OverrideReason)]);
        }
    }
}

public class BulkShiftAssignmentDto : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; set; }

    [Required]
    [MinLength(1)]
    public List<int> EmployeeIds { get; set; } = [];

    [Required]
    [Range(1, int.MaxValue)]
    public int ShiftTemplateId { get; set; }

    [Required]
    public DateTime StartDate { get; set; }

    [Required]
    public DateTime EndDate { get; set; }

    public ShiftRecurrenceType RecurrenceType { get; set; } = ShiftRecurrenceType.None;

    public List<DayOfWeek> DaysOfWeek { get; set; } = [];

    [StringLength(500)]
    public string? Notes { get; set; }

    public bool AllowOverride { get; set; }

    [StringLength(500)]
    public string? OverrideReason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndDate.Date < StartDate.Date)
        {
            yield return new ValidationResult(
                "EndDate cannot be before StartDate.",
                [nameof(EndDate)]);
        }

        if ((EndDate.Date - StartDate.Date).TotalDays > 366)
        {
            yield return new ValidationResult(
                "Bulk assignment date range cannot exceed 366 days.",
                [nameof(EndDate)]);
        }

        if (EmployeeIds.Any(id => id <= 0))
        {
            yield return new ValidationResult(
                "All EmployeeIds must be positive integers.",
                [nameof(EmployeeIds)]);
        }

        if (RecurrenceType == ShiftRecurrenceType.Weekdays && DaysOfWeek.Count == 0)
        {
            yield return new ValidationResult(
                "Select at least one weekday when RecurrenceType is Weekdays.",
                [nameof(DaysOfWeek)]);
        }

        if (AllowOverride && string.IsNullOrWhiteSpace(OverrideReason))
        {
            yield return new ValidationResult(
                "OverrideReason is required when AllowOverride is enabled.",
                [nameof(OverrideReason)]);
        }
    }
}

public class ShiftAssignmentCancelDto
{
    [StringLength(500)]
    public string? Reason { get; set; }
}

public record ShiftAssignmentResponseDto(
    int Id,
    int EmployeeId,
    string EmployeeName,
    int? ShiftTemplateId,
    string? ShiftTemplateName,
    int DepartmentId,
    string DepartmentName,
    DateTime ShiftDate,
    DateTime ScheduledStart,
    DateTime ScheduledEnd,
    int BreakDurationMinutes,
    decimal ScheduledHours,
    bool IsOvernight,
    string Status,
    string? Notes,
    int? AssignedByEmployeeId,
    string? AssignedByUserId,
    string? OverrideReason,
    string? ConflictDetails,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record BulkAssignmentPreviewItemDto(
    int EmployeeId,
    string EmployeeName,
    DateTime ShiftDate,
    DateTime ScheduledStart,
    DateTime ScheduledEnd,
    bool HasBlockingConflict,
    IReadOnlyList<ShiftConflictDto> Conflicts);

public record BulkAssignmentPreviewResponseDto(
    int TotalPlanned,
    int ValidCount,
    int WarningCount,
    int ConflictCount,
    IReadOnlyList<BulkAssignmentPreviewItemDto> Items);

// =========================================
// SHIFT SWAP REQUESTS
// =========================================

public class ShiftSwapRequestCreateDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int OriginalShiftAssignmentId { get; set; }

    [Range(1, int.MaxValue)]
    public int? TargetEmployeeId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ProposedShiftAssignmentId { get; set; }

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Reason { get; set; } = string.Empty;
}

public class ShiftSwapTargetResponseDto
{
    public bool Accepted { get; set; }

    [Range(1, int.MaxValue)]
    public int? ProposedShiftAssignmentId { get; set; }

    [StringLength(1000)]
    public string? Comments { get; set; }
}

public class ShiftRequestDecisionDto
{
    [StringLength(1000)]
    public string? ReviewComments { get; set; }
}

public class ShiftRequestRejectDto
{
    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string ReviewComments { get; set; } = string.Empty;
}

public record ShiftSwapRequestResponseDto(
    int Id,
    int RequestedByEmployeeId,
    string RequestedByEmployeeName,
    int? TargetEmployeeId,
    string? TargetEmployeeName,
    int OriginalShiftAssignmentId,
    DateTime OriginalShiftDate,
    DateTime OriginalShiftStart,
    DateTime OriginalShiftEnd,
    int? ProposedShiftAssignmentId,
    DateTime? ProposedShiftDate,
    DateTime? ProposedShiftStart,
    DateTime? ProposedShiftEnd,
    DateTime RequestDate,
    string Reason,
    string Status,
    bool? TargetAccepted,
    DateTime? TargetRespondedAt,
    int? ReviewedByEmployeeId,
    string? ReviewedByName,
    string? ReviewComments,
    DateTime? ReviewedAt,
    DateTime CreatedAt);

// =========================================
// SHIFT CHANGE REQUESTS
// =========================================

public class ShiftChangeRequestCreateDto : IValidatableObject
{
    [Required]
    [Range(1, int.MaxValue)]
    public int ShiftAssignmentId { get; set; }

    [Required]
    public DateTime RequestedStart { get; set; }

    [Required]
    public DateTime RequestedEnd { get; set; }

    [Range(0, 720)]
    public int? RequestedBreakDurationMinutes { get; set; }

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Reason { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (RequestedEnd <= RequestedStart)
        {
            yield return new ValidationResult(
                "RequestedEnd must be after RequestedStart.",
                [nameof(RequestedEnd)]);
        }

        var minutes = (RequestedEnd - RequestedStart).TotalMinutes;
        if (minutes > 24 * 60)
        {
            yield return new ValidationResult(
                "Requested shift duration cannot exceed 24 hours.",
                [nameof(RequestedEnd)]);
        }

        if (RequestedBreakDurationMinutes.HasValue && RequestedBreakDurationMinutes.Value >= minutes)
        {
            yield return new ValidationResult(
                "Requested break duration must be less than the requested shift duration.",
                [nameof(RequestedBreakDurationMinutes)]);
        }
    }
}

public record ShiftChangeRequestResponseDto(
    int Id,
    int EmployeeId,
    string EmployeeName,
    int ShiftAssignmentId,
    DateTime CurrentStart,
    DateTime CurrentEnd,
    DateTime RequestedStart,
    DateTime RequestedEnd,
    int? RequestedBreakDurationMinutes,
    string Reason,
    string Status,
    int? ReviewedByEmployeeId,
    string? ReviewedByName,
    string? ReviewComments,
    DateTime CreatedAt,
    DateTime? ReviewedAt);

// =========================================
// EMPLOYEE AVAILABILITY
// =========================================

public class EmployeeAvailabilityDto : IValidatableObject
{
    public DayOfWeek DayOfWeek { get; set; }

    public DateTime? SpecificDate { get; set; }

    public TimeSpan? AvailableFrom { get; set; }

    public TimeSpan? AvailableUntil { get; set; }

    public bool IsAvailable { get; set; } = true;

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveUntil { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EffectiveUntil.HasValue && EffectiveUntil.Value.Date < EffectiveFrom.Date)
        {
            yield return new ValidationResult(
                "EffectiveUntil cannot be before EffectiveFrom.",
                [nameof(EffectiveUntil)]);
        }

        if (IsAvailable && AvailableFrom.HasValue && AvailableUntil.HasValue &&
            AvailableUntil.Value <= AvailableFrom.Value)
        {
            yield return new ValidationResult(
                "AvailableUntil must be after AvailableFrom.",
                [nameof(AvailableUntil)]);
        }

        if (AvailableFrom.HasValue && (AvailableFrom.Value < TimeSpan.Zero || AvailableFrom.Value >= TimeSpan.FromDays(1)))
        {
            yield return new ValidationResult(
                "AvailableFrom must be a valid time of day.",
                [nameof(AvailableFrom)]);
        }

        if (AvailableUntil.HasValue && (AvailableUntil.Value < TimeSpan.Zero || AvailableUntil.Value > TimeSpan.FromDays(1)))
        {
            yield return new ValidationResult(
                "AvailableUntil must be a valid time of day.",
                [nameof(AvailableUntil)]);
        }
    }
}

public record EmployeeAvailabilityResponseDto(
    int Id,
    int EmployeeId,
    string EmployeeName,
    string DepartmentName,
    DayOfWeek DayOfWeek,
    DateTime? SpecificDate,
    TimeSpan? AvailableFrom,
    TimeSpan? AvailableUntil,
    bool IsAvailable,
    DateTime EffectiveFrom,
    DateTime? EffectiveUntil,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

// =========================================
// OVERTIME RECORDS
// =========================================

public class OvertimeDecisionDto
{
    [StringLength(1000)]
    public string? ReviewComments { get; set; }
}

public class OvertimeRejectDto
{
    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string ReviewComments { get; set; } = string.Empty;
}

public record OvertimeRecordResponseDto(
    int Id,
    int EmployeeId,
    string EmployeeName,
    string DepartmentName,
    int? ShiftAssignmentId,
    DateTime? ShiftDate,
    int? AttendanceId,
    decimal RegularHours,
    decimal OvertimeHours,
    string ApprovalStatus,
    int? ApprovedByEmployeeId,
    string? ApprovedByName,
    DateTime? ApprovedAt,
    string? ReviewComments,
    string? Notes,
    DateTime CreatedAt);

// =========================================
// STAFFING REQUIREMENTS & COVERAGE
// =========================================

public class StaffingRequirementDto : IValidatableObject
{
    [Required]
    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }

    [Required]
    [Range(1, int.MaxValue)]
    public int ShiftTemplateId { get; set; }

    [Required]
    [Range(1, 1000)]
    public int RequiredEmployeeCount { get; set; }

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveUntil { get; set; }

    public bool IsActive { get; set; } = true;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EffectiveUntil.HasValue && EffectiveUntil.Value.Date < EffectiveFrom.Date)
        {
            yield return new ValidationResult(
                "EffectiveUntil cannot be before EffectiveFrom.",
                [nameof(EffectiveUntil)]);
        }
    }
}

public record StaffingRequirementResponseDto(
    int Id,
    int DepartmentId,
    string DepartmentName,
    int ShiftTemplateId,
    string ShiftTemplateName,
    int RequiredEmployeeCount,
    DateTime EffectiveFrom,
    DateTime? EffectiveUntil,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record StaffingCoverageItemDto(
    DateTime Date,
    int DepartmentId,
    string DepartmentName,
    int ShiftTemplateId,
    string ShiftTemplateName,
    int RequiredCount,
    int AssignedCount,
    int GapCount,
    string CoverageStatus);

public record RosterDepartmentSummaryDto(
    int DepartmentId,
    string DepartmentName,
    int AssignmentCount,
    int EmployeeCount,
    decimal TotalScheduledHours);

public record ShiftRosterResponseDto(
    string View,
    DateTime FromDate,
    DateTime ToDate,
    int TotalAssignments,
    int UniqueEmployees,
    decimal TotalScheduledHours,
    int ConflictCount,
    IReadOnlyList<ShiftAssignmentResponseDto> Assignments,
    IReadOnlyList<RosterDepartmentSummaryDto> DepartmentSummary,
    IReadOnlyList<StaffingCoverageItemDto> Coverage);

public record MyShiftsOverviewResponseDto(
    string View,
    DateTime FromDate,
    DateTime ToDate,
    decimal TotalScheduledHours,
    ShiftAssignmentResponseDto? TodayShift,
    ShiftAssignmentResponseDto? UpcomingShift,
    IReadOnlyList<ShiftAssignmentResponseDto> Shifts);

public record EligibleColleagueDto(
    int EmployeeId,
    string FullName,
    int DepartmentId,
    string DepartmentName,
    string Position);

public record ShiftAttendanceComparisonDto(
    DateTime Date,
    int EmployeeId,
    string EmployeeName,
    string DepartmentName,
    int? ShiftAssignmentId,
    string? ShiftName,
    DateTime? ScheduledStart,
    DateTime? ScheduledEnd,
    int BreakDurationMinutes,
    decimal ScheduledHours,
    int? AttendanceId,
    DateTime? ActualCheckIn,
    DateTime? ActualCheckOut,
    decimal ActualHours,
    decimal VarianceHours,
    int LateMinutes,
    int EarlyDepartureMinutes,
    int OvertimeMinutes,
    bool IsOvernight,
    string AttendanceStatus,
    IReadOnlyList<string> Indicators);

public record ApprovedOvertimePayrollSummaryDto(
    int EmployeeId,
    string EmployeeName,
    string DepartmentName,
    int Month,
    int Year,
    int ApprovedRecordCount,
    decimal TotalRegularHours,
    decimal TotalApprovedOvertimeHours);

// =========================================
// REPORTS & ANALYTICS
// =========================================

public record ShiftDistributionItemDto(
    string Name,
    int Count,
    decimal TotalHours);

public record MonthlyHoursTrendDto(
    int Year,
    int Month,
    int AssignmentCount,
    decimal TotalScheduledHours);

public record ShiftSummaryReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int TotalAssignments,
    int CancelledAssignments,
    int UniqueEmployees,
    decimal TotalScheduledHours,
    int OverrideCount,
    int SwapTotal,
    int SwapApproved,
    int SwapPending,
    int SwapRejected,
    IReadOnlyList<ShiftDistributionItemDto> ByShiftType,
    IReadOnlyList<ShiftDistributionItemDto> ByDepartment,
    IReadOnlyList<MonthlyHoursTrendDto> MonthlyTrend);

public record ShiftCoverageReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int TotalSlots,
    int FullyStaffedCount,
    int UnderstaffedCount,
    int OverstaffedCount,
    int TotalMissingStaff,
    IReadOnlyList<StaffingCoverageItemDto> Items);

public record EmployeeAttendanceSummaryRowDto(
    int EmployeeId,
    string EmployeeName,
    string DepartmentName,
    int ScheduledShifts,
    int OnTimeCount,
    int LateCount,
    int EarlyDepartureCount,
    int OvertimeCount,
    int AbsentCount,
    int LeaveDays,
    int RestDays,
    decimal ScheduledHours,
    decimal ActualHours,
    decimal VarianceHours);

public record ShiftAttendanceReportDto(
    DateTime FromDate,
    DateTime ToDate,
    decimal TotalScheduledHours,
    decimal TotalActualHours,
    decimal TotalVarianceHours,
    int TotalOnTime,
    int TotalLate,
    int TotalEarlyDeparture,
    int TotalOvertime,
    int TotalAbsent,
    int TotalLeave,
    IReadOnlyList<EmployeeAttendanceSummaryRowDto> Employees);

public record OvertimeTrendItemDto(
    int Year,
    int Month,
    decimal PendingHours,
    decimal ApprovedHours,
    decimal RejectedHours);

public record ShiftOvertimeReportDto(
    DateTime FromDate,
    DateTime ToDate,
    int TotalRecords,
    decimal TotalPendingHours,
    decimal TotalApprovedHours,
    decimal TotalRejectedHours,
    IReadOnlyList<ShiftDistributionItemDto> ByDepartment,
    IReadOnlyList<OvertimeTrendItemDto> MonthlyTrend);
