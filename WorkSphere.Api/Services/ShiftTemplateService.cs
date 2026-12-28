using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftTemplateService : IShiftTemplateService
{
    private readonly AppDbContext _context;

    public ShiftTemplateService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResponse<ShiftTemplateResponseDto>> GetTemplatesAsync(
        string? search,
        int? departmentId,
        bool? isActive,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _context.ShiftTemplates
            .AsNoTracking()
            .Include(t => t.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t =>
                t.Name.Contains(term) ||
                t.Description.Contains(term));
        }

        if (departmentId.HasValue)
        {
            query = query.Where(t => t.DepartmentId == departmentId.Value);
        }

        if (isActive.HasValue)
        {
            query = query.Where(t => t.IsActive == isActive.Value);
        }

        var totalRecords = await query.CountAsync(cancellationToken);

        query = sort?.ToLowerInvariant() switch
        {
            "name_desc" => query.OrderByDescending(t => t.Name).ThenByDescending(t => t.Id),
            "newest" => query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id),
            "oldest" => query.OrderBy(t => t.CreatedAt).ThenBy(t => t.Id),
            "start_time" => query.OrderBy(t => t.StartTime).ThenBy(t => t.Name),
            _ => query.OrderBy(t => t.Name).ThenBy(t => t.Id)
        };

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var data = items.Select(ToResponse).ToList();
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize));

        return new PagedResponse<ShiftTemplateResponseDto>(
            data,
            page,
            pageSize,
            totalRecords,
            totalPages);
    }

    public async Task<ShiftTemplateResponseDto?> GetTemplateByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var template = await _context.ShiftTemplates
            .AsNoTracking()
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        return template == null ? null : ToResponse(template);
    }

    public async Task<ShiftTemplateResponseDto> CreateTemplateAsync(
        ShiftTemplateCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        var name = dto.Name.Trim();
        await ValidateTemplateRulesAsync(name, dto.DepartmentId, dto.StartTime, dto.EndTime, dto.BreakDurationMinutes, dto.IsOvernight, null, cancellationToken);

        var now = DateTime.UtcNow;
        var template = new ShiftTemplate
        {
            Name = name,
            Description = dto.Description?.Trim() ?? string.Empty,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            BreakDurationMinutes = dto.BreakDurationMinutes,
            IsOvernight = dto.IsOvernight,
            IsActive = dto.IsActive,
            DepartmentId = dto.DepartmentId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.ShiftTemplates.Add(template);
        await _context.SaveChangesAsync(cancellationToken);

        await _context.Entry(template).Reference(t => t.Department).LoadAsync(cancellationToken);
        return ToResponse(template);
    }

    public async Task<ShiftTemplateResponseDto> UpdateTemplateAsync(
        int id,
        ShiftTemplateUpdateDto dto,
        CancellationToken cancellationToken = default)
    {
        var template = await _context.ShiftTemplates
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (template == null)
            throw ShiftOperationException.NotFound("Shift template not found.");

        var name = dto.Name.Trim();
        await ValidateTemplateRulesAsync(name, dto.DepartmentId, dto.StartTime, dto.EndTime, dto.BreakDurationMinutes, dto.IsOvernight, id, cancellationToken);

        template.Name = name;
        template.Description = dto.Description?.Trim() ?? string.Empty;
        template.StartTime = dto.StartTime;
        template.EndTime = dto.EndTime;
        template.BreakDurationMinutes = dto.BreakDurationMinutes;
        template.IsOvernight = dto.IsOvernight;
        template.IsActive = dto.IsActive;
        template.DepartmentId = dto.DepartmentId;
        template.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        if (template.DepartmentId.HasValue)
            await _context.Entry(template).Reference(t => t.Department).LoadAsync(cancellationToken);
        else
            template.Department = null;

        return ToResponse(template);
    }

    public async Task<ShiftTemplateResponseDto> SetTemplateStatusAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var template = await _context.ShiftTemplates
            .Include(t => t.Department)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (template == null)
            throw ShiftOperationException.NotFound("Shift template not found.");

        template.IsActive = isActive;
        template.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return ToResponse(template);
    }

    public async Task<(bool WasDeleted, string Message)> DeleteOrDeactivateTemplateAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var template = await _context.ShiftTemplates
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

        if (template == null)
            throw ShiftOperationException.NotFound("Shift template not found.");

        var hasAssignments = await _context.ShiftAssignments
            .AnyAsync(a => a.ShiftTemplateId == id, cancellationToken);

        var hasRequirements = await _context.StaffingRequirements
            .AnyAsync(r => r.ShiftTemplateId == id, cancellationToken);

        if (hasAssignments || hasRequirements)
        {
            template.IsActive = false;
            template.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            return (false, "Shift template is referenced by existing schedules or staffing requirements and has been deactivated instead of deleted.");
        }

        _context.ShiftTemplates.Remove(template);
        await _context.SaveChangesAsync(cancellationToken);
        return (true, "Shift template deleted successfully.");
    }

    private async Task ValidateTemplateRulesAsync(
        string name,
        int? departmentId,
        TimeSpan startTime,
        TimeSpan endTime,
        int breakDurationMinutes,
        bool isOvernight,
        int? excludeId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ShiftOperationException("Shift template name is required.");

        if (breakDurationMinutes < 0)
            throw new ShiftOperationException("Break duration cannot be negative.");

        if (!isOvernight && endTime <= startTime)
            throw new ShiftOperationException("End time must be after start time for non-overnight shifts.");

        var duration = ShiftSchedulingTimeHelper.CalculateTemplateDuration(startTime, endTime, isOvernight);
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromHours(24))
            throw new ShiftOperationException("Shift duration must be greater than 0 and no more than 24 hours.");

        if (breakDurationMinutes >= duration.TotalMinutes)
            throw new ShiftOperationException("Break duration must be less than the total shift duration.");

        if (departmentId.HasValue)
        {
            var deptExists = await _context.Departments
                .AnyAsync(d => d.Id == departmentId.Value, cancellationToken);
            if (!deptExists)
                throw new ShiftOperationException("Selected department does not exist.");
        }

        var normalizedName = name.ToLowerInvariant();
        var duplicateExists = await _context.ShiftTemplates
            .AnyAsync(t =>
                (!excludeId.HasValue || t.Id != excludeId.Value) &&
                t.DepartmentId == departmentId &&
                t.Name.ToLower() == normalizedName,
                cancellationToken);

        if (duplicateExists)
        {
            throw ShiftOperationException.Conflict(
                departmentId.HasValue
                    ? "A shift template with this name already exists for the selected department."
                    : "A global shift template with this name already exists.");
        }
    }

    private static ShiftTemplateResponseDto ToResponse(ShiftTemplate template)
    {
        var duration = ShiftSchedulingTimeHelper.CalculateTemplateDuration(
            template.StartTime,
            template.EndTime,
            template.IsOvernight);

        return new ShiftTemplateResponseDto(
            template.Id,
            template.Name,
            template.Description,
            template.StartTime,
            template.EndTime,
            template.BreakDurationMinutes,
            template.IsOvernight,
            ShiftSchedulingTimeHelper.CalculateTotalHours(duration),
            ShiftSchedulingTimeHelper.CalculateNetHours(duration, template.BreakDurationMinutes),
            template.IsActive,
            template.DepartmentId,
            template.Department?.Name,
            template.CreatedAt,
            template.UpdatedAt);
    }
}
