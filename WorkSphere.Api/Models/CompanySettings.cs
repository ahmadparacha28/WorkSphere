using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.Models;

public class CompanySettings
{
    [Key]
    public int Id { get; set; } = 1;

    [Required, MaxLength(200)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [MaxLength(260)]
    public string? LogoFileName { get; set; }

    [MaxLength(320)]
    public string? OfficialEmail { get; set; }

    [MaxLength(50)]
    public string? PhoneNumber { get; set; }

    [MaxLength(500)]
    public string? Website { get; set; }

    [MaxLength(500)]
    public string? Address { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? StateOrProvince { get; set; }

    [MaxLength(20)]
    public string? PostalCode { get; set; }

    [MaxLength(100)]
    public string? Country { get; set; }

    [MaxLength(100)]
    public string? TimeZone { get; set; }

    [MaxLength(10)]
    public string? DefaultCurrency { get; set; }

    [MaxLength(30)]
    public string? DateFormat { get; set; }

    [MaxLength(30)]
    public string? TimeFormat { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    [MaxLength(450)]
    public string? UpdatedByUserId { get; set; }

    [Timestamp]
    public byte[]? RowVersion { get; set; }
}
