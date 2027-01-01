using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class NotificationOutboxMessage
{
    public long Id { get; set; }

    [Required]
    [MaxLength(80)]
    public string EventType { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string TargetType { get; set; } = "User"; // User | Role | Department

    [Required]
    [MaxLength(450)]
    public string TargetValue { get; set; } = string.Empty;

    [Required]
    public string PayloadJson { get; set; } = "{}";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ProcessedAt { get; set; }

    public int Attempts { get; set; }

    [MaxLength(1000)]
    public string? LastError { get; set; }
}
