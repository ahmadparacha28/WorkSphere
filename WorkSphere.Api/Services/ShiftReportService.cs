using System.Text;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftReportService : IShiftReportService
{
    private const int MaxReportDays = 366;

    private readonly AppDbContext _context;
    private readonly IShiftRosterService _rosterService;
    private readonly IShiftAttendanceService _attendanceService;

    public ShiftReportService(
        AppDbContext context,
        IShiftRosterService rosterService,
        IShiftAttendanceService attendanceService)
    {
        _context = context;
        _rosterService = rosterService;
        _attendanceService = attendanceService;
    }

    public static string EscapeCsv(string? value)
    {
        value ??= string.Empty;
        if (value.Length > 0 && (value[0] == '=' || value[0] == '+' || value[0] == '-' || value[0] == '@'))
            value = "'" + value;

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public async Task<ShiftSummaryReportDto> GetSummaryReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default)
    {
        var (start, end) = ValidateRange(fromDate, toDate, MaxReportDays);

        var query = _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Department)
            .Where(a => a.ShiftDate >= start && a.ShiftDate <= end);

        if (departmentId.HasValue)
            query = query.Where(a => a.DepartmentId == departmentId.Value);
        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);
        if (shiftTemplateId.HasValue)
            query = query.Where(a => a.ShiftTemplateId == shiftTemplateId.Value);

        var assignments = await query.ToListAsync(cancellationToken);
        var active = assignments.Where(a => a.Status != ShiftAssignmentStatus.Cancelled).ToList();
        var cancelledCount = assignments.Count - active.Count;

        var byShiftType = active
            .GroupBy(a => a.ShiftTemplateName ?? "Custom Shift")
            .Select(g => new ShiftDistributionItemDto(
                g.Key,
                g.Count(),
                g.Sum(x => ShiftSchedulingTimeHelper.CalculateNetHours(x.ScheduledStart, x.ScheduledEnd, x.BreakDurationMinutes))))
            .OrderByDescending(x => x.Count)
            .ToList();

        var byDepartment = active
            .GroupBy(a => a.Department?.Name ?? "Unassigned")
            .Select(g => new ShiftDistributionItemDto(
                g.Key,
                g.Count(),
                g.Sum(x => ShiftSchedulingTimeHelper.CalculateNetHours(x.ScheduledStart, x.ScheduledEnd, x.BreakDurationMinutes))))
            .OrderByDescending(x => x.TotalHours)
            .ToList();

        var monthlyTrend = active
            .GroupBy(a => new { a.ShiftDate.Year, a.ShiftDate.Month })
            .Select(g => new MonthlyHoursTrendDto(
                g.Key.Year,
                g.Key.Month,
                g.Count(),
                g.Sum(x => ShiftSchedulingTimeHelper.CalculateNetHours(x.ScheduledStart, x.ScheduledEnd, x.BreakDurationMinutes))))
            .OrderBy(x => x.Year)
            .ThenBy(x => x.Month)
            .ToList();

        var swapQuery = _context.ShiftSwapRequests
            .AsNoTracking()
            .Where(r => r.RequestDate >= start && r.RequestDate < end.AddDays(1));

        if (employeeId.HasValue)
            swapQuery = swapQuery.Where(r => r.RequestedByEmployeeId == employeeId.Value || r.TargetEmployeeId == employeeId.Value);

        var swapCounts = await swapQuery
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var totalHours = active.Sum(a =>
            ShiftSchedulingTimeHelper.CalculateNetHours(a.ScheduledStart, a.ScheduledEnd, a.BreakDurationMinutes));

        return new ShiftSummaryReportDto(
            start,
            end,
            active.Count,
            cancelledCount,
            active.Select(a => a.EmployeeId).Distinct().Count(),
            totalHours,
            active.Count(a => !string.IsNullOrWhiteSpace(a.OverrideReason)),
            swapCounts.Sum(x => x.Count),
            swapCounts.FirstOrDefault(x => x.Status == ShiftRequestStatus.Approved)?.Count ?? 0,
            swapCounts.FirstOrDefault(x => x.Status == ShiftRequestStatus.Pending)?.Count ?? 0,
            swapCounts.FirstOrDefault(x => x.Status == ShiftRequestStatus.Rejected)?.Count ?? 0,
            byShiftType,
            byDepartment,
            monthlyTrend);
    }

    public async Task<ShiftCoverageReportDto> GetCoverageReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default)
    {
        var items = await _rosterService.GetStaffingCoverageAsync(
            fromDate, toDate, departmentId, shiftTemplateId, cancellationToken);

        return new ShiftCoverageReportDto(
            fromDate.Date,
            toDate.Date,
            items.Count,
            items.Count(i => i.CoverageStatus == nameof(StaffingCoverageStatus.FullyStaffed)),
            items.Count(i => i.CoverageStatus == nameof(StaffingCoverageStatus.Understaffed)),
            items.Count(i => i.CoverageStatus == nameof(StaffingCoverageStatus.Overstaffed)),
            items.Where(i => i.GapCount > 0).Sum(i => i.GapCount),
            items);
    }

    public async Task<ShiftAttendanceReportDto> GetAttendanceReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default)
    {
        var rows = await _attendanceService.GetAttendanceComparisonAsync(
            fromDate, toDate, departmentId, employeeId, cancellationToken);

        var employees = rows
            .GroupBy(r => new { r.EmployeeId, r.EmployeeName, r.DepartmentName })
            .Select(g => new EmployeeAttendanceSummaryRowDto(
                g.Key.EmployeeId,
                g.Key.EmployeeName,
                g.Key.DepartmentName,
                g.Count(x => x.ShiftAssignmentId.HasValue),
                g.Count(x => x.Indicators.Contains("On Time")),
                g.Count(x => x.Indicators.Contains("Late")),
                g.Count(x => x.Indicators.Contains("Early Departure")),
                g.Count(x => x.Indicators.Contains("Overtime")),
                g.Count(x => x.AttendanceStatus == "Absent"),
                g.Count(x => x.AttendanceStatus == "Leave"),
                g.Count(x => x.AttendanceStatus == "Rest Day"),
                g.Sum(x => x.ScheduledHours),
                g.Sum(x => x.ActualHours),
                g.Sum(x => x.VarianceHours)))
            .OrderBy(e => e.DepartmentName)
            .ThenBy(e => e.EmployeeName)
            .ToList();

        return new ShiftAttendanceReportDto(
            fromDate.Date,
            toDate.Date,
            employees.Sum(e => e.ScheduledHours),
            employees.Sum(e => e.ActualHours),
            employees.Sum(e => e.VarianceHours),
            employees.Sum(e => e.OnTimeCount),
            employees.Sum(e => e.LateCount),
            employees.Sum(e => e.EarlyDepartureCount),
            employees.Sum(e => e.OvertimeCount),
            employees.Sum(e => e.AbsentCount),
            employees.Sum(e => e.LeaveDays),
            employees);
    }

    public async Task<ShiftOvertimeReportDto> GetOvertimeReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        OvertimeApprovalStatus? status,
        CancellationToken cancellationToken = default)
    {
        var (start, end) = ValidateRange(fromDate, toDate, MaxReportDays);
        var endExclusive = end.AddDays(1);

        var query = _context.OvertimeRecords
            .AsNoTracking()
            .Include(o => o.Employee)!
            .ThenInclude(e => e!.Department)
            .Include(o => o.ShiftAssignment)
            .Include(o => o.Attendance)
            .Where(o =>
                (o.Attendance != null && o.Attendance.Date >= start && o.Attendance.Date < endExclusive) ||
                (o.Attendance == null && o.ShiftAssignment != null && o.ShiftAssignment.ShiftDate >= start && o.ShiftAssignment.ShiftDate < endExclusive) ||
                (o.Attendance == null && o.ShiftAssignment == null && o.CreatedAt >= start && o.CreatedAt < endExclusive));

        if (departmentId.HasValue)
            query = query.Where(o => o.Employee != null && o.Employee.DepartmentId == departmentId.Value);
        if (employeeId.HasValue)
            query = query.Where(o => o.EmployeeId == employeeId.Value);
        if (status.HasValue)
            query = query.Where(o => o.ApprovalStatus == status.Value);

        var records = await query.ToListAsync(cancellationToken);

        DateTime ResolveRecordDate(OvertimeRecord r) =>
            r.Attendance?.Date ?? r.ShiftAssignment?.ShiftDate ?? r.CreatedAt.Date;

        var byDepartment = records
            .GroupBy(o => o.Employee?.Department?.Name ?? "Unassigned")
            .Select(g => new ShiftDistributionItemDto(
                g.Key,
                g.Count(),
                g.Sum(x => x.OvertimeHours)))
            .OrderByDescending(x => x.TotalHours)
            .ToList();

        var trend = records
            .GroupBy(o =>
            {
                var d = ResolveRecordDate(o);
                return new { d.Year, d.Month };
            })
            .Select(g => new OvertimeTrendItemDto(
                g.Key.Year,
                g.Key.Month,
                g.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Pending).Sum(x => x.OvertimeHours),
                g.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Approved).Sum(x => x.OvertimeHours),
                g.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Rejected).Sum(x => x.OvertimeHours)))
            .OrderBy(x => x.Year)
            .ThenBy(x => x.Month)
            .ToList();

        return new ShiftOvertimeReportDto(
            start,
            end,
            records.Count,
            records.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Pending).Sum(x => x.OvertimeHours),
            records.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Approved).Sum(x => x.OvertimeHours),
            records.Where(x => x.ApprovalStatus == OvertimeApprovalStatus.Rejected).Sum(x => x.OvertimeHours),
            byDepartment,
            trend);
    }

    public async Task<(byte[] Content, string FileName)> ExportReportCsvAsync(
        string reportType,
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default)
    {
        var type = reportType?.Trim().ToLowerInvariant() ?? "summary";
        var csv = new StringBuilder();
        string fileName;

        switch (type)
        {
            case "coverage":
            {
                var report = await GetCoverageReportAsync(fromDate, toDate, departmentId, shiftTemplateId, cancellationToken);
                csv.AppendLine("Date,Department,Shift Template,Required,Assigned,Gap,Status");
                foreach (var item in report.Items)
                {
                    csv.AppendLine(string.Join(",",
                        EscapeCsv(item.Date.ToString("yyyy-MM-dd")),
                        EscapeCsv(item.DepartmentName),
                        EscapeCsv(item.ShiftTemplateName),
                        EscapeCsv(item.RequiredCount.ToString()),
                        EscapeCsv(item.AssignedCount.ToString()),
                        EscapeCsv(item.GapCount.ToString()),
                        EscapeCsv(item.CoverageStatus)));
                }
                fileName = $"WorkSphere_ShiftCoverage_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.csv";
                break;
            }
            case "attendance":
            {
                var report = await GetAttendanceReportAsync(fromDate, toDate, departmentId, employeeId, cancellationToken);
                csv.AppendLine("Employee ID,Employee Name,Department,Scheduled Shifts,On Time,Late,Early Departure,Overtime,Absent,Leave,Rest Days,Scheduled Hours,Actual Hours,Variance Hours");
                foreach (var row in report.Employees)
                {
                    csv.AppendLine(string.Join(",",
                        EscapeCsv(row.EmployeeId.ToString()),
                        EscapeCsv(row.EmployeeName),
                        EscapeCsv(row.DepartmentName),
                        EscapeCsv(row.ScheduledShifts.ToString()),
                        EscapeCsv(row.OnTimeCount.ToString()),
                        EscapeCsv(row.LateCount.ToString()),
                        EscapeCsv(row.EarlyDepartureCount.ToString()),
                        EscapeCsv(row.OvertimeCount.ToString()),
                        EscapeCsv(row.AbsentCount.ToString()),
                        EscapeCsv(row.LeaveDays.ToString()),
                        EscapeCsv(row.RestDays.ToString()),
                        EscapeCsv(row.ScheduledHours.ToString("0.00")),
                        EscapeCsv(row.ActualHours.ToString("0.00")),
                        EscapeCsv(row.VarianceHours.ToString("0.00"))));
                }
                fileName = $"WorkSphere_ShiftAttendance_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.csv";
                break;
            }
            case "overtime":
            {
                var report = await GetOvertimeReportAsync(fromDate, toDate, departmentId, employeeId, null, cancellationToken);
                csv.AppendLine("Department,Record Count,Overtime Hours");
                foreach (var row in report.ByDepartment)
                {
                    csv.AppendLine(string.Join(",",
                        EscapeCsv(row.Name),
                        EscapeCsv(row.Count.ToString()),
                        EscapeCsv(row.TotalHours.ToString("0.00"))));
                }
                fileName = $"WorkSphere_Overtime_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.csv";
                break;
            }
            case "summary":
            {
                var report = await GetSummaryReportAsync(fromDate, toDate, departmentId, employeeId, shiftTemplateId, cancellationToken);
                csv.AppendLine("Category,Name,Assignments,Total Scheduled Hours");
                foreach (var row in report.ByShiftType)
                {
                    csv.AppendLine(string.Join(",", EscapeCsv("Shift Type"), EscapeCsv(row.Name), EscapeCsv(row.Count.ToString()), EscapeCsv(row.TotalHours.ToString("0.00"))));
                }
                foreach (var row in report.ByDepartment)
                {
                    csv.AppendLine(string.Join(",", EscapeCsv("Department"), EscapeCsv(row.Name), EscapeCsv(row.Count.ToString()), EscapeCsv(row.TotalHours.ToString("0.00"))));
                }
                fileName = $"WorkSphere_ShiftSummary_{fromDate:yyyyMMdd}_{toDate:yyyyMMdd}.csv";
                break;
            }
            default:
                throw new ShiftOperationException("Invalid report type. Use summary, coverage, attendance, or overtime.");
        }

        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv.ToString()))
            .ToArray();

        return (bytes, fileName);
    }

    private static (DateTime Start, DateTime End) ValidateRange(DateTime fromDate, DateTime toDate, int maxDays)
    {
        var start = fromDate.Date;
        var end = toDate.Date;
        if (end < start)
            throw new ShiftOperationException("toDate cannot be before fromDate.");
        if ((end - start).TotalDays > maxDays)
            throw new ShiftOperationException($"Report range cannot exceed {maxDays} days.");
        return (start, end);
    }
}
