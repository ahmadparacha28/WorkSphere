using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class AuditLogService : IAuditLogService
{
    private readonly AppDbContext _context;

    public AuditLogService(AppDbContext context)
    {
        _context = context;
    }

    public async Task RecordAuthenticationEventAsync(
        string? userId,
        string? userName,
        IEnumerable<string> roles,
        string action,
        string? ipAddress,
        CancellationToken cancellationToken)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = Limit(userId, 450),
            UserName = Limit(userName, 256),
            UserRole = Limit(string.Join(", ", roles.Distinct(StringComparer.Ordinal)), 256),
            Action = action,
            EntityName = "Authentication",
            Description = action == "Login"
                ? "Successful login."
                : "Successful logout.",
            IpAddress = Limit(ipAddress, 45),
            CreatedAt = DateTimeOffset.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<AuditLogPageResponse> GetLogsAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken)
    {
        var logs = ApplyFilters(_context.AuditLogs.AsNoTracking(), query);
        var totalRecords = await logs.CountAsync(cancellationToken);

        logs = string.Equals(query.Sort, "oldest", StringComparison.OrdinalIgnoreCase)
            ? logs.OrderBy(log => log.CreatedAt).ThenBy(log => log.Id)
            : logs.OrderByDescending(log => log.CreatedAt).ThenByDescending(log => log.Id);

        var data = await logs
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(log => new AuditLogResponse(
                log.Id,
                log.UserId,
                log.UserName,
                log.UserRole,
                log.Action,
                log.EntityName,
                log.EntityId,
                log.Description,
                log.OldValues,
                log.NewValues,
                log.IpAddress,
                log.CreatedAt))
            .ToListAsync(cancellationToken);

        return new AuditLogPageResponse(
            data,
            query.Page,
            query.PageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / query.PageSize)));
    }

    public async Task<AuditLogResponse?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken)
    {
        return await _context.AuditLogs
            .AsNoTracking()
            .Where(log => log.Id == id)
            .Select(log => new AuditLogResponse(
                log.Id,
                log.UserId,
                log.UserName,
                log.UserRole,
                log.Action,
                log.EntityName,
                log.EntityId,
                log.Description,
                log.OldValues,
                log.NewValues,
                log.IpAddress,
                log.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AuditLogFiltersResponse> GetFiltersAsync(
        CancellationToken cancellationToken)
    {
        var userOptions = await _context.AuditLogs
            .AsNoTracking()
            .Where(log => log.UserId != null)
            .Select(log => new { log.UserId, log.UserName })
            .Distinct()
            .OrderBy(user => user.UserName)
            .Take(100)
            .ToListAsync(cancellationToken);

        var users = userOptions
            .Select(user => new AuditLogUserFilterResponse(
                user.UserId!,
                user.UserName ?? "Unknown user"))
            .ToList();

        var actions = await _context.AuditLogs
            .AsNoTracking()
            .Select(log => log.Action)
            .Distinct()
            .OrderBy(action => action)
            .ToListAsync(cancellationToken);

        var entities = await _context.AuditLogs
            .AsNoTracking()
            .Select(log => log.EntityName)
            .Distinct()
            .OrderBy(entity => entity)
            .ToListAsync(cancellationToken);

        return new AuditLogFiltersResponse(users, actions, entities);
    }

    public async Task RecordCustomEventAsync(
        string? userId,
        string? userName,
        IEnumerable<string> roles,
        string action,
        string entityName,
        string? entityId,
        string description,
        string? newValues,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = Limit(userId, 450),
            UserName = Limit(userName, 256),
            UserRole = Limit(string.Join(", ", roles.Distinct(StringComparer.Ordinal)), 256),
            Action = Limit(action, 80) ?? "Updated",
            EntityName = Limit(entityName, 120) ?? "System",
            EntityId = Limit(entityId, 128),
            Description = Limit(description, 1000) ?? string.Empty,
            NewValues = newValues,
            IpAddress = Limit(ipAddress, 45),
            CreatedAt = DateTimeOffset.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static IQueryable<AuditLog> ApplyFilters(
        IQueryable<AuditLog> logs,
        AuditLogQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            logs = logs.Where(log =>
                (log.UserName != null && log.UserName.Contains(search)) ||
                log.Action.Contains(search) ||
                log.EntityName.Contains(search) ||
                (log.EntityId != null && log.EntityId.Contains(search)) ||
                log.Description.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(query.UserId))
            logs = logs.Where(log => log.UserId == query.UserId);
        if (!string.IsNullOrWhiteSpace(query.Action))
            logs = logs.Where(log => log.Action == query.Action);
        if (!string.IsNullOrWhiteSpace(query.EntityName))
            logs = logs.Where(log => log.EntityName == query.EntityName);
        if (query.FromDate.HasValue)
            logs = logs.Where(log => log.CreatedAt >= query.FromDate.Value);
        if (query.ToDate.HasValue)
            logs = logs.Where(log => log.CreatedAt <= query.ToDate.Value);

        return logs;
    }

    private static string? Limit(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
            return value;

        return value[..maxLength];
    }
}
