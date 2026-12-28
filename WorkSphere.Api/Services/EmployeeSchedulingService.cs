using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class EmployeeSchedulingService : IEmployeeSchedulingService
{
    private readonly AppDbContext _context;
    private readonly ShiftSchedulingOptions _options;

    public EmployeeSchedulingService(
        AppDbContext context,
        IOptions<ShiftSchedulingOptions> options)
    {
        _context = context;
        _options = options.Value;
    }

    public async Task<MyShiftsOverviewResponseDto> GetMyShiftsAsync(
        int employeeId,
        string view,
        DateTime? anchorDate,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default)
    {
        var nowLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId);
        var today = nowLocal.Date;
        var (normalizedView, start, end) = ShiftRosterService.ResolveDateWindow(view, anchorDate, fromDate, toDate, today);

        var shifts = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.ShiftDate >= start &&
                a.ShiftDate <= end)
            .OrderBy(a => a.ShiftDate)
            .ThenBy(a => a.ScheduledStart)
            .ToListAsync(cancellationToken);

        var todayShift = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ShiftDate == today)
            .OrderBy(a => a.ScheduledStart)
            .FirstOrDefaultAsync(cancellationToken);

        var upcomingShift = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.Status != ShiftAssignmentStatus.Completed &&
                a.ScheduledStart > nowLocal)
            .OrderBy(a => a.ScheduledStart)
            .FirstOrDefaultAsync(cancellationToken);

        var mapped = shifts.Select(ShiftAssignmentService.ToResponse).ToList();
        var totalHours = mapped
            .Where(s => !string.Equals(s.Status, nameof(ShiftAssignmentStatus.Cancelled), StringComparison.OrdinalIgnoreCase))
            .Sum(s => s.ScheduledHours);

        return new MyShiftsOverviewResponseDto(
            normalizedView,
            start,
            end,
            totalHours,
            todayShift == null ? null : ShiftAssignmentService.ToResponse(todayShift),
            upcomingShift == null ? null : ShiftAssignmentService.ToResponse(upcomingShift),
            mapped);
    }

    public async Task<IReadOnlyList<ShiftAssignmentResponseDto>> GetMyUpcomingShiftsAsync(
        int employeeId,
        int days,
        CancellationToken cancellationToken = default)
    {
        var boundedDays = Math.Clamp(days, 1, 90);
        var nowLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId);
        var today = nowLocal.Date;
        var until = today.AddDays(boundedDays);

        var shifts = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                a.ShiftDate >= today &&
                a.ShiftDate <= until)
            .OrderBy(a => a.ScheduledStart)
            .ToListAsync(cancellationToken);

        return shifts.Select(ShiftAssignmentService.ToResponse).ToList();
    }

    public async Task<ShiftAssignmentResponseDto?> GetMyShiftByIdAsync(
        int employeeId,
        int assignmentId,
        CancellationToken cancellationToken = default)
    {
        var shift = await _context.ShiftAssignments
            .AsNoTracking()
            .Include(a => a.Employee)
            .Include(a => a.Department)
            .FirstOrDefaultAsync(a => a.Id == assignmentId && a.EmployeeId == employeeId, cancellationToken);

        return shift == null ? null : ShiftAssignmentService.ToResponse(shift);
    }

    public async Task<IReadOnlyList<EligibleColleagueDto>> GetEligibleColleaguesAsync(
        int currentEmployeeId,
        int? departmentId,
        CancellationToken cancellationToken = default)
    {
        var offboardedIds = _context.EmployeeOffboardings
            .Where(o => o.Status == "Completed")
            .Select(o => o.EmployeeId);

        var query = _context.Employees
            .AsNoTracking()
            .Include(e => e.Department)
            .Where(e => e.Id != currentEmployeeId && !offboardedIds.Contains(e.Id));

        if (departmentId.HasValue)
            query = query.Where(e => e.DepartmentId == departmentId.Value);

        return await query
            .OrderBy(e => e.FirstName)
            .ThenBy(e => e.LastName)
            .Select(e => new EligibleColleagueDto(
                e.Id,
                e.FirstName + " " + e.LastName,
                e.DepartmentId,
                e.Department != null ? e.Department.Name : "Unassigned",
                e.Position))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<EmployeeAvailabilityResponseDto>> GetTeamAvailabilityAsync(
        int? employeeId,
        int? departmentId,
        DayOfWeek? dayOfWeek,
        bool? isAvailable,
        CancellationToken cancellationToken = default)
    {
        var query = _context.EmployeeAvailabilities
            .AsNoTracking()
            .Include(a => a.Employee)!
            .ThenInclude(e => e!.Department)
            .AsQueryable();

        if (employeeId.HasValue)
            query = query.Where(a => a.EmployeeId == employeeId.Value);

        if (departmentId.HasValue)
            query = query.Where(a => a.Employee != null && a.Employee.DepartmentId == departmentId.Value);

        if (dayOfWeek.HasValue)
            query = query.Where(a => a.DayOfWeek == dayOfWeek.Value);

        if (isAvailable.HasValue)
            query = query.Where(a => a.IsAvailable == isAvailable.Value);

        var items = await query
            .OrderBy(a => a.Employee!.FirstName)
            .ThenBy(a => a.DayOfWeek)
            .ThenBy(a => a.SpecificDate)
            .ToListAsync(cancellationToken);

        return items.Select(ToAvailabilityResponse).ToList();
    }

    public async Task<IReadOnlyList<EmployeeAvailabilityResponseDto>> GetMyAvailabilityAsync(
        int employeeId,
        CancellationToken cancellationToken = default)
    {
        var items = await _context.EmployeeAvailabilities
            .AsNoTracking()
            .Include(a => a.Employee)!
            .ThenInclude(e => e!.Department)
            .Where(a => a.EmployeeId == employeeId)
            .OrderBy(a => a.SpecificDate.HasValue ? 1 : 0)
            .ThenBy(a => a.DayOfWeek)
            .ThenBy(a => a.SpecificDate)
            .ToListAsync(cancellationToken);

        return items.Select(ToAvailabilityResponse).ToList();
    }

    public async Task<EmployeeAvailabilityResponseDto> CreateAvailabilityAsync(
        int employeeId,
        EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default)
    {
        var employee = await _context.Employees
            .Include(e => e.Department)
            .FirstOrDefaultAsync(e => e.Id == employeeId, cancellationToken);
        if (employee == null)
            throw ShiftOperationException.NotFound("Employee not found.");

        var specificDate = dto.SpecificDate?.Date;
        var dayOfWeek = specificDate?.DayOfWeek ?? dto.DayOfWeek;
        var effectiveFrom = specificDate ?? dto.EffectiveFrom.Date;
        var effectiveUntil = specificDate ?? dto.EffectiveUntil?.Date;

        var duplicate = await _context.EmployeeAvailabilities
            .AnyAsync(a =>
                a.EmployeeId == employeeId &&
                a.SpecificDate == specificDate &&
                a.DayOfWeek == dayOfWeek &&
                (!effectiveUntil.HasValue || a.EffectiveFrom <= effectiveUntil.Value) &&
                (!a.EffectiveUntil.HasValue || a.EffectiveUntil.Value >= effectiveFrom),
                cancellationToken);

        if (duplicate)
        {
            throw ShiftOperationException.Conflict(
                specificDate.HasValue
                    ? "An availability exception already exists for this date."
                    : "An overlapping availability rule already exists for this weekday.");
        }

        var now = DateTime.UtcNow;
        var entity = new EmployeeAvailability
        {
            EmployeeId = employeeId,
            DayOfWeek = dayOfWeek,
            SpecificDate = specificDate,
            AvailableFrom = dto.IsAvailable ? dto.AvailableFrom : null,
            AvailableUntil = dto.IsAvailable ? dto.AvailableUntil : null,
            IsAvailable = dto.IsAvailable,
            EffectiveFrom = effectiveFrom,
            EffectiveUntil = effectiveUntil,
            Notes = dto.Notes?.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.EmployeeAvailabilities.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        entity.Employee = employee;
        return ToAvailabilityResponse(entity);
    }

    public async Task<EmployeeAvailabilityResponseDto> UpdateAvailabilityAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default)
    {
        var entity = await _context.EmployeeAvailabilities
            .Include(a => a.Employee)!
            .ThenInclude(e => e!.Department)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (entity == null)
            throw ShiftOperationException.NotFound("Availability record not found.");

        if (!isAdminOrHr && entity.EmployeeId != currentEmployeeId)
            throw ShiftOperationException.Forbidden("You can only update your own availability.");

        var specificDate = dto.SpecificDate?.Date;
        var dayOfWeek = specificDate?.DayOfWeek ?? dto.DayOfWeek;
        var effectiveFrom = specificDate ?? dto.EffectiveFrom.Date;
        var effectiveUntil = specificDate ?? dto.EffectiveUntil?.Date;

        var duplicate = await _context.EmployeeAvailabilities
            .AnyAsync(a =>
                a.Id != id &&
                a.EmployeeId == entity.EmployeeId &&
                a.SpecificDate == specificDate &&
                a.DayOfWeek == dayOfWeek &&
                (!effectiveUntil.HasValue || a.EffectiveFrom <= effectiveUntil.Value) &&
                (!a.EffectiveUntil.HasValue || a.EffectiveUntil.Value >= effectiveFrom),
                cancellationToken);

        if (duplicate)
        {
            throw ShiftOperationException.Conflict(
                "Another availability rule overlaps with this day and effective period.");
        }

        entity.DayOfWeek = dayOfWeek;
        entity.SpecificDate = specificDate;
        entity.AvailableFrom = dto.IsAvailable ? dto.AvailableFrom : null;
        entity.AvailableUntil = dto.IsAvailable ? dto.AvailableUntil : null;
        entity.IsAvailable = dto.IsAvailable;
        entity.EffectiveFrom = effectiveFrom;
        entity.EffectiveUntil = effectiveUntil;
        entity.Notes = dto.Notes?.Trim();
        entity.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return ToAvailabilityResponse(entity);
    }

    public async Task DeleteAvailabilityAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default)
    {
        var entity = await _context.EmployeeAvailabilities
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

        if (entity == null)
            throw ShiftOperationException.NotFound("Availability record not found.");

        if (!isAdminOrHr && entity.EmployeeId != currentEmployeeId)
            throw ShiftOperationException.Forbidden("You can only delete your own availability.");

        _context.EmployeeAvailabilities.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static EmployeeAvailabilityResponseDto ToAvailabilityResponse(EmployeeAvailability a) =>
        new(
            a.Id,
            a.EmployeeId,
            a.Employee == null ? "Unknown" : $"{a.Employee.FirstName} {a.Employee.LastName}",
            a.Employee?.Department?.Name ?? "Unassigned",
            a.DayOfWeek,
            a.SpecificDate,
            a.AvailableFrom,
            a.AvailableUntil,
            a.IsAvailable,
            a.EffectiveFrom,
            a.EffectiveUntil,
            a.Notes,
            a.CreatedAt,
            a.UpdatedAt);
}
