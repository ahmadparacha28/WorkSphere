using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class ShiftAssignment
{
    public int Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public Employee? Employee { get; set; }

    public int? ShiftTemplateId { get; set; }

    public ShiftTemplate? ShiftTemplate { get; set; }

    [MaxLength(100)]
    public string? ShiftTemplateName { get; set; }

    [Required]
    public int DepartmentId { get; set; }

    public Department? Department { get; set; }

    [Required]
    public DateTime ShiftDate { get; set; }

    [Required]
    public DateTime ScheduledStart { get; set; }

    [Required]
    public DateTime ScheduledEnd { get; set; }

    [Range(0, 720)]
    public int BreakDurationMinutes { get; set; }

    public bool IsOvernight { get; set; }

    public ShiftAssignmentStatus Status { get; set; } = ShiftAssignmentStatus.Scheduled;

    [MaxLength(500)]
    public string? Notes { get; set; }

    public int? AssignedByEmployeeId { get; set; }

    public Employee? AssignedByEmployee { get; set; }

    [MaxLength(450)]
    public string? AssignedByUserId { get; set; }

    [MaxLength(500)]
    public string? OverrideReason { get; set; }

    [MaxLength(2000)]
    public string? ConflictDetails { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
