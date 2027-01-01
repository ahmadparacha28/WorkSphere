using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public sealed class WorkWeekSettings
{
    [Key]
    public int Id { get; set; } = 1;

    [Required]
    public int WorkingDaysMask { get; set; } = 31;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(450)]
    public string? UpdatedByUserId { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
