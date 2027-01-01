using System.ComponentModel.DataAnnotations;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.DTOs;

public record NotificationResponseDto(
    int Id,
    string Title,
    string Message,
    string Type,
    string Category,
    string Priority,
    string? RelatedEntityType,
    string? RelatedEntityId,
    bool IsRead,
    DateTime? ReadAt,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    string? Link);

public record NotificationPreferenceItemDto(
    string Category,
    bool InAppEnabled,
    bool BrowserEnabled,
    bool IsMandatory);

public class NotificationPreferenceUpdateItemDto
{
    [Required]
    [MaxLength(40)]
    public string Category { get; set; } = string.Empty;

    public bool InAppEnabled { get; set; } = true;

    public bool BrowserEnabled { get; set; } = true;
}

public class NotificationPreferencesUpdateDto
{
    [Required]
    [MinLength(1)]
    public List<NotificationPreferenceUpdateItemDto> Preferences { get; set; } = [];
}

public class NotificationBulkReadDto
{
    [Required]
    [MinLength(1)]
    public List<int> Ids { get; set; } = [];
}

public record ActivityFeedItemDto(
    long Id,
    string? ActorName,
    string? ActorRole,
    string Action,
    string EntityName,
    string? EntityId,
    string Category,
    string Description,
    DateTimeOffset CreatedAt);

public record DashboardEventDto(
    string Scope,
    string Entity,
    string Action,
    DateTime TimestampUtc);
