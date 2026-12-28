using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IAuditLogService
{
    Task RecordAuthenticationEventAsync(
        string? userId,
        string? userName,
        IEnumerable<string> roles,
        string action,
        string? ipAddress,
        CancellationToken cancellationToken);

    Task<AuditLogPageResponse> GetLogsAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken);

    Task<AuditLogResponse?> GetByIdAsync(
        long id,
        CancellationToken cancellationToken);

    Task<AuditLogFiltersResponse> GetFiltersAsync(
        CancellationToken cancellationToken);

    Task RecordCustomEventAsync(
        string? userId,
        string? userName,
        IEnumerable<string> roles,
        string action,
        string entityName,
        string? entityId,
        string description,
        string? newValues,
        string? ipAddress,
        CancellationToken cancellationToken = default);
}
