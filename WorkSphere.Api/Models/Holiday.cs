using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public sealed class Holiday
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    public DateOnly HolidayDate { get; set; }

    [Required, MaxLength(30)]
    public string HolidayType { get; set; } = string.Empty;

    public bool IsHalfDay { get; set; }
    public bool IsRecurring { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(450)]
    public string? CreatedByUserId { get; set; }

    [MaxLength(450)]
    public string? UpdatedByUserId { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
