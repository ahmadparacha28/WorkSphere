using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftAssignmentService : IShiftAssignmentService
{
    private readonly AppDbContext _context;
    private readonly IShiftConflictService _conflictService;
    private readonly ShiftSchedulingOptions _options;

    public ShiftAssignmentService(
        AppDbContext context,
        IShiftConflictService conflictService,
        IOptions<ShiftSchedulingOptions> options)
    {
        _context = context;
        _conflictService = conflictService;
        _options = options.Value;
    }

    public static IReadOnlyList<DateTime> BuildRecurrenceDates(
        DateTime startDate,
        DateTime endDate,
        ShiftRecurrenceType recurrenceType,
        IReadOnlyCollection<DayOfWeek>? daysOfWeek)
    {
        var start = startDate.Date;
        var end = endDate.Date;

        if (end < start)
            return [];

        return recurrenceType switch
        {
            ShiftRecurrenceType.None => [start],
            ShiftRecurrenceType.Daily or ShiftRecurrenceType.CustomRange =>
                EnumerateDates(start, end).ToList(),
            ShiftRecurrenceType.Weekly =>
                EnumerateDates(start, end)
                    .Where(d => d.DayOfWeek == start.DayOfWeek)
                    .ToList(),
            ShiftRecurrenceType.Weekdays =>
                daysOfWeek == null || daysOfWeek.Count == 0
                    ? []
                    : EnumerateDates(start, end)
                        .Where(d => daysOfWeek.Contains(d.DayOfWeek))
                        .ToList(),
            _ => [start]
        };
    }

    private static IEnumerable<DateTime> EnumerateDates(DateTime start, DateTime end)
    {
        for (var d = start; d <= end; d = d.AddDays(1))
            yield return d;
    }

    public async Task<PagedResponse<ShiftAssignmentResponseDto>> GetAssignmentsAsync(
        int? employeeId,
        int? departmentId,
        int? shiftTemplateId,
        ShiftAssignmentStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        string? search,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .AsQueryable();

        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);

        if (departmentId.HasValue)
            query = query.Where(a => a.DepartmentId == departmentId.Value);

        if (shiftTemplateId.HasValue)
            query = query.Where(a => a.ShiftTemplateId == shiftTemplateId.Value);

        if (status.HasValue)
            query = query.Where(a => a.Status == status.Value);

        if (fromDate.HasValue)
            query = query.Where(a => a.ShiftDate >= fromDate.Value.Date);

        if (toDate.HasValue)
            query = query.Where(a => a.ShiftDate <= toDate.Value.Date);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                (a.Employee != null &&
                 (a.Employee.FirstName.Contains(term) ||
                  a.Employee.LastName.Contains(term) ||
                  a.Employee.Email.Contains(term))) ||
                (a.ShiftTemplateName != null && a.ShiftTemplateName.Contains(term)) ||
                (a.Department != null && a.Department.Name.Contains(term)));
        }

        var totalRecords = await query.CountAsync(cancellationToken);

        query = sort?.ToLowerInvariant() switch
        {
            "date_desc" => query.OrderByDescending(a => a.ShiftDate).ThenByDescending(a => a.ScheduledStart),
            "employee" => query.OrderBy(a => a.Employee!.FirstName).ThenBy(a => a.Employee!.LastName).ThenBy(a => a.ShiftDate),
            "newest" => query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id),
            _ => query.OrderBy(a => a.ShiftDate).ThenBy(a => a.ScheduledStart).ThenBy(a => a.Id)
        };

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize));

        return new PagedResponse<ShiftAssignmentResponseDto>(
            items.Select(ToResponse).ToList(),
            page,
            pageSize,
            totalRecords,
            totalPages);
    }

    public async Task<ShiftAssignmentResponseDto?> GetAssignmentByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var assignment = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        return assignment == null ? null : ToResponse(assignment);
    }

    public async Task<ShiftAssignmentResponseDto> CreateAssignmentAsync(
        ShiftAssignmentCreateDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var employee = await _context.Employees
            .FirstOrDefaultAsync(e => e.Id == dto.EmployeeId, cancellationToken);
        if (employee == null)
            throw ShiftOperationException.NotFound("Employee not found.");

        var departmentId = dto.DepartmentId ?? employee.DepartmentId;
        var department = await _context.Departments
            .FirstOrDefaultAsync(d => d.Id == departmentId, cancellationToken);
        if (department == null)
            throw new ShiftOperationException("Selected department does not exist.");

        var shiftDate = dto.ShiftDate.Date;
        var today = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        if (shiftDate < today)
            throw new ShiftOperationException("Cannot assign a shift to a past date.");

        ShiftTemplate? template = null;
        if (dto.ShiftTemplateId.HasValue)
        {
            template = await _context.ShiftTemplates
                .FirstOrDefaultAsync(t => t.Id == dto.ShiftTemplateId.Value, cancellationToken);
            if (template == null)
                throw ShiftOperationException.NotFound("Shift template not found.");
            if (!template.IsActive)
                throw new ShiftOperationException("Inactive shift templates cannot be assigned.");
        }

        var (scheduledStart, scheduledEnd, breakMinutes, isOvernight, templateName) =
            ResolveShiftWindow(shiftDate, template, dto.ScheduledStart, dto.ScheduledEnd, dto.BreakDurationMinutes, dto.IsOvernight);

        var conflictResult = await _conflictService.CheckConflictsAsync(
            new ShiftConflictCheckRequest(
                employee.Id,
                department.Id,
                template?.Id,
                shiftDate,
                scheduledStart,
                scheduledEnd,
                breakMinutes),
            cancellationToken);

        var overrideUsed = EnforceConflictPolicy(conflictResult, dto.AllowOverride, dto.OverrideReason);

        var now = DateTime.UtcNow;
        var assignment = new ShiftAssignment
        {
            EmployeeId = employee.Id,
            ShiftTemplateId = template?.Id,
            ShiftTemplateName = templateName,
            DepartmentId = department.Id,
            ShiftDate = shiftDate,
            ScheduledStart = scheduledStart,
            ScheduledEnd = scheduledEnd,
            BreakDurationMinutes = breakMinutes,
            IsOvernight = isOvernight,
            Status = ShiftAssignmentStatus.Scheduled,
            Notes = dto.Notes?.Trim(),
            AssignedByEmployeeId = actorEmployeeId,
            AssignedByUserId = actorUserId,
            OverrideReason = overrideUsed ? dto.OverrideReason!.Trim() : null,
            ConflictDetails = conflictResult.Conflicts.Count > 0
                ? JsonSerializer.Serialize(conflictResult.Conflicts)
                : null,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.ShiftAssignments.Add(assignment);
        await _context.SaveChangesAsync(cancellationToken);

        if (overrideUsed)
        {
            AddOverrideAuditLog(actorUserId, assignment.Id, assignment.EmployeeId, assignment.ShiftDate, dto.OverrideReason!, conflictResult.Conflicts);
            await _context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        assignment.Employee = employee;
        assignment.Department = department;
        return ToResponse(assignment);
    }

    public async Task<BulkAssignmentPreviewResponseDto> PreviewBulkAssignmentsAsync(
        BulkShiftAssignmentDto dto,
        CancellationToken cancellationToken = default)
    {
        var (employees, template, dates) = await LoadBulkInputsAsync(dto, cancellationToken);
        var employeeIds = employees.Select(e => e.Id).ToList();
        var weekStart = ShiftConflictService.GetWeekStartMonday(dates.Min());
        var weekEnd = ShiftConflictService.GetWeekStartMonday(dates.Max()).AddDays(6);
        var minStart = weekStart.AddDays(-2);
        var maxEnd = weekEnd.AddDays(3);

        var existingAssignments = await _context.ShiftAssignments
            .AsNoTracking()
            .Where(a =>
                employeeIds.Contains(a.EmployeeId) &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ScheduledStart < maxEnd &&
                a.ScheduledEnd > minStart)
            .ToListAsync(cancellationToken);

        var approvedLeaves = await _context.LeaveRequests
            .AsNoTracking()
            .Where(l =>
                employeeIds.Contains(l.EmployeeId) &&
                l.Status == "Approved" &&
                l.StartDate <= dates.Max().AddDays(1) &&
                l.EndDate >= dates.Min())
            .ToListAsync(cancellationToken);

        var availabilities = await _context.EmployeeAvailabilities
            .AsNoTracking()
            .Where(av =>
                employeeIds.Contains(av.EmployeeId) &&
                av.EffectiveFrom <= dates.Max() &&
                (!av.EffectiveUntil.HasValue || av.EffectiveUntil.Value >= dates.Min()))
            .ToListAsync(cancellationToken);

        var offboardings = await _context.EmployeeOffboardings
            .AsNoTracking()
            .Where(o => employeeIds.Contains(o.EmployeeId))
            .ToListAsync(cancellationToken);

        var items = new List<BulkAssignmentPreviewItemDto>();
        var today = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;

        foreach (var employee in employees)
        {
            var projected = existingAssignments.Where(a => a.EmployeeId == employee.Id).ToList();
            var empLeaves = approvedLeaves.Where(l => l.EmployeeId == employee.Id).ToList();
            var empAvail = availabilities.Where(av => av.EmployeeId == employee.Id).ToList();
            var empOff = offboardings.Where(o => o.EmployeeId == employee.Id).ToList();
            var deptId = dto.DepartmentId ?? employee.DepartmentId;

            foreach (var date in dates)
            {
                var (start, end) = ShiftSchedulingTimeHelper.BuildShiftWindow(
                    date, template.StartTime, template.EndTime, template.IsOvernight);

                var result = _conflictService.EvaluateInMemory(
                    new ShiftConflictCheckRequest(
                        employee.Id,
                        deptId,
                        template.Id,
                        date,
                        start,
                        end,
                        template.BreakDurationMinutes),
                    today,
                    projected,
                    empLeaves,
                    empAvail,
                    empOff);

                items.Add(new BulkAssignmentPreviewItemDto(
                    employee.Id,
                    $"{employee.FirstName} {employee.LastName}",
                    date,
                    start,
                    end,
                    result.HasCritical,
                    result.Conflicts));

                if (!result.HasHardBlock)
                {
                    projected.Add(new ShiftAssignment
                    {
                        EmployeeId = employee.Id,
                        ShiftTemplateId = template.Id,
                        DepartmentId = deptId,
                        ShiftDate = date,
                        ScheduledStart = start,
                        ScheduledEnd = end,
                        BreakDurationMinutes = template.BreakDurationMinutes,
                        Status = ShiftAssignmentStatus.Scheduled
                    });
                }
            }
        }

        var conflictCount = items.Count(i => i.HasBlockingConflict);
        var warningCount = items.Count(i => !i.HasBlockingConflict && i.Conflicts.Count > 0);
        var validCount = items.Count - conflictCount;

        return new BulkAssignmentPreviewResponseDto(
            items.Count,
            validCount,
            warningCount,
            conflictCount,
            items);
    }

    public async Task<IReadOnlyList<ShiftAssignmentResponseDto>> CreateBulkAssignmentsAsync(
        BulkShiftAssignmentDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var (employees, template, dates) = await LoadBulkInputsAsync(dto, cancellationToken);
        var departmentIds = employees.Select(e => dto.DepartmentId ?? e.DepartmentId).Distinct().ToList();

        var departments = await _context.Departments
            .Where(d => departmentIds.Contains(d.Id))
            .ToDictionaryAsync(d => d.Id, cancellationToken);

        if (dto.DepartmentId.HasValue && !departments.ContainsKey(dto.DepartmentId.Value))
            throw new ShiftOperationException("Selected department does not exist.");

        var today = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        if (dates.Any(d => d < today))
            throw new ShiftOperationException("Bulk shift assignments cannot include past dates.");

        var employeeIds = employees.Select(e => e.Id).ToList();
        var weekStart = ShiftConflictService.GetWeekStartMonday(dates.Min());
        var weekEnd = ShiftConflictService.GetWeekStartMonday(dates.Max()).AddDays(6);
        var minStart = weekStart.AddDays(-2);
        var maxEnd = weekEnd.AddDays(3);

        var existingAssignments = await _context.ShiftAssignments
            .Where(a =>
                employeeIds.Contains(a.EmployeeId) &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ScheduledStart < maxEnd &&
                a.ScheduledEnd > minStart)
            .ToListAsync(cancellationToken);

        var approvedLeaves = await _context.LeaveRequests
            .AsNoTracking()
            .Where(l =>
                employeeIds.Contains(l.EmployeeId) &&
                l.Status == "Approved" &&
                l.StartDate <= dates.Max().AddDays(1) &&
                l.EndDate >= dates.Min())
            .ToListAsync(cancellationToken);

        var availabilities = await _context.EmployeeAvailabilities
            .AsNoTracking()
            .Where(av =>
                employeeIds.Contains(av.EmployeeId) &&
                av.EffectiveFrom <= dates.Max() &&
                (!av.EffectiveUntil.HasValue || av.EffectiveUntil.Value >= dates.Min()))
            .ToListAsync(cancellationToken);

        var offboardings = await _context.EmployeeOffboardings
            .AsNoTracking()
            .Where(o => employeeIds.Contains(o.EmployeeId))
            .ToListAsync(cancellationToken);

        var created = new List<ShiftAssignment>();
        var overriddenEntries = new List<(ShiftAssignment Assignment, IReadOnlyList<ShiftConflictDto> Conflicts)>();
        var now = DateTime.UtcNow;

        foreach (var employee in employees)
        {
            var deptId = dto.DepartmentId ?? employee.DepartmentId;
            if (!departments.TryGetValue(deptId, out var department))
                throw new ShiftOperationException($"Department not found for employee {employee.Id}.");

            var empLeaves = approvedLeaves.Where(l => l.EmployeeId == employee.Id).ToList();
            var empAvail = availabilities.Where(av => av.EmployeeId == employee.Id).ToList();
            var empOff = offboardings.Where(o => o.EmployeeId == employee.Id).ToList();

            foreach (var date in dates)
            {
                var (start, end) = ShiftSchedulingTimeHelper.BuildShiftWindow(
                    date, template.StartTime, template.EndTime, template.IsOvernight);

                var result = _conflictService.EvaluateInMemory(
                    new ShiftConflictCheckRequest(
                        employee.Id,
                        deptId,
                        template.Id,
                        date,
                        start,
                        end,
                        template.BreakDurationMinutes),
                    today,
                    existingAssignments,
                    empLeaves,
                    empAvail,
                    empOff);

                var overrideUsed = EnforceConflictPolicy(result, dto.AllowOverride, dto.OverrideReason);

                var assignment = new ShiftAssignment
                {
                    EmployeeId = employee.Id,
                    ShiftTemplateId = template.Id,
                    ShiftTemplateName = template.Name,
                    DepartmentId = deptId,
                    ShiftDate = date,
                    ScheduledStart = start,
                    ScheduledEnd = end,
                    BreakDurationMinutes = template.BreakDurationMinutes,
                    IsOvernight = template.IsOvernight,
                    Status = ShiftAssignmentStatus.Scheduled,
                    Notes = dto.Notes?.Trim(),
                    AssignedByEmployeeId = actorEmployeeId,
                    AssignedByUserId = actorUserId,
                    OverrideReason = overrideUsed ? dto.OverrideReason!.Trim() : null,
                    ConflictDetails = result.Conflicts.Count > 0
                        ? JsonSerializer.Serialize(result.Conflicts)
                        : null,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                assignment.Employee = employee;
                assignment.Department = department;
                created.Add(assignment);
                existingAssignments.Add(assignment);

                if (overrideUsed)
                    overriddenEntries.Add((assignment, result.Conflicts));
            }
        }

        _context.ShiftAssignments.AddRange(created);
        await _context.SaveChangesAsync(cancellationToken);

        if (overriddenEntries.Count > 0)
        {
            foreach (var (assignment, conflicts) in overriddenEntries)
            {
                AddOverrideAuditLog(actorUserId, assignment.Id, assignment.EmployeeId, assignment.ShiftDate, dto.OverrideReason!, conflicts);
            }
            await _context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return created.Select(ToResponse).ToList();
    }

    public async Task<ShiftAssignmentResponseDto> UpdateAssignmentAsync(
        int id,
        ShiftAssignmentUpdateDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var assignment = await _context.ShiftAssignments
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (assignment == null)
            throw ShiftOperationException.NotFound("Shift assignment not found.");

        if (assignment.Status is ShiftAssignmentStatus.Completed or ShiftAssignmentStatus.Cancelled)
            throw new ShiftOperationException("Completed or cancelled shift assignments cannot be edited.");

        var employee = assignment.Employee!;
        if (dto.EmployeeId.HasValue && dto.EmployeeId.Value != assignment.EmployeeId)
        {
            var newEmployee = await _context.Employees
                .FirstOrDefaultAsync(e => e.Id == dto.EmployeeId.Value, cancellationToken);
            if (newEmployee == null)
                throw ShiftOperationException.NotFound("Target employee not found.");
            employee = newEmployee;
        }

        var departmentId = dto.DepartmentId ?? employee.DepartmentId;
        var department = await _context.Departments
            .FirstOrDefaultAsync(d => d.Id == departmentId, cancellationToken);
        if (department == null)
            throw new ShiftOperationException("Selected department does not exist.");

        var shiftDate = dto.ShiftDate.Date;
        var today = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        if (shiftDate < today && assignment.ShiftDate.Date >= today)
            throw new ShiftOperationException("Cannot move an upcoming shift assignment to a past date.");

        ShiftTemplate? template = null;
        if (dto.ShiftTemplateId.HasValue)
        {
            template = await _context.ShiftTemplates
                .FirstOrDefaultAsync(t => t.Id == dto.ShiftTemplateId.Value, cancellationToken);
            if (template == null)
                throw ShiftOperationException.NotFound("Shift template not found.");
            if (!template.IsActive && dto.ShiftTemplateId != assignment.ShiftTemplateId)
                throw new ShiftOperationException("Inactive shift templates cannot be assigned.");
        }

        DateTime scheduledStart;
        DateTime scheduledEnd;
        int breakMinutes;
        bool isOvernight;
        string? templateName;

        if (template != null || (dto.ScheduledStart.HasValue && dto.ScheduledEnd.HasValue))
        {
            (scheduledStart, scheduledEnd, breakMinutes, isOvernight, templateName) =
                ResolveShiftWindow(
                    shiftDate,
                    template,
                    dto.ScheduledStart,
                    dto.ScheduledEnd,
                    dto.BreakDurationMinutes ?? assignment.BreakDurationMinutes,
                    dto.IsOvernight ?? assignment.IsOvernight);
        }
        else
        {
            var shiftOffset = shiftDate - assignment.ShiftDate.Date;
            scheduledStart = assignment.ScheduledStart + shiftOffset;
            scheduledEnd = assignment.ScheduledEnd + shiftOffset;
            breakMinutes = dto.BreakDurationMinutes ?? assignment.BreakDurationMinutes;
            isOvernight = dto.IsOvernight ?? assignment.IsOvernight;
            templateName = assignment.ShiftTemplateName;
        }

        if (breakMinutes >= (scheduledEnd - scheduledStart).TotalMinutes)
            throw new ShiftOperationException("Break duration must be less than the shift duration.");

        var conflictResult = await _conflictService.CheckConflictsAsync(
            new ShiftConflictCheckRequest(
                employee.Id,
                department.Id,
                dto.ShiftTemplateId ?? assignment.ShiftTemplateId,
                shiftDate,
                scheduledStart,
                scheduledEnd,
                breakMinutes,
                ExcludeAssignmentId: assignment.Id),
            cancellationToken);

        var overrideUsed = EnforceConflictPolicy(conflictResult, dto.AllowOverride, dto.OverrideReason);

        assignment.EmployeeId = employee.Id;
        assignment.DepartmentId = department.Id;
        assignment.ShiftTemplateId = dto.ShiftTemplateId ?? assignment.ShiftTemplateId;
        assignment.ShiftTemplateName = templateName;
        assignment.ShiftDate = shiftDate;
        assignment.ScheduledStart = scheduledStart;
        assignment.ScheduledEnd = scheduledEnd;
        assignment.BreakDurationMinutes = breakMinutes;
        assignment.IsOvernight = isOvernight;
        if (dto.Status.HasValue)
            assignment.Status = dto.Status.Value;
        assignment.Notes = dto.Notes?.Trim() ?? assignment.Notes;
        assignment.AssignedByEmployeeId = actorEmployeeId ?? assignment.AssignedByEmployeeId;
        assignment.AssignedByUserId = actorUserId ?? assignment.AssignedByUserId;
        if (overrideUsed)
            assignment.OverrideReason = dto.OverrideReason!.Trim();
        assignment.ConflictDetails = conflictResult.Conflicts.Count > 0
            ? JsonSerializer.Serialize(conflictResult.Conflicts)
            : null;
        assignment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        if (overrideUsed)
        {
            AddOverrideAuditLog(actorUserId, assignment.Id, assignment.EmployeeId, assignment.ShiftDate, dto.OverrideReason!, conflictResult.Conflicts);
            await _context.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        assignment.Employee = employee;
        assignment.Department = department;
        return ToResponse(assignment);
    }

    public async Task<ShiftAssignmentResponseDto> CancelAssignmentAsync(
        int id,
        string? reason,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await _context.ShiftAssignments
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (assignment == null)
            throw ShiftOperationException.NotFound("Shift assignment not found.");

        if (assignment.Status == ShiftAssignmentStatus.Cancelled)
            throw new ShiftOperationException("Shift assignment is already cancelled.");

        if (assignment.Status is ShiftAssignmentStatus.Completed or ShiftAssignmentStatus.InProgress)
            throw new ShiftOperationException("Completed or in-progress shift assignments cannot be cancelled.");

        assignment.Status = ShiftAssignmentStatus.Cancelled;
        if (!string.IsNullOrWhiteSpace(reason))
        {
            var note = $"Cancelled: {reason.Trim()}";
            assignment.Notes = string.IsNullOrWhiteSpace(assignment.Notes)
                ? note
                : $"{assignment.Notes} | {note}";
        }

        assignment.AssignedByEmployeeId = actorEmployeeId ?? assignment.AssignedByEmployeeId;
        assignment.AssignedByUserId = actorUserId ?? assignment.AssignedByUserId;
        assignment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return ToResponse(assignment);
    }

    private async Task<(List<Employee> Employees, ShiftTemplate Template, IReadOnlyList<DateTime> Dates)>
        LoadBulkInputsAsync(BulkShiftAssignmentDto dto, CancellationToken cancellationToken)
    {
        var distinctEmployeeIds = dto.EmployeeIds.Distinct().ToList();
        var employees = await _context.Employees
            .Where(e => distinctEmployeeIds.Contains(e.Id))
            .OrderBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .ToListAsync(cancellationToken);

        if (employees.Count != distinctEmployeeIds.Count)
        {
            var found = employees.Select(e => e.Id).ToHashSet();
            var missing = distinctEmployeeIds.Where(id => !found.Contains(id));
            throw ShiftOperationException.NotFound($"Employees not found: {string.Join(", ", missing)}.");
        }

        var template = await _context.ShiftTemplates
            .FirstOrDefaultAsync(t => t.Id == dto.ShiftTemplateId, cancellationToken);
        if (template == null)
            throw ShiftOperationException.NotFound("Shift template not found.");
        if (!template.IsActive)
            throw new ShiftOperationException("Inactive shift templates cannot be assigned.");

        var dates = BuildRecurrenceDates(dto.StartDate, dto.EndDate, dto.RecurrenceType, dto.DaysOfWeek);
        if (dates.Count == 0)
            throw new ShiftOperationException("No shift dates match the selected recurrence rule and date range.");

        return (employees, template, dates);
    }

    private static (DateTime Start, DateTime End, int BreakMinutes, bool IsOvernight, string? TemplateName)
        ResolveShiftWindow(
            DateTime shiftDate,
            ShiftTemplate? template,
            DateTime? customStart,
            DateTime? customEnd,
            int? customBreak,
            bool? customOvernight)
    {
        if (customStart.HasValue && customEnd.HasValue)
        {
            var breakMinutes = customBreak ?? template?.BreakDurationMinutes ?? 0;
            var isOvernight = customOvernight ?? (customEnd.Value.Date > customStart.Value.Date);
            if (customEnd.Value <= customStart.Value)
                throw new ShiftOperationException("ScheduledEnd must be after ScheduledStart.");
            if (breakMinutes >= (customEnd.Value - customStart.Value).TotalMinutes)
                throw new ShiftOperationException("Break duration must be less than the shift duration.");

            return (customStart.Value, customEnd.Value, breakMinutes, isOvernight, template?.Name ?? "Custom Shift");
        }

        if (template == null)
            throw new ShiftOperationException("Either ShiftTemplateId or ScheduledStart/ScheduledEnd must be provided.");

        var (start, end) = ShiftSchedulingTimeHelper.BuildShiftWindow(
            shiftDate, template.StartTime, template.EndTime, template.IsOvernight);

        var finalBreak = customBreak ?? template.BreakDurationMinutes;
        if (finalBreak >= (end - start).TotalMinutes)
            throw new ShiftOperationException("Break duration must be less than the shift duration.");

        return (start, end, finalBreak, template.IsOvernight, template.Name);
    }

    private bool EnforceConflictPolicy(
        ShiftConflictCheckResult result,
        bool allowOverride,
        string? overrideReason)
    {
        if (result.HasHardBlock)
        {
            var hardMessages = result.Conflicts
                .Where(_conflictService.IsHardBlock)
                .Select(c => c.Message);
            throw ShiftOperationException.Conflict(string.Join(" ", hardMessages));
        }

        if (!result.HasCritical)
            return false;

        if (!_options.AllowConflictOverride || !allowOverride)
        {
            var criticalMessages = result.Conflicts
                .Where(c => string.Equals(c.Severity, nameof(ShiftConflictSeverity.Critical), StringComparison.OrdinalIgnoreCase))
                .Select(c => c.Message);
            throw ShiftOperationException.Conflict(
                string.Join(" ", criticalMessages) +
                (_options.AllowConflictOverride ? " Provide allowOverride=true and an overrideReason to proceed." : ""));
        }

        if (string.IsNullOrWhiteSpace(overrideReason))
            throw new ShiftOperationException("OverrideReason is required when overriding scheduling conflicts.");

        return true;
    }

    private void AddOverrideAuditLog(
        string? actorUserId,
        int assignmentId,
        int employeeId,
        DateTime shiftDate,
        string overrideReason,
        IReadOnlyList<ShiftConflictDto> conflicts)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = actorUserId,
            Action = "SchedulingOverride",
            EntityName = nameof(ShiftAssignment),
            EntityId = assignmentId.ToString(),
            Description = $"Scheduling conflict overridden for employee {employeeId} on {shiftDate:yyyy-MM-dd}.",
            NewValues = JsonSerializer.Serialize(new
            {
                employeeId,
                shiftDate = shiftDate.ToString("yyyy-MM-dd"),
                overrideReason = overrideReason.Trim(),
                conflicts
            }),
            CreatedAt = DateTimeOffset.UtcNow
        });
    }

    internal static ShiftAssignmentResponseDto ToResponse(ShiftAssignment a)
    {
        return new ShiftAssignmentResponseDto(
            a.Id,
            a.EmployeeId,
            a.Employee == null ? "Unknown" : $"{a.Employee.FirstName} {a.Employee.LastName}",
            a.ShiftTemplateId,
            a.ShiftTemplateName,
            a.DepartmentId,
            a.Department?.Name ?? "Unassigned",
            a.ShiftDate,
            a.ScheduledStart,
            a.ScheduledEnd,
            a.BreakDurationMinutes,
            ShiftSchedulingTimeHelper.CalculateNetHours(a.ScheduledStart, a.ScheduledEnd, a.BreakDurationMinutes),
            a.IsOvernight,
            a.Status.ToString(),
            a.Notes,
            a.AssignedByEmployeeId,
            a.AssignedByUserId,
            a.OverrideReason,
            a.ConflictDetails,
            a.CreatedAt,
            a.UpdatedAt);
    }
}
