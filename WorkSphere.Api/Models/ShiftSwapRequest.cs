using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class ShiftSwapRequest
{
    public int Id { get; set; }

    [Required]
    public int RequestedByEmployeeId { get; set; }

    public Employee? RequestedByEmployee { get; set; }

    public int? TargetEmployeeId { get; set; }

    public Employee? TargetEmployee { get; set; }

    [Required]
    public int OriginalShiftAssignmentId { get; set; }

    public ShiftAssignment? OriginalShiftAssignment { get; set; }

    public int? ProposedShiftAssignmentId { get; set; }

    public ShiftAssignment? ProposedShiftAssignment { get; set; }

    public DateTime RequestDate { get; set; } = DateTime.UtcNow;

    [Required]
    [MaxLength(1000)]
    public string Reason { get; set; } = string.Empty;

    public ShiftRequestStatus Status { get; set; } = ShiftRequestStatus.Pending;

    public bool? TargetAccepted { get; set; }

    public DateTime? TargetRespondedAt { get; set; }

    public int? ReviewedByEmployeeId { get; set; }

    public Employee? ReviewedByEmployee { get; set; }

    [MaxLength(450)]
    public string? ReviewedByUserId { get; set; }

    [MaxLength(1000)]
    public string? ReviewComments { get; set; }

    public DateTime? ReviewedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [Timestamp]
    public byte[] RowVersion { get; set; } = [];
}
