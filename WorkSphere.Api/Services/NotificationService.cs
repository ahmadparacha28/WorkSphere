using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public class NotificationService
{
    public const string EventReceiveNotification = "ReceiveNotification";
    public const string EventUnreadCountUpdated = "UnreadCountUpdated";
    public const string EventActivityUpdated = "ActivityUpdated";
    public const string EventDashboardUpdated = "DashboardUpdated";

    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationRealtimeDispatcher _dispatcher;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(
        AppDbContext context,
        UserManager<ApplicationUser> userManager,
        INotificationRealtimeDispatcher dispatcher,
        ILogger<NotificationService> logger)
    {
        _context = context;
        _userManager = userManager;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public static NotificationResponseDto ToDto(Notification n) =>
        new(
            n.Id,
            n.Title,
            n.Message,
            n.Type,
            n.Category,
            n.Priority.ToString(),
            n.RelatedEntityType,
            n.RelatedEntityId,
            n.IsRead,
            n.ReadAt,
            n.CreatedAt,
            n.ExpiresAt,
            n.Link);

    public async Task CreateForUserAsync(
        string userId,
        string title,
        string message,
        string type = "General",
        string? link = null,
        NotificationPriority priority = NotificationPriority.Normal,
        string? relatedEntityType = null,
        string? relatedEntityId = null,
        string? category = null,
        DateTime? expiresAt = null)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return;

        var resolvedCategory = NotificationCategories.Normalize(category ?? type);
        var isMandatory = NotificationCategories.MandatoryInApp.Contains(resolvedCategory);

        if (!isMandatory && !await IsInAppEnabledAsync(userId, resolvedCategory))
            return;

        var notification = BuildNotification(
            userId, title, message, type, resolvedCategory, priority,
            relatedEntityType, relatedEntityId, link, expiresAt, DateTime.UtcNow);

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync();

        await PublishNotificationWithCountAsync(notification);
    }

    public async Task CreateForEmployeeAsync(
        int employeeId,
        string title,
        string message,
        string type = "General",
        string? link = null,
        NotificationPriority priority = NotificationPriority.Normal,
        string? relatedEntityType = null,
        string? relatedEntityId = null,
        string? category = null)
    {
        var userId = await _context.Users
            .AsNoTracking()
            .Where(u => u.EmployeeId == employeeId)
            .Select(u => u.Id)
            .FirstOrDefaultAsync();

        if (!string.IsNullOrEmpty(userId))
        {
            await CreateForUserAsync(
                userId, title, message, type, link,
                priority, relatedEntityType, relatedEntityId, category);
        }
    }

    public async Task CreateForRolesAsync(
        IEnumerable<string> roles,
        string title,
        string message,
        string type = "General",
        string? link = null,
        NotificationPriority priority = NotificationPriority.Normal,
        string? relatedEntityType = null,
        string? relatedEntityId = null,
        string? category = null)
    {
        var userIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            var users = await _userManager.GetUsersInRoleAsync(role);
            foreach (var user in users)
            {
                userIds.Add(user.Id);
            }
        }

        if (userIds.Count == 0)
            return;

        var resolvedCategory = NotificationCategories.Normalize(category ?? type);
        var isMandatory = NotificationCategories.MandatoryInApp.Contains(resolvedCategory);

        HashSet<string> disabledUsers = [];
        if (!isMandatory)
        {
            disabledUsers = (await _context.NotificationPreferences
                .AsNoTracking()
                .Where(p =>
                    userIds.Contains(p.UserId) &&
                    p.Category == resolvedCategory &&
                    !p.InAppEnabled)
                .Select(p => p.UserId)
                .ToListAsync()).ToHashSet(StringComparer.Ordinal);
        }

        var now = DateTime.UtcNow;
        var notifications = userIds
            .Where(id => !disabledUsers.Contains(id))
            .Select(userId => BuildNotification(
                userId, title, message, type, resolvedCategory, priority,
                relatedEntityType, relatedEntityId, link, null, now))
            .ToList();

        if (notifications.Count == 0)
            return;

        await _context.Notifications.AddRangeAsync(notifications);
        await _context.SaveChangesAsync();

        foreach (var notification in notifications)
        {
            await PublishNotificationWithCountAsync(notification);
        }
    }

    public async Task PublishDashboardEventAsync(
        IEnumerable<string> roles,
        string scope,
        string entity,
        string action)
    {
        var payload = new DashboardEventDto(scope, entity, action, DateTime.UtcNow);
        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await DeliverImmediateSafeAsync(EventDashboardUpdated, "Role", role, payload);
        }
    }

    public async Task PublishActivityEventAsync(
        IEnumerable<string> roles,
        string category,
        string action,
        string entityName,
        string description,
        string? actorName = null)
    {
        var payload = new
        {
            category,
            action,
            entityName,
            description,
            actorName,
            createdAt = DateTimeOffset.UtcNow
        };

        foreach (var role in roles.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            await DeliverImmediateSafeAsync(EventActivityUpdated, "Role", role, payload);
        }
    }

    public async Task NotifyUnreadCountChangedAsync(string userId)
    {
        var unreadCount = await _context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        await DeliverImmediateSafeAsync(EventUnreadCountUpdated, "User", userId, new { unreadCount });
    }

    private async Task<bool> IsInAppEnabledAsync(string userId, string category)
    {
        var pref = await _context.NotificationPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.Category == category);

        return pref == null || pref.InAppEnabled;
    }

    private async Task DeliverWithOutboxAsync(
        string eventType,
        string targetType,
        string targetValue,
        object payload)
    {
        var outbox = new NotificationOutboxMessage
        {
            EventType = eventType,
            TargetType = targetType,
            TargetValue = targetValue,
            PayloadJson = JsonSerializer.Serialize(payload),
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await _dispatcher.DispatchAsync(eventType, targetType, targetValue, payload);
            outbox.ProcessedAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            outbox.Attempts = 1;
            outbox.LastError = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
            _logger.LogWarning(ex, "Immediate SignalR dispatch failed; queued in outbox for retry.");
        }

        try
        {
            _context.NotificationOutboxMessages.Add(outbox);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to persist notification outbox message.");
        }
    }

    private async Task DeliverImmediateSafeAsync(
        string eventType,
        string targetType,
        string targetValue,
        object payload)
    {
        try
        {
            await _dispatcher.DispatchAsync(eventType, targetType, targetValue, payload);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "SignalR event {EventType} failed for {TargetType}:{TargetValue}.", eventType, targetType, targetValue);
        }
    }

    private static Notification BuildNotification(
        string userId,
        string title,
        string message,
        string type,
        string category,
        NotificationPriority priority,
        string? relatedEntityType,
        string? relatedEntityId,
        string? link,
        DateTime? expiresAt,
        DateTime createdAt) =>
        new()
        {
            UserId = userId,
            Title = Limit(title, 150),
            Message = Limit(message, 500),
            Type = Limit(type, 50),
            Category = category,
            Priority = priority,
            RelatedEntityType = relatedEntityType == null ? null : Limit(relatedEntityType, 80),
            RelatedEntityId = relatedEntityId == null ? null : Limit(relatedEntityId, 100),
            Link = link == null ? null : Limit(link, 250),
            IsRead = false,
            CreatedAt = createdAt,
            ExpiresAt = expiresAt
        };

    private async Task PublishNotificationWithCountAsync(Notification notification)
    {
        var unreadCount = await _context.Notifications
            .CountAsync(n => n.UserId == notification.UserId && !n.IsRead);

        await DeliverWithOutboxAsync(EventReceiveNotification, "User", notification.UserId, ToDto(notification));
        await DeliverImmediateSafeAsync(EventUnreadCountUpdated, "User", notification.UserId, new { unreadCount });
    }

    private static string Limit(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
