using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class OvertimeRecord
{
    public int Id { get; set; }

    [Required]
    public int EmployeeId { get; set; }

    public Employee? Employee { get; set; }

    public int? ShiftAssignmentId { get; set; }

    public ShiftAssignment? ShiftAssignment { get; set; }

    public int? AttendanceId { get; set; }

    public Attendance? Attendance { get; set; }

    public decimal RegularHours { get; set; }

    public decimal OvertimeHours { get; set; }

    public OvertimeApprovalStatus ApprovalStatus { get; set; } = OvertimeApprovalStatus.Pending;

    public int? ApprovedByEmployeeId { get; set; }

    public Employee? ApprovedByEmployee { get; set; }

    [MaxLength(450)]
    public string? ApprovedByUserId { get; set; }

    public DateTime? ApprovedAt { get; set; }

    [MaxLength(1000)]
    public string? ReviewComments { get; set; }

    [MaxLength(500)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
