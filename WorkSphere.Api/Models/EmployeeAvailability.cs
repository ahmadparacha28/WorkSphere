using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class EmployeeAvailability
{
    public int Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public Employee? Employee { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public DateTime? SpecificDate { get; set; }

    public TimeSpan? AvailableFrom { get; set; }

    public TimeSpan? AvailableUntil { get; set; }

    public bool IsAvailable { get; set; } = true;

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveUntil { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
