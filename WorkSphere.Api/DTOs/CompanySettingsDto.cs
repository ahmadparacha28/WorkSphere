using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.DTOs;

public class CompanySettingsUpdateDto
{
    [Required, MaxLength(200)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Description { get; set; }

    [EmailAddress, MaxLength(320)]
    public string? OfficialEmail { get; set; }

    [Phone, MaxLength(50)]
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
}

public sealed record CompanySettingsResponse(
    int Id,
    string CompanyName,
    string? Description,
    string? OfficialEmail,
    string? PhoneNumber,
    string? Website,
    string? Address,
    string? City,
    string? StateOrProvince,
    string? PostalCode,
    string? Country,
    string? TimeZone,
    string? DefaultCurrency,
    string? DateFormat,
    string? TimeFormat,
    string? LogoUrl,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
