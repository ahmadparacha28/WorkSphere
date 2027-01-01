using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class NotificationPreference
{
    public int Id { get; set; }

    [Required]
    [MaxLength(450)]
    public string UserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Category { get; set; } = NotificationCategories.General;

    public bool InAppEnabled { get; set; } = true;

    public bool BrowserEnabled { get; set; } = true;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
