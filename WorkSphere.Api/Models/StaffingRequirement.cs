using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class StaffingRequirement
{
    public int Id { get; set; }

    [Required]
    public int DepartmentId { get; set; }

    public Department? Department { get; set; }

    [Required]
    public int ShiftTemplateId { get; set; }

    public ShiftTemplate? ShiftTemplate { get; set; }

    [Range(1, 1000)]
    public int RequiredEmployeeCount { get; set; }

    [Required]
    public DateTime EffectiveFrom { get; set; }

    public DateTime? EffectiveUntil { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
