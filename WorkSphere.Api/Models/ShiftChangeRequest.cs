using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class ShiftChangeRequest
{
    public int Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public Employee? Employee { get; set; }

    [Required]
    public int ShiftAssignmentId { get; set; }

    public ShiftAssignment? ShiftAssignment { get; set; }

    [Required]
    public DateTime RequestedStart { get; set; }

    [Required]
    public DateTime RequestedEnd { get; set; }

    [Range(0, 720)]
    public int? RequestedBreakDurationMinutes { get; set; }

    [Required]
    [MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;

    public ShiftRequestStatus Status { get; set; } = ShiftRequestStatus.Pending;

    public int? ReviewedByEmployeeId { get; set; }

    public Employee? ReviewedByEmployee { get; set; }

    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }

    [MaxLength(1000)]
    public string? ReviewComments { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ReviewedAt { get; set; }
}
