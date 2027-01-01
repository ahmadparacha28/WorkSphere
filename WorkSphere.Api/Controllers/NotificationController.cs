using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly NotificationService _notificationService;

    public NotificationController(
        AppDbContext context,
        NotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // GET: api/Notification
    [HttpGet]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] bool? isRead = null,
        [FromQuery] string? category = null,
        [FromQuery] string? search = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            return BadRequest(new { message = "fromDate cannot be later than toDate." });

        var query = _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (isRead.HasValue)
            query = query.Where(n => n.IsRead == isRead.Value);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var normalized = NotificationCategories.Normalize(category);
            query = query.Where(n => n.Category == normalized);
        }

        if (fromDate.HasValue)
            query = query.Where(n => n.CreatedAt >= fromDate.Value.Date);

        if (toDate.HasValue)
            query = query.Where(n => n.CreatedAt < toDate.Value.Date.AddDays(1));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(n => n.Title.Contains(term) || n.Message.Contains(term));
        }

        var totalRecords = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var response = new PagedResponse<NotificationResponseDto>(
            items.Select(NotificationService.ToDto).ToList(),
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize)));

        return Ok(response);
    }

    // GET: api/Notification/unread-count
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var count = await _context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead, cancellationToken);

        return Ok(new { unreadCount = count });
    }

    // GET: api/Notification/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetNotificationById(int id, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        if (id < 1)
            return BadRequest(new { message = "Notification ID must be positive." });

        var notification = await _context.Notifications
            .AsNoTracking()
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return NotFound(new { message = "Notification not found." });

        return Ok(NotificationService.ToDto(notification));
    }

    // PATCH & PUT: api/Notification/1/read
    [HttpPatch("{id:int}/read")]
    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> MarkAsRead(int id, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return NotFound(new { message = "Notification not found." });

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
            await _notificationService.NotifyUnreadCountChangedAsync(userId);
        }

        return Ok(new { message = "Notification marked as read.", notification = NotificationService.ToDto(notification) });
    }

    // PATCH: api/Notification/read-bulk
    [HttpPatch("read-bulk")]
    public async Task<IActionResult> MarkSelectedAsRead(
        [FromBody] NotificationBulkReadDto dto,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var ids = dto.Ids.Distinct().ToList();
        var now = DateTime.UtcNow;

        var updated = await _context.Notifications
            .Where(n => n.UserId == userId && ids.Contains(n.Id) && !n.IsRead)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, now),
                cancellationToken);

        if (updated > 0)
            await _notificationService.NotifyUnreadCountChangedAsync(userId);

        return Ok(new { message = $"{updated} notification(s) marked as read.", updatedCount = updated });
    }

    // PATCH & PUT: api/Notification/read-all
    [HttpPatch("read-all")]
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var now = DateTime.UtcNow;
        var updated = await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.ReadAt, now),
                cancellationToken);

        await _notificationService.NotifyUnreadCountChangedAsync(userId);

        return Ok(new { message = "All notifications marked as read.", updatedCount = updated });
    }

    // DELETE: api/Notification/1
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteNotification(int id, CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var notification = await _context.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId, cancellationToken);

        if (notification == null)
            return NotFound(new { message = "Notification not found." });

        _context.Notifications.Remove(notification);
        await _context.SaveChangesAsync(cancellationToken);
        await _notificationService.NotifyUnreadCountChangedAsync(userId);

        return Ok(new { message = "Notification deleted successfully." });
    }

    // =========================================
    // PREFERENCES
    // =========================================

    // GET: api/Notification/preferences
    [HttpGet("preferences")]
    public async Task<IActionResult> GetPreferences(CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var saved = await _context.NotificationPreferences
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .ToDictionaryAsync(p => p.Category, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var items = NotificationCategories.All
            .Select(category =>
            {
                var isMandatory = NotificationCategories.MandatoryInApp.Contains(category);
                saved.TryGetValue(category, out var pref);
                return new NotificationPreferenceItemDto(
                    category,
                    isMandatory || (pref?.InAppEnabled ?? true),
                    pref?.BrowserEnabled ?? true,
                    isMandatory);
            })
            .ToList();

        return Ok(items);
    }

    // PUT: api/Notification/preferences
    [HttpPut("preferences")]
    public async Task<IActionResult> UpdatePreferences(
        [FromBody] NotificationPreferencesUpdateDto dto,
        CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var existing = await _context.NotificationPreferences
            .Where(p => p.UserId == userId)
            .ToListAsync(cancellationToken);

        var lookup = existing.ToDictionary(p => p.Category, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        foreach (var item in dto.Preferences)
        {
            var category = NotificationCategories.Normalize(item.Category);
            var isMandatory = NotificationCategories.MandatoryInApp.Contains(category);
            var inApp = isMandatory || item.InAppEnabled;

            if (lookup.TryGetValue(category, out var pref))
            {
                pref.InAppEnabled = inApp;
                pref.BrowserEnabled = item.BrowserEnabled;
                pref.UpdatedAt = now;
            }
            else
            {
                var created = new NotificationPreference
                {
                    UserId = userId,
                    Category = category,
                    InAppEnabled = inApp,
                    BrowserEnabled = item.BrowserEnabled,
                    UpdatedAt = now
                };
                _context.NotificationPreferences.Add(created);
                lookup[category] = created;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return await GetPreferences(cancellationToken);
    }

    // POST: api/Notification/preferences/reset
    [HttpPost("preferences/reset")]
    public async Task<IActionResult> ResetPreferences(CancellationToken cancellationToken = default)
    {
        var userId = GetUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        await _context.NotificationPreferences
            .Where(p => p.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);

        return await GetPreferences(cancellationToken);
    }

    // =========================================
    // ACTIVITY FEED (Reuses AuditLogs safely)
    // =========================================

    // GET: api/Notification/activity-feed
    [HttpGet("activity-feed")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetActivityFeed(
        [FromQuery] string? category = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 50)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 50." });

        var query = _context.AuditLogs
            .AsNoTracking()
            .Where(l => l.EntityName != "Authentication");

        if (!User.IsInRole("Admin") && !User.IsInRole("HR") && User.IsInRole("Finance"))
        {
            query = query.Where(l =>
                l.EntityName == "Payroll" ||
                l.EntityName == "Expense" ||
                l.EntityName == "ExpensePayment" ||
                l.EntityName == "OvertimeRecord");
        }

        if (fromDate.HasValue)
        {
            var start = new DateTimeOffset(fromDate.Value.Date, TimeSpan.Zero);
            query = query.Where(l => l.CreatedAt >= start);
        }

        if (toDate.HasValue)
        {
            var end = new DateTimeOffset(toDate.Value.Date.AddDays(1), TimeSpan.Zero);
            query = query.Where(l => l.CreatedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = cat switch
            {
                "leave" => query.Where(l => l.EntityName == "LeaveRequest"),
                "attendance" => query.Where(l => l.EntityName == "Attendance"),
                "payroll" => query.Where(l => l.EntityName == "Payroll"),
                "performance" => query.Where(l => l.EntityName.StartsWith("Performance")),
                "recruitment" => query.Where(l => l.EntityName.StartsWith("Job")),
                "onboarding" => query.Where(l => l.EntityName.Contains("Onboarding") || l.EntityName.Contains("Offboarding")),
                "expenses" or "expense" => query.Where(l => l.EntityName.StartsWith("Expense")),
                "shifts" or "shift" => query.Where(l => l.EntityName.StartsWith("Shift") || l.EntityName == "OvertimeRecord" || l.EntityName == "StaffingRequirement"),
                _ => query
            };
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(l =>
                l.Description.Contains(term) ||
                l.EntityName.Contains(term) ||
                (l.UserName != null && l.UserName.Contains(term)));
        }

        var totalRecords = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(l => new ActivityFeedItemDto(
                l.Id,
                l.UserName,
                l.UserRole,
                l.Action,
                l.EntityName,
                l.EntityId,
                MapEntityToCategory(l.EntityName),
                l.Description,
                l.CreatedAt))
            .ToListAsync(cancellationToken);

        return Ok(new PagedResponse<ActivityFeedItemDto>(
            rows,
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize))));
    }

    private static string MapEntityToCategory(string entityName) =>
        entityName switch
        {
            "LeaveRequest" => NotificationCategories.Leave,
            "Attendance" => NotificationCategories.Attendance,
            "Payroll" => NotificationCategories.Payroll,
            var n when n.StartsWith("Performance") => NotificationCategories.Performance,
            var n when n.StartsWith("Job") => NotificationCategories.Recruitment,
            var n when n.Contains("Onboarding") || n.Contains("Offboarding") => NotificationCategories.Onboarding,
            var n when n.StartsWith("Expense") => NotificationCategories.Expenses,
            var n when n.StartsWith("Shift") || n == "OvertimeRecord" || n == "StaffingRequirement" => NotificationCategories.Shifts,
            _ => NotificationCategories.General
        };
}
