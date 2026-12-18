using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin,HR")]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    /// <summary>Returns a filtered, paginated list of audit log entries.</summary>
    [HttpGet]
    public async Task<IActionResult> GetLogs(
        string? search,
        string? userId,
        string? action,
        string? entityName,
        DateTimeOffset? fromDate,
        DateTimeOffset? toDate,
        string sort = "newest",
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("Page must be positive and pageSize must be between 1 and 100.");
        if (search?.Length > 200)
            return BadRequest("Search must be 200 characters or fewer.");
        if (userId?.Length > 450)
            return BadRequest("User ID is too long.");
        if (action?.Length > 80 || entityName?.Length > 120)
            return BadRequest("Action or entity filter is too long.");
        if (fromDate.HasValue && toDate.HasValue && fromDate > toDate)
            return BadRequest("fromDate cannot be later than toDate.");
        if (!string.Equals(sort, "newest", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Sort must be either newest or oldest.");
        }

        var query = new AuditLogQuery(
            search?.Trim(),
            userId,
            action,
            entityName,
            fromDate,
            toDate,
            sort,
            page,
            pageSize);

        return Ok(await _auditLogService.GetLogsAsync(query, cancellationToken));
    }

    /// <summary>Returns one audit log entry by its identifier.</summary>
    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetLog(
        long id,
        CancellationToken cancellationToken)
    {
        if (id < 1)
            return BadRequest("Audit log ID must be positive.");

        var log = await _auditLogService.GetByIdAsync(id, cancellationToken);
        return log == null ? NotFound() : Ok(log);
    }

    /// <summary>Returns distinct users, actions, and entities for filter controls.</summary>
    [HttpGet("filters")]
    public async Task<IActionResult> GetFilters(
        CancellationToken cancellationToken)
    {
        return Ok(await _auditLogService.GetFiltersAsync(cancellationToken));
    }
}
