using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftOvertimeService : IShiftOvertimeService
{
    private readonly AppDbContext _context;
    private readonly IShiftAttendanceService _attendanceService;

    public ShiftOvertimeService(
        AppDbContext context,
        IShiftAttendanceService attendanceService)
    {
        _context = context;
        _attendanceService = attendanceService;
    }

    public static decimal MinutesToRoundedHours(int minutes) =>
        Math.Round(Math.Max(0, minutes) / 60m, 2, MidpointRounding.AwayFromZero);

    public async Task<PagedResponse<OvertimeRecordResponseDto>> GetOvertimeRecordsAsync(
        int? employeeId,
        int? departmentId,
        OvertimeApprovalStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildQuery();

        if (employeeId.HasValue)
            query = query.Where(o => o.EmployeeId == employeeId.Value);

        if (departmentId.HasValue)
            query = query.Where(o => o.Employee != null && o.Employee.DepartmentId == departmentId.Value);

        if (status.HasValue)
            query = query.Where(o => o.ApprovalStatus == status.Value);

        if (fromDate.HasValue)
            query = query.Where(o => o.CreatedAt >= fromDate.Value.Date || (o.ShiftAssignment != null && o.ShiftAssignment.ShiftDate >= fromDate.Value.Date));

        if (toDate.HasValue)
        {
            var endExclusive = toDate.Value.Date.AddDays(1);
            query = query.Where(o => o.CreatedAt < endExclusive || (o.ShiftAssignment != null && o.ShiftAssignment.ShiftDate < endExclusive));
        }

        var totalRecords = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<OvertimeRecordResponseDto>(
            items.Select(ToResponse).ToList(),
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize)));
    }

    public async Task<IReadOnlyList<OvertimeRecordResponseDto>> GenerateCandidatesAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default)
    {
        var comparisons = await _attendanceService.GetAttendanceComparisonAsync(
            fromDate, toDate, departmentId, employeeId, cancellationToken);

        var candidates = comparisons
            .Where(c =>
                c.AttendanceId.HasValue &&
                c.ShiftAssignmentId.HasValue &&
                c.OvertimeMinutes > 0)
            .ToList();

        if (candidates.Count == 0)
            return [];

        var attendanceIds = candidates.Select(c => c.AttendanceId!.Value).ToList();
        var existingAttendanceIds = (await _context.OvertimeRecords
            .AsNoTracking()
            .Where(o => o.AttendanceId.HasValue && attendanceIds.Contains(o.AttendanceId.Value))
            .Select(o => o.AttendanceId!.Value)
            .ToListAsync(cancellationToken)).ToHashSet();

        var created = new List<OvertimeRecord>();
        var now = DateTime.UtcNow;

        foreach (var item in candidates)
        {
            if (existingAttendanceIds.Contains(item.AttendanceId!.Value))
                continue;

            var overtimeHours = MinutesToRoundedHours(item.OvertimeMinutes);
            if (overtimeHours <= 0m)
                continue;

            created.Add(new OvertimeRecord
            {
                EmployeeId = item.EmployeeId,
                ShiftAssignmentId = item.ShiftAssignmentId,
                AttendanceId = item.AttendanceId,
                RegularHours = Math.Min(item.ScheduledHours, item.ActualHours),
                OvertimeHours = overtimeHours,
                ApprovalStatus = OvertimeApprovalStatus.Pending,
                Notes = $"Auto-identified from attendance on {item.Date:yyyy-MM-dd} ({item.OvertimeMinutes} extra minutes).",
                CreatedAt = now
            });
        }

        if (created.Count == 0)
            return [];

        _context.OvertimeRecords.AddRange(created);
        await _context.SaveChangesAsync(cancellationToken);

        var createdIds = created.Select(c => c.Id).ToList();
        var loaded = await BuildQuery()
            .Where(o => createdIds.Contains(o.Id))
            .OrderByDescending(o => o.Id)
            .ToListAsync(cancellationToken);

        return loaded.Select(ToResponse).ToList();
    }

    public async Task<OvertimeRecordResponseDto> ApproveOvertimeAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default)
    {
        var record = await _context.OvertimeRecords
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (record == null)
            throw ShiftOperationException.NotFound("Overtime record not found.");

        if (record.ApprovalStatus != OvertimeApprovalStatus.Pending)
            throw new ShiftOperationException("Only pending overtime records can be approved.");

        if (reviewerEmployeeId.HasValue && reviewerEmployeeId.Value == record.EmployeeId)
            throw ShiftOperationException.Forbidden("You cannot approve your own overtime record.");

        record.ApprovalStatus = OvertimeApprovalStatus.Approved;
        record.ApprovedByEmployeeId = reviewerEmployeeId;
        record.ApprovedByUserId = reviewerUserId;
        record.ReviewComments = reviewComments?.Trim();
        record.ApprovedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return ToResponse(await BuildQuery().FirstAsync(o => o.Id == id, cancellationToken));
    }

    public async Task<OvertimeRecordResponseDto> RejectOvertimeAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reviewComments))
            throw new ShiftOperationException("Rejection reason is required.");

        var record = await _context.OvertimeRecords
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

        if (record == null)
            throw ShiftOperationException.NotFound("Overtime record not found.");

        if (record.ApprovalStatus != OvertimeApprovalStatus.Pending)
            throw new ShiftOperationException("Only pending overtime records can be rejected.");

        if (reviewerEmployeeId.HasValue && reviewerEmployeeId.Value == record.EmployeeId)
            throw ShiftOperationException.Forbidden("You cannot reject your own overtime record.");

        record.ApprovalStatus = OvertimeApprovalStatus.Rejected;
        record.ApprovedByEmployeeId = reviewerEmployeeId;
        record.ApprovedByUserId = reviewerUserId;
        record.ReviewComments = reviewComments.Trim();
        record.ApprovedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return ToResponse(await BuildQuery().FirstAsync(o => o.Id == id, cancellationToken));
    }

    public async Task<IReadOnlyList<ApprovedOvertimePayrollSummaryDto>> GetApprovedPayrollSummaryAsync(
        int month,
        int year,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default)
    {
        if (month < 1 || month > 12 || year < 2000 || year > 2100)
            throw new ShiftOperationException("Please provide a valid month and year.");

        var monthStart = new DateTime(year, month, 1);
        var monthEnd = monthStart.AddMonths(1);

        var query = _context.OvertimeRecords
            .AsNoTracking()
            .Include(o => o.Employee)!
            .ThenInclude(e => e!.Department)
            .Include(o => o.ShiftAssignment)
            .Include(o => o.Attendance)
            .Where(o => o.ApprovalStatus == OvertimeApprovalStatus.Approved)
            .Where(o =>
                (o.Attendance != null && o.Attendance.Date >= monthStart && o.Attendance.Date < monthEnd) ||
                (o.Attendance == null && o.ShiftAssignment != null && o.ShiftAssignment.ShiftDate >= monthStart && o.ShiftAssignment.ShiftDate < monthEnd) ||
                (o.Attendance == null && o.ShiftAssignment == null && o.CreatedAt >= monthStart && o.CreatedAt < monthEnd));

        if (departmentId.HasValue)
            query = query.Where(o => o.Employee != null && o.Employee.DepartmentId == departmentId.Value);

        if (employeeId.HasValue)
            query = query.Where(o => o.EmployeeId == employeeId.Value);

        var approved = await query.ToListAsync(cancellationToken);

        return approved
            .GroupBy(o => new
            {
                o.EmployeeId,
                EmployeeName = o.Employee == null ? "Unknown" : $"{o.Employee.FirstName} {o.Employee.LastName}",
                DepartmentName = o.Employee?.Department?.Name ?? "Unassigned"
            })
            .Select(g => new ApprovedOvertimePayrollSummaryDto(
                g.Key.EmployeeId,
                g.Key.EmployeeName,
                g.Key.DepartmentName,
                month,
                year,
                g.Count(),
                g.Sum(x => x.RegularHours),
                g.Sum(x => x.OvertimeHours)))
            .OrderBy(x => x.DepartmentName)
            .ThenBy(x => x.EmployeeName)
            .ToList();
    }

    private IQueryable<OvertimeRecord> BuildQuery() =>
        _context.OvertimeRecords
            .AsNoTracking()
            .Include(o => o.Employee)!
            .ThenInclude(e => e!.Department)
            .Include(o => o.ShiftAssignment)
            .Include(o => o.ApprovedByEmployee);

    private static OvertimeRecordResponseDto ToResponse(OvertimeRecord o) =>
        new(
            o.Id,
            o.EmployeeId,
            o.Employee == null ? "Unknown" : $"{o.Employee.FirstName} {o.Employee.LastName}",
            o.Employee?.Department?.Name ?? "Unassigned",
            o.ShiftAssignmentId,
            o.ShiftAssignment?.ShiftDate,
            o.AttendanceId,
            o.RegularHours,
            o.OvertimeHours,
            o.ApprovalStatus.ToString(),
            o.ApprovedByEmployeeId,
            o.ApprovedByEmployee == null ? null : $"{o.ApprovedByEmployee.FirstName} {o.ApprovedByEmployee.LastName}",
            o.ApprovedAt,
            o.ReviewComments,
            o.Notes,
            o.CreatedAt);
}
