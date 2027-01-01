using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class Notification
{
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Message { get; set; } = string.Empty;

    [MaxLength(50)]
    public string Type { get; set; } = "General";

    [MaxLength(40)]
    public string Category { get; set; } = NotificationCategories.General;

    public NotificationPriority Priority { get; set; } = NotificationPriority.Normal;

    [MaxLength(80)]
    public string? RelatedEntityType { get; set; }

    [MaxLength(100)]
    public string? RelatedEntityId { get; set; }

    public bool IsRead { get; set; } = false;

    public DateTime? ReadAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ExpiresAt { get; set; }

    [MaxLength(250)]
    public string? Link { get; set; }
}
