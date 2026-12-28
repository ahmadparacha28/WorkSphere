using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftConflictService : IShiftConflictService
{
    private static readonly HashSet<string> HardBlockCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "PAST_DATE",
        "DUPLICATE_ASSIGNMENT",
        "OVERLAPPING_SHIFT"
    };

    private readonly AppDbContext _context;
    private readonly ShiftSchedulingOptions _options;

    public ShiftConflictService(
        AppDbContext context,
        IOptions<ShiftSchedulingOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    public bool IsHardBlock(ShiftConflictDto conflict) => HardBlockCodes.Contains(conflict.Code);

    public async Task<ShiftConflictCheckResult> CheckConflictsAsync(
        ShiftConflictCheckRequest request,
        CancellationToken cancellationToken = default)
    {
        var shiftDate = request.ShiftDate.Date;
        var weekStart = GetWeekStartMonday(shiftDate);
        var weekEnd = weekStart.AddDays(6);
        var queryStart = weekStart.AddDays(-2);
        var queryEnd = weekEnd.AddDays(3);

        var existingAssignments = await _context.ShiftAssignments
            .AsNoTracking()
            .Where(a =>
                a.EmployeeId == request.EmployeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                (!request.ExcludeAssignmentId.HasValue || a.Id != request.ExcludeAssignmentId.Value) &&
                a.ScheduledStart < queryEnd &&
                a.ScheduledEnd > queryStart)
            .ToListAsync(cancellationToken);

        var approvedLeaves = await _context.LeaveRequests
            .AsNoTracking()
            .Where(l =>
                l.EmployeeId == request.EmployeeId &&
                l.Status == "Approved" &&
                l.StartDate <= request.ScheduledEnd.Date &&
                l.EndDate >= shiftDate)
            .ToListAsync(cancellationToken);

        var availabilities = await _context.EmployeeAvailabilities
            .AsNoTracking()
            .Where(av =>
                av.EmployeeId == request.EmployeeId &&
                av.EffectiveFrom <= shiftDate &&
                (!av.EffectiveUntil.HasValue || av.EffectiveUntil.Value >= shiftDate))
            .ToListAsync(cancellationToken);

        var offboardings = await _context.EmployeeOffboardings
            .AsNoTracking()
            .Where(o => o.EmployeeId == request.EmployeeId)
            .ToListAsync(cancellationToken);

        StaffingRequirement? requirement = null;
        int assignedCount = 0;

        if (request.ShiftTemplateId.HasValue)
        {
            requirement = await _context.StaffingRequirements
                .AsNoTracking()
                .FirstOrDefaultAsync(r =>
                    r.IsActive &&
                    r.DepartmentId == request.DepartmentId &&
                    r.ShiftTemplateId == request.ShiftTemplateId.Value &&
                    r.EffectiveFrom <= shiftDate &&
                    (!r.EffectiveUntil.HasValue || r.EffectiveUntil.Value >= shiftDate),
                    cancellationToken);

            if (requirement != null)
            {
                assignedCount = await _context.ShiftAssignments
                    .AsNoTracking()
                    .CountAsync(a =>
                        a.DepartmentId == request.DepartmentId &&
                        a.ShiftTemplateId == request.ShiftTemplateId.Value &&
                        a.ShiftDate == shiftDate &&
                        a.Status != ShiftAssignmentStatus.Cancelled &&
                        (!request.ExcludeAssignmentId.HasValue || a.Id != request.ExcludeAssignmentId.Value),
                        cancellationToken);
            }
        }

        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;

        return EvaluateInMemory(
            request,
            todayLocal,
            existingAssignments,
            approvedLeaves,
            availabilities,
            offboardings,
            requirement,
            assignedCount);
    }

    public ShiftConflictCheckResult EvaluateInMemory(
        ShiftConflictCheckRequest request,
        DateTime todayLocal,
        IReadOnlyCollection<ShiftAssignment> existingAssignments,
        IReadOnlyCollection<LeaveRequest> approvedLeaves,
        IReadOnlyCollection<EmployeeAvailability> availabilities,
        IReadOnlyCollection<EmployeeOffboarding> offboardings,
        StaffingRequirement? staffingRequirement = null,
        int assignedCountForRequirement = 0)
    {
        var conflicts = new List<ShiftConflictDto>();
        var shiftDate = request.ShiftDate.Date;

        // 1. Past date
        if (shiftDate < todayLocal.Date)
        {
            conflicts.Add(new ShiftConflictDto(
                "PAST_DATE",
                nameof(ShiftConflictSeverity.Critical),
                "Cannot assign a shift to a past date.",
                request.EmployeeId,
                shiftDate));
        }

        // 2. Inactive / offboarded employee
        var offboarded = offboardings.FirstOrDefault(o =>
            o.EmployeeId == request.EmployeeId &&
            (string.Equals(o.Status, "Completed", StringComparison.OrdinalIgnoreCase) ||
             o.LastWorkingDate.Date < shiftDate));

        if (offboarded != null)
        {
            conflicts.Add(new ShiftConflictDto(
                "EMPLOYEE_OFFBOARDED",
                nameof(ShiftConflictSeverity.Critical),
                $"Employee is offboarded or past last working date ({offboarded.LastWorkingDate:yyyy-MM-dd}).",
                request.EmployeeId,
                shiftDate));
        }

        var activeForEmployee = existingAssignments
            .Where(a =>
                a.EmployeeId == request.EmployeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                (!request.ExcludeAssignmentId.HasValue || a.Id != request.ExcludeAssignmentId.Value))
            .ToList();

        // 3. Duplicate assignment (same employee + template + date)
        if (request.ShiftTemplateId.HasValue)
        {
            var duplicate = activeForEmployee.FirstOrDefault(a =>
                a.ShiftTemplateId == request.ShiftTemplateId.Value &&
                a.ShiftDate.Date == shiftDate);

            if (duplicate != null)
            {
                conflicts.Add(new ShiftConflictDto(
                    "DUPLICATE_ASSIGNMENT",
                    nameof(ShiftConflictSeverity.Critical),
                    "Employee already has this shift template assigned on this date.",
                    request.EmployeeId,
                    shiftDate,
                    duplicate.Id));
            }
        }

        // 4. Overlapping assignment
        var overlap = activeForEmployee.FirstOrDefault(a =>
            a.ScheduledStart < request.ScheduledEnd &&
            a.ScheduledEnd > request.ScheduledStart);

        if (overlap != null)
        {
            conflicts.Add(new ShiftConflictDto(
                "OVERLAPPING_SHIFT",
                nameof(ShiftConflictSeverity.Critical),
                $"Overlaps with existing shift ({overlap.ScheduledStart:yyyy-MM-dd HH:mm}–{overlap.ScheduledEnd:HH:mm}).",
                request.EmployeeId,
                shiftDate,
                overlap.Id));
        }

        // 5. Approved leave conflict (authoritative over availability)
        var leaveConflict = approvedLeaves.FirstOrDefault(l =>
            l.EmployeeId == request.EmployeeId &&
            string.Equals(l.Status, "Approved", StringComparison.OrdinalIgnoreCase) &&
            l.StartDate.Date <= request.ScheduledEnd.Date &&
            l.EndDate.Date >= shiftDate);

        if (leaveConflict != null)
        {
            conflicts.Add(new ShiftConflictDto(
                "APPROVED_LEAVE",
                nameof(ShiftConflictSeverity.Critical),
                $"Employee has approved {leaveConflict.LeaveType} ({leaveConflict.StartDate:yyyy-MM-dd} to {leaveConflict.EndDate:yyyy-MM-dd}).",
                request.EmployeeId,
                shiftDate));
        }

        // 6. Minimum rest period between adjacent shifts
        if (_options.MinimumRestHoursBetweenShifts > 0)
        {
            var minRest = TimeSpan.FromHours(_options.MinimumRestHoursBetweenShifts);
            var insufficientRest = activeForEmployee.FirstOrDefault(a =>
            {
                if (a.ScheduledStart < request.ScheduledEnd && a.ScheduledEnd > request.ScheduledStart)
                    return false; // Already reported as overlap

                var gap = a.ScheduledEnd <= request.ScheduledStart
                    ? request.ScheduledStart - a.ScheduledEnd
                    : a.ScheduledStart - request.ScheduledEnd;

                return gap < minRest;
            });

            if (insufficientRest != null)
            {
                var actualGap = insufficientRest.ScheduledEnd <= request.ScheduledStart
                    ? request.ScheduledStart - insufficientRest.ScheduledEnd
                    : insufficientRest.ScheduledStart - request.ScheduledEnd;

                conflicts.Add(new ShiftConflictDto(
                    "INSUFFICIENT_REST",
                    nameof(ShiftConflictSeverity.Critical),
                    $"Only {actualGap.TotalHours:0.#}h rest between shifts (configured minimum is {_options.MinimumRestHoursBetweenShifts}h).",
                    request.EmployeeId,
                    shiftDate,
                    insufficientRest.Id));
            }
        }

        // 7. Availability check (date-specific override takes precedence over recurring weekday)
        var relevantAvailabilities = availabilities
            .Where(av =>
                av.EmployeeId == request.EmployeeId &&
                av.EffectiveFrom.Date <= shiftDate &&
                (!av.EffectiveUntil.HasValue || av.EffectiveUntil.Value.Date >= shiftDate))
            .ToList();

        var specificRule = relevantAvailabilities.FirstOrDefault(av =>
            av.SpecificDate.HasValue && av.SpecificDate.Value.Date == shiftDate);

        var applicableRule = specificRule ?? relevantAvailabilities.FirstOrDefault(av =>
            !av.SpecificDate.HasValue && av.DayOfWeek == shiftDate.DayOfWeek);

        if (applicableRule != null)
        {
            if (!applicableRule.IsAvailable)
            {
                conflicts.Add(new ShiftConflictDto(
                    "OUTSIDE_AVAILABILITY",
                    nameof(ShiftConflictSeverity.Warning),
                    $"Employee is marked unavailable on {shiftDate:yyyy-MM-dd}.",
                    request.EmployeeId,
                    shiftDate));
            }
            else if (applicableRule.AvailableFrom.HasValue && applicableRule.AvailableUntil.HasValue)
            {
                var shiftStartTime = request.ScheduledStart.TimeOfDay;
                var shiftEndTime = request.ScheduledEnd.Date > request.ScheduledStart.Date
                    ? TimeSpan.FromDays(1) + request.ScheduledEnd.TimeOfDay
                    : request.ScheduledEnd.TimeOfDay;

                var withinWindow = shiftStartTime >= applicableRule.AvailableFrom.Value &&
                                   shiftEndTime <= applicableRule.AvailableUntil.Value;

                if (!withinWindow)
                {
                    conflicts.Add(new ShiftConflictDto(
                        "OUTSIDE_AVAILABILITY",
                        nameof(ShiftConflictSeverity.Warning),
                        $"Shift falls outside employee's declared availability ({applicableRule.AvailableFrom:hh\\:mm}–{applicableRule.AvailableUntil:hh\\:mm}).",
                        request.EmployeeId,
                        shiftDate));
                }
            }
        }

        // 8. Weekly scheduled hours threshold
        if (_options.MaxWeeklyScheduledHours > 0)
        {
            var weekStart = GetWeekStartMonday(shiftDate);
            var weekEnd = weekStart.AddDays(6);

            var existingWeekHours = activeForEmployee
                .Where(a => a.ShiftDate.Date >= weekStart && a.ShiftDate.Date <= weekEnd)
                .Sum(a => ShiftSchedulingTimeHelper.CalculateNetHours(a.ScheduledStart, a.ScheduledEnd, a.BreakDurationMinutes));

            var thisShiftHours = ShiftSchedulingTimeHelper.CalculateNetHours(
                request.ScheduledStart, request.ScheduledEnd, request.BreakDurationMinutes);

            var totalHours = existingWeekHours + thisShiftHours;
            if (totalHours > _options.MaxWeeklyScheduledHours)
            {
                conflicts.Add(new ShiftConflictDto(
                    "WEEKLY_HOURS_EXCEEDED",
                    nameof(ShiftConflictSeverity.Warning),
                    $"Projected weekly hours ({totalHours:0.##}h) exceed configured limit ({_options.MaxWeeklyScheduledHours}h).",
                    request.EmployeeId,
                    shiftDate));
            }
        }

        // 9. Staffing requirement informational warning (if understaffed even after this assignment)
        if (staffingRequirement != null && staffingRequirement.IsActive)
        {
            var projected = assignedCountForRequirement + 1;
            if (projected < staffingRequirement.RequiredEmployeeCount)
            {
                conflicts.Add(new ShiftConflictDto(
                    "STAFFING_SHORTAGE",
                    nameof(ShiftConflictSeverity.Warning),
                    $"Shift remains understaffed after this assignment ({projected}/{staffingRequirement.RequiredEmployeeCount}).",
                    request.EmployeeId,
                    shiftDate));
            }
        }

        var hasHardBlock = conflicts.Any(IsHardBlock);
        var hasCritical = conflicts.Any(c => string.Equals(c.Severity, nameof(ShiftConflictSeverity.Critical), StringComparison.OrdinalIgnoreCase));
        var hasWarning = conflicts.Any(c => string.Equals(c.Severity, nameof(ShiftConflictSeverity.Warning), StringComparison.OrdinalIgnoreCase));

        return new ShiftConflictCheckResult(conflicts, hasHardBlock, hasCritical, hasWarning);
    }

    public static DateTime GetWeekStartMonday(DateTime date)
    {
        var diff = (7 + (date.Date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.Date.AddDays(-diff);
    }
}
