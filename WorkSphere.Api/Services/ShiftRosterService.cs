using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftRosterService : IShiftRosterService
{
    private const int MaxRangeDays = 93;

    private readonly AppDbContext _context;
    private readonly ShiftSchedulingOptions _options;

    public ShiftRosterService(
        AppDbContext context,
        IOptions<ShiftSchedulingOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    public static (string NormalizedView, DateTime FromDate, DateTime ToDate) ResolveDateWindow(
        string? view,
        DateTime? anchorDate,
        DateTime? fromDate,
        DateTime? toDate,
        DateTime todayLocal)
    {
        if (fromDate.HasValue && toDate.HasValue)
        {
            var from = fromDate.Value.Date;
            var to = toDate.Value.Date;
            if (to < from)
                throw new ShiftOperationException("toDate cannot be before fromDate.");
            if ((to - from).TotalDays > MaxRangeDays)
                throw new ShiftOperationException($"Roster range cannot exceed {MaxRangeDays} days.");
            return (NormalizeView(view, "custom"), from, to);
        }

        var anchor = (anchorDate ?? todayLocal).Date;
        var normalized = NormalizeView(view, "weekly");

        return normalized switch
        {
            "daily" => ("daily", anchor, anchor),
            "monthly" => (
                "monthly",
                new DateTime(anchor.Year, anchor.Month, 1),
                new DateTime(anchor.Year, anchor.Month, DateTime.DaysInMonth(anchor.Year, anchor.Month))),
            _ => (
                "weekly",
                ShiftConflictService.GetWeekStartMonday(anchor),
                ShiftConflictService.GetWeekStartMonday(anchor).AddDays(6))
        };
    }

    private static string NormalizeView(string? view, string fallback) =>
        view?.Trim().ToLowerInvariant() switch
        {
            "daily" => "daily",
            "weekly" => "weekly",
            "monthly" => "monthly",
            "custom" => "custom",
            _ => fallback
        };

    public static StaffingCoverageStatus CalculateCoverageStatus(int requiredCount, int assignedCount)
    {
        if (assignedCount < requiredCount)
            return StaffingCoverageStatus.Understaffed;
        if (assignedCount > requiredCount)
            return StaffingCoverageStatus.Overstaffed;
        return StaffingCoverageStatus.FullyStaffed;
    }

    public async Task<ShiftRosterResponseDto> GetRosterAsync(
        string view,
        DateTime? anchorDate,
        DateTime? fromDate,
        DateTime? toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        string? search,
        bool includeCancelled,
        CancellationToken cancellationToken = default)
    {
        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        var (normalizedView, start, end) = ResolveDateWindow(view, anchorDate, fromDate, toDate, todayLocal);

        var query = _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Where(a => a.ShiftDate >= start && a.ShiftDate <= end);

        if (!includeCancelled)
            query = query.Where(a => a.Status != ShiftAssignmentStatus.Cancelled);

        if (departmentId.HasValue)
            query = query.Where(a => a.DepartmentId == departmentId.Value);

        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);

        if (shiftTemplateId.HasValue)
            query = query.Where(a => a.ShiftTemplateId == shiftTemplateId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                (a.Employee != null &&
                 (a.Employee.FirstName.Contains(term) ||
                  a.Employee.LastName.Contains(term) ||
                  a.Employee.Email.Contains(term))) ||
                (a.ShiftTemplateName != null && a.ShiftTemplateName.Contains(term)));
        }

        var assignments = await query
            .OrderBy(a => a.ShiftDate)
            .ThenBy(a => a.ScheduledStart)
            .ThenBy(a => a.Employee!.FirstName)
            .ToListAsync(cancellationToken);

        var mapped = assignments.Select(ShiftAssignmentService.ToResponse).ToList();

        var activeMapped = mapped
            .Where(a => !string.Equals(a.Status, nameof(ShiftAssignmentStatus.Cancelled), StringComparison.OrdinalIgnoreCase))
            .ToList();

        var departmentSummary = activeMapped
            .GroupBy(a => new { a.DepartmentId, a.DepartmentName })
            .Select(g => new RosterDepartmentSummaryDto(
                g.Key.DepartmentId,
                g.Key.DepartmentName,
                g.Count(),
                g.Select(x => x.EmployeeId).Distinct().Count(),
                g.Sum(x => x.ScheduledHours)))
            .OrderBy(s => s.DepartmentName)
            .ToList();

        var coverage = await GetStaffingCoverageAsync(start, end, departmentId, shiftTemplateId, cancellationToken);

        var totalHours = activeMapped.Sum(a => a.ScheduledHours);
        var uniqueEmployees = activeMapped.Select(a => a.EmployeeId).Distinct().Count();
        var conflictCount = activeMapped.Count(a => !string.IsNullOrWhiteSpace(a.ConflictDetails));

        return new ShiftRosterResponseDto(
            normalizedView,
            start,
            end,
            mapped.Count,
            uniqueEmployees,
            totalHours,
            conflictCount,
            mapped,
            departmentSummary,
            coverage);
    }

    public async Task<IReadOnlyList<StaffingRequirementResponseDto>> GetStaffingRequirementsAsync(
        int? departmentId,
        int? shiftTemplateId,
        bool? isActive,
        CancellationToken cancellationToken = default)
    {
        var query = _context.StaffingRequirements
            .AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.ShiftTemplate)
            .AsQueryable();

        if (departmentId.HasValue)
            query = query.Where(r => r.DepartmentId == departmentId.Value);

        if (shiftTemplateId.HasValue)
            query = query.Where(r => r.ShiftTemplateId == shiftTemplateId.Value);

        if (isActive.HasValue)
            query = query.Where(r => r.IsActive == isActive.Value);

        var items = await query
            .OrderBy(r => r.Department!.Name)
            .ThenBy(r => r.ShiftTemplate!.StartTime)
            .ThenByDescending(r => r.EffectiveFrom)
            .ToListAsync(cancellationToken);

        return items.Select(ToRequirementResponse).ToList();
    }

    public async Task<StaffingRequirementResponseDto> CreateStaffingRequirementAsync(
        StaffingRequirementDto dto,
        CancellationToken cancellationToken = default)
    {
        await ValidateRequirementReferencesAsync(dto.DepartmentId, dto.ShiftTemplateId, cancellationToken);

        var from = dto.EffectiveFrom.Date;
        var until = dto.EffectiveUntil?.Date;

        var overlapping = await _context.StaffingRequirements
            .AnyAsync(r =>
                r.IsActive &&
                r.DepartmentId == dto.DepartmentId &&
                r.ShiftTemplateId == dto.ShiftTemplateId &&
                (!until.HasValue || r.EffectiveFrom <= until.Value) &&
                (!r.EffectiveUntil.HasValue || r.EffectiveUntil.Value >= from),
                cancellationToken);

        if (dto.IsActive && overlapping)
        {
            throw ShiftOperationException.Conflict(
                "An active staffing requirement already exists for this department and shift template during the selected date range.");
        }

        var now = DateTime.UtcNow;
        var entity = new StaffingRequirement
        {
            DepartmentId = dto.DepartmentId,
            ShiftTemplateId = dto.ShiftTemplateId,
            RequiredEmployeeCount = dto.RequiredEmployeeCount,
            EffectiveFrom = from,
            EffectiveUntil = until,
            IsActive = dto.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.StaffingRequirements.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        await _context.Entry(entity).Reference(r => r.Department).LoadAsync(cancellationToken);
        await _context.Entry(entity).Reference(r => r.ShiftTemplate).LoadAsync(cancellationToken);
        return ToRequirementResponse(entity);
    }

    public async Task<StaffingRequirementResponseDto> UpdateStaffingRequirementAsync(
        int id,
        StaffingRequirementDto dto,
        CancellationToken cancellationToken = default)
    {
        var entity = await _context.StaffingRequirements
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity == null)
            throw ShiftOperationException.NotFound("Staffing requirement not found.");

        await ValidateRequirementReferencesAsync(dto.DepartmentId, dto.ShiftTemplateId, cancellationToken);

        var from = dto.EffectiveFrom.Date;
        var until = dto.EffectiveUntil?.Date;

        if (dto.IsActive)
        {
            var overlapping = await _context.StaffingRequirements
                .AnyAsync(r =>
                    r.Id != id &&
                    r.IsActive &&
                    r.DepartmentId == dto.DepartmentId &&
                    r.ShiftTemplateId == dto.ShiftTemplateId &&
                    (!until.HasValue || r.EffectiveFrom <= until.Value) &&
                    (!r.EffectiveUntil.HasValue || r.EffectiveUntil.Value >= from),
                    cancellationToken);

            if (overlapping)
            {
                throw ShiftOperationException.Conflict(
                    "Another active staffing requirement overlaps this department, template, and date range.");
            }
        }

        entity.DepartmentId = dto.DepartmentId;
        entity.ShiftTemplateId = dto.ShiftTemplateId;
        entity.RequiredEmployeeCount = dto.RequiredEmployeeCount;
        entity.EffectiveFrom = from;
        entity.EffectiveUntil = until;
        entity.IsActive = dto.IsActive;
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        await _context.Entry(entity).Reference(r => r.Department).LoadAsync(cancellationToken);
        await _context.Entry(entity).Reference(r => r.ShiftTemplate).LoadAsync(cancellationToken);
        return ToRequirementResponse(entity);
    }

    public async Task DeactivateStaffingRequirementAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var entity = await _context.StaffingRequirements
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (entity == null)
            throw ShiftOperationException.NotFound("Staffing requirement not found.");

        entity.IsActive = false;
        entity.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StaffingCoverageItemDto>> GetStaffingCoverageAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default)
    {
        var start = fromDate.Date;
        var end = toDate.Date;
        if (end < start)
            throw new ShiftOperationException("toDate cannot be before fromDate.");
        if ((end - start).TotalDays > MaxRangeDays)
            throw new ShiftOperationException($"Coverage range cannot exceed {MaxRangeDays} days.");

        var reqQuery = _context.StaffingRequirements
            .AsNoTracking()
            .Include(r => r.Department)
            .Include(r => r.ShiftTemplate)
            .Where(r =>
                r.IsActive &&
                r.EffectiveFrom <= end &&
                (!r.EffectiveUntil.HasValue || r.EffectiveUntil.Value >= start));

        if (departmentId.HasValue)
            reqQuery = reqQuery.Where(r => r.DepartmentId == departmentId.Value);

        if (shiftTemplateId.HasValue)
            reqQuery = reqQuery.Where(r => r.ShiftTemplateId == shiftTemplateId.Value);

        var requirements = await reqQuery.ToListAsync(cancellationToken);
        if (requirements.Count == 0)
            return [];

        var deptIds = requirements.Select(r => r.DepartmentId).Distinct().ToList();
        var tplIds = requirements.Select(r => r.ShiftTemplateId).Distinct().ToList();

        var assignedCounts = await _context.ShiftAssignments
            .AsNoTracking()
            .Where(a =>
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ShiftTemplateId.HasValue &&
                deptIds.Contains(a.DepartmentId) &&
                tplIds.Contains(a.ShiftTemplateId.Value) &&
                a.ShiftDate >= start &&
                a.ShiftDate <= end)
            .GroupBy(a => new { Date = a.ShiftDate.Date, a.DepartmentId, TemplateId = a.ShiftTemplateId!.Value })
            .Select(g => new { g.Key.Date, g.Key.DepartmentId, g.Key.TemplateId, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var countLookup = assignedCounts.ToDictionary(
            x => (x.Date, x.DepartmentId, x.TemplateId),
            x => x.Count);

        var results = new List<StaffingCoverageItemDto>();
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            foreach (var req in requirements)
            {
                if (req.EffectiveFrom.Date > date ||
                    (req.EffectiveUntil.HasValue && req.EffectiveUntil.Value.Date < date))
                    continue;

                var assigned = countLookup.GetValueOrDefault((date, req.DepartmentId, req.ShiftTemplateId));
                var status = CalculateCoverageStatus(req.RequiredEmployeeCount, assigned);

                results.Add(new StaffingCoverageItemDto(
                    date,
                    req.DepartmentId,
                    req.Department?.Name ?? "Unassigned",
                    req.ShiftTemplateId,
                    req.ShiftTemplate?.Name ?? "Unknown",
                    req.RequiredEmployeeCount,
                    assigned,
                    req.RequiredEmployeeCount - assigned,
                    status.ToString()));
            }
        }

        return results
            .OrderBy(r => r.Date)
            .ThenBy(r => r.DepartmentName)
            .ThenBy(r => r.ShiftTemplateName)
            .ToList();
    }

    private async Task ValidateRequirementReferencesAsync(
        int departmentId,
        int shiftTemplateId,
        CancellationToken cancellationToken)
    {
        if (!await _context.Departments.AnyAsync(d => d.Id == departmentId, cancellationToken))
            throw new ShiftOperationException("Selected department does not exist.");

        if (!await _context.ShiftTemplates.AnyAsync(t => t.Id == shiftTemplateId, cancellationToken))
            throw new ShiftOperationException("Selected shift template does not exist.");
    }

    private static StaffingRequirementResponseDto ToRequirementResponse(StaffingRequirement r) =>
        new(
            r.Id,
            r.DepartmentId,
            r.Department?.Name ?? "Unassigned",
            r.ShiftTemplateId,
            r.ShiftTemplate?.Name ?? "Unknown",
            r.RequiredEmployeeCount,
            r.EffectiveFrom,
            r.EffectiveUntil,
            r.IsActive,
            r.CreatedAt,
            r.UpdatedAt);
}
