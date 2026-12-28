using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class ShiftTemplate
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public TimeSpan StartTime { get; set; }

    [Required]
    public TimeSpan EndTime { get; set; }

    [Range(0, 720)]
    public int BreakDurationMinutes { get; set; }

    public bool IsOvernight { get; set; }

    public bool IsActive { get; set; } = true;

    public int? DepartmentId { get; set; }

    public Department? Department { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ShiftAssignment> Assignments { get; set; } = new List<ShiftAssignment>();

    public ICollection<StaffingRequirement> StaffingRequirements { get; set; } = new List<StaffingRequirement>();
}
