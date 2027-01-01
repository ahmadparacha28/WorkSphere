using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftAttendanceService : IShiftAttendanceService
{
    private const int MaxRangeDays = 93;

    private readonly AppDbContext _context;
    private readonly ShiftSchedulingOptions _options;
    private readonly IWorkCalendarService _workCalendar;

    public ShiftAttendanceService(
        AppDbContext context,
        IOptions<ShiftSchedulingOptions> options,
        IWorkCalendarService workCalendar)
    {
        _context = context;
        _options = options.Value;
        _workCalendar = workCalendar;
    }

    public async Task<ShiftAssignment?> GetActiveShiftForDateAsync(
        int employeeId,
        DateTime localDate,
        CancellationToken cancellationToken = default)
    {
        var date = localDate.Date;
        return await _context.ShiftAssignments
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.ShiftDate == date &&
                a.Status != ShiftAssignmentStatus.Cancelled)
            .OrderBy(a => a.ScheduledStart)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string> DetermineCheckInStatusAsync(
        int employeeId,
        DateTime localDate,
        DateTime utcCheckIn,
        TimeSpan fallbackShiftStart,
        TimeSpan fallbackGracePeriod,
        CancellationToken cancellationToken = default)
    {
        var timeZone = await _workCalendar.GetOrganizationTimeZoneAsync(cancellationToken);
        var utc = DateTime.SpecifyKind(utcCheckIn, DateTimeKind.Utc);
        var localCheckIn = TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone);
        var shift = await GetActiveShiftForDateAsync(employeeId, localDate, cancellationToken);

        if (shift != null)
        {
            var grace = TimeSpan.FromMinutes(Math.Max(0, _options.GracePeriodMinutes));
            return localCheckIn > shift.ScheduledStart + grace ? "Late" : "Present";
        }

        var allowed = fallbackShiftStart + fallbackGracePeriod;
        return localCheckIn.TimeOfDay > allowed ? "Late" : "Present";
    }

    public async Task MarkShiftInProgressIfScheduledAsync(
        int employeeId,
        DateTime localDate,
        CancellationToken cancellationToken = default)
    {
        var shift = await GetActiveShiftForDateAsync(employeeId, localDate, cancellationToken);
        if (shift != null &&
            (shift.Status == ShiftAssignmentStatus.Scheduled ||
             shift.Status == ShiftAssignmentStatus.Confirmed))
        {
            shift.Status = ShiftAssignmentStatus.InProgress;
            shift.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task MarkShiftCompletedIfInProgressAsync(
        int employeeId,
        DateTime shiftDate,
        CancellationToken cancellationToken = default)
    {
        var date = shiftDate.Date;
        var shift = await _context.ShiftAssignments
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.ShiftDate == date &&
                a.Status == ShiftAssignmentStatus.InProgress)
            .OrderBy(a => a.ScheduledStart)
            .FirstOrDefaultAsync(cancellationToken);

        if (shift != null)
        {
            shift.Status = ShiftAssignmentStatus.Completed;
            shift.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<ShiftAttendanceComparisonDto>> GetAttendanceComparisonAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default)
    {
        var start = fromDate.Date;
        var end = toDate.Date;
        if (end < start)
            throw new ShiftOperationException("toDate cannot be before fromDate.");
        if ((end - start).TotalDays > MaxRangeDays)
            throw new ShiftOperationException($"Comparison range cannot exceed {MaxRangeDays} days.");

        var employeeQuery = _context.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .AsQueryable();

        if (departmentId.HasValue)
            employeeQuery = employeeQuery.Where(e => e.DepartmentId == departmentId.Value);

        if (employeeId.HasValue)
            employeeQuery = employeeQuery.Where(e => e.Id == employeeId.Value);

        var employees = await employeeQuery
            .OrderBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ToListAsync(cancellationToken);

        if (employees.Count == 0)
            return [];

        var empIds = employees.Select(e => e.Id).ToList();

        var shifts = await _context.ShiftAssignments
            .AsNoTracking()
            .Where(a =>
                empIds.Contains(a.EmployeeId) &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ShiftDate >= start &&
                a.ShiftDate <= end)
            .ToListAsync(cancellationToken);

        var attendances = await _context.Attendances
            .AsNoTracking()
            .Where(a =>
                empIds.Contains(a.EmployeeId) &&
                a.Date >= start &&
                a.Date <= end)
            .ToListAsync(cancellationToken);

        var leaves = await _context.LeaveRequests
            .AsNoTracking()
            .Where(l =>
                empIds.Contains(l.EmployeeId) &&
                l.Status == "Approved" &&
                l.StartDate <= end &&
                l.EndDate >= start)
            .ToListAsync(cancellationToken);

        var shiftLookup = shifts
            .GroupBy(s => (s.EmployeeId, s.ShiftDate.Date))
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.ScheduledStart).First());

        var attendanceLookup = attendances
            .ToDictionary(a => (a.EmployeeId, a.Date.Date));

        var nowLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId);
        var results = new List<ShiftAttendanceComparisonDto>();

        for (var date = start; date <= end; date = date.AddDays(1))
        {
            foreach (var employee in employees)
            {
                shiftLookup.TryGetValue((employee.Id, date), out var shift);
                attendanceLookup.TryGetValue((employee.Id, date), out var attendance);

                var hasApprovedLeave = leaves.Any(l =>
                    l.EmployeeId == employee.Id &&
                    l.StartDate.Date <= date &&
                    l.EndDate.Date >= date);

                results.Add(EvaluateComparison(date, employee, shift, attendance, hasApprovedLeave, nowLocal));
            }
        }

        return results;
    }

    public ShiftAttendanceComparisonDto EvaluateComparison(
        DateTime date,
        Employee employee,
        ShiftAssignment? shift,
        Attendance? attendance,
        bool hasApprovedLeave,
        DateTime nowLocal)
    {
        var day = date.Date;
        var employeeName = $"{employee.FirstName} {employee.LastName}";
        var departmentName = employee.Department?.Name ?? "Unassigned";
        var breakMinutes = shift?.BreakDurationMinutes ?? 0;
        var scheduledHours = shift != null
            ? ShiftSchedulingTimeHelper.CalculateNetHours(shift.ScheduledStart, shift.ScheduledEnd, breakMinutes)
            : 0m;

        var indicators = new List<string>();
        decimal actualHours = 0m;
        int lateMinutes = 0;
        int earlyDepartureMinutes = 0;
        int overtimeMinutes = 0;
        string attendanceStatus;

        if (attendance == null)
        {
            if (hasApprovedLeave)
            {
                attendanceStatus = "Leave";
                indicators.Add("Leave");
            }
            else if (shift == null)
            {
                attendanceStatus = "Rest Day";
                indicators.Add("Rest Day");
            }
            else if (nowLocal > shift.ScheduledEnd)
            {
                attendanceStatus = "Absent";
                indicators.Add("Absent");
            }
            else
            {
                attendanceStatus = "Scheduled";
            }
        }
        else
        {
            attendanceStatus = attendance.Status;

            if (string.Equals(attendance.Status, "Absent", StringComparison.OrdinalIgnoreCase))
            {
                indicators.Add("Absent");
            }
            else
            {
                DateTime? localCheckIn = attendance.CheckIn.HasValue
                    ? ShiftSchedulingTimeHelper.ToLocalTime(attendance.CheckIn.Value, _options.TimeZoneId)
                    : null;
                DateTime? localCheckOut = attendance.CheckOut.HasValue
                    ? ShiftSchedulingTimeHelper.ToLocalTime(attendance.CheckOut.Value, _options.TimeZoneId)
                    : null;

                if (shift != null && localCheckIn.HasValue)
                {
                    var allowedStart = shift.ScheduledStart.AddMinutes(Math.Max(0, _options.GracePeriodMinutes));
                    if (localCheckIn.Value > allowedStart)
                    {
                        lateMinutes = (int)Math.Ceiling((localCheckIn.Value - shift.ScheduledStart).TotalMinutes);
                        indicators.Add("Late");
                    }
                    else
                    {
                        indicators.Add("On Time");
                    }
                }
                else if (string.Equals(attendance.Status, "Late", StringComparison.OrdinalIgnoreCase))
                {
                    indicators.Add("Late");
                }
                else if (string.Equals(attendance.Status, "Present", StringComparison.OrdinalIgnoreCase))
                {
                    indicators.Add("On Time");
                }

                if (localCheckIn.HasValue && localCheckOut.HasValue && localCheckOut.Value >= localCheckIn.Value)
                {
                    var rawMinutes = (localCheckOut.Value - localCheckIn.Value).TotalMinutes;
                    var appliedBreak = rawMinutes > breakMinutes ? breakMinutes : 0;
                    actualHours = Math.Round((decimal)((rawMinutes - appliedBreak) / 60.0), 2, MidpointRounding.AwayFromZero);

                    if (shift != null)
                    {
                        var allowedEnd = shift.ScheduledEnd.AddMinutes(-Math.Max(0, _options.EarlyDepartureGraceMinutes));
                        if (localCheckOut.Value < allowedEnd)
                        {
                            earlyDepartureMinutes = (int)Math.Ceiling((shift.ScheduledEnd - localCheckOut.Value).TotalMinutes);
                            indicators.Add("Early Departure");
                        }

                        var extraMinutes = (int)Math.Floor((actualHours - scheduledHours) * 60m);
                        if (extraMinutes >= Math.Max(0, _options.OvertimeThresholdMinutes))
                        {
                            overtimeMinutes = extraMinutes;
                            indicators.Add("Overtime");
                        }
                    }
                }
            }
        }

        var varianceHours = Math.Round(actualHours - scheduledHours, 2, MidpointRounding.AwayFromZero);

        return new ShiftAttendanceComparisonDto(
            day,
            employee.Id,
            employeeName,
            departmentName,
            shift?.Id,
            shift?.ShiftTemplateName,
            shift?.ScheduledStart,
            shift?.ScheduledEnd,
            breakMinutes,
            scheduledHours,
            attendance?.Id,
            attendance?.CheckIn,
            attendance?.CheckOut,
            actualHours,
            varianceHours,
            lateMinutes,
            earlyDepartureMinutes,
            overtimeMinutes,
            shift?.IsOvernight ?? false,
            attendanceStatus,
            indicators);
    }
}
