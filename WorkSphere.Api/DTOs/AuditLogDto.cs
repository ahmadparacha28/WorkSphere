namespace WorkSphere.Api.DTOs;

/// <summary>Filters and paging options for audit log queries.</summary>
public sealed record AuditLogQuery(
    string? Search,
    string? UserId,
    string? Action,
    string? EntityName,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    string Sort,
    int Page,
    int PageSize);

/// <summary>An audit log entry returned to an authorized reviewer.</summary>
public sealed record AuditLogResponse(
    long Id,
    string? UserId,
    string? UserName,
    string? UserRole,
    string Action,
    string EntityName,
    string? EntityId,
    string Description,
    string? OldValues,
    string? NewValues,
    string? IpAddress,
    DateTimeOffset CreatedAt);

/// <summary>A page of audit log entries and its paging metadata.</summary>
public sealed record AuditLogPageResponse(
    IReadOnlyList<AuditLogResponse> Data,
    int CurrentPage,
    int PageSize,
    int TotalRecords,
    int TotalPages);

/// <summary>A user option available for filtering audit log entries.</summary>
public sealed record AuditLogUserFilterResponse(
    string UserId,
    string UserName);

/// <summary>Available values for audit log filters.</summary>
public sealed record AuditLogFiltersResponse(
    IReadOnlyList<AuditLogUserFilterResponse> Users,
    IReadOnlyList<string> Actions,
    IReadOnlyList<string> Entities);
