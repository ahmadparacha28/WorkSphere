using System.ComponentModel.DataAnnotations;

namespace WorkSphere.Api.DTOs;

/// <summary>Configured organization working days and the last update time.</summary>
public sealed record WorkWeekResponseDto(
    IReadOnlyList<string> WorkingDays,
    DateTimeOffset UpdatedAt);

/// <summary>Working-day selection submitted for the organization.</summary>
public sealed record WorkWeekUpdateDto
{
    [Required]
    public IReadOnlyList<string> WorkingDays { get; init; } = [];
}

/// <summary>Holiday details submitted when creating a calendar entry.</summary>
public sealed record HolidayCreateDto
{
    [Required, StringLength(150, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    [Required]
    public DateOnly Date { get; init; }

    [Required, StringLength(30)]
    public string HolidayType { get; init; } = string.Empty;

    public bool IsHalfDay { get; init; }
    public bool IsRecurring { get; init; }

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; init; }
}

/// <summary>Replacement holiday details for an existing calendar entry.</summary>
public sealed record HolidayUpdateDto
{
    [Required, StringLength(150, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    [Required]
    public DateOnly Date { get; init; }

    [Required, StringLength(30)]
    public string HolidayType { get; init; } = string.Empty;

    public bool IsHalfDay { get; init; }
    public bool IsRecurring { get; init; }

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; init; }
}

/// <summary>Holiday calendar entry, including its applicable department scope.</summary>
public sealed record HolidayResponseDto(
    int Id,
    string Name,
    string? Description,
    DateOnly Date,
    string HolidayType,
    bool IsHalfDay,
    bool IsRecurring,
    int? DepartmentId,
    string? DepartmentName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>Calendar status and holidays for one local calendar date.</summary>
public sealed record HolidayCalendarDayDto(
    DateOnly Date,
    bool IsWeeklyOff,
    bool IsWorkingDay,
    IReadOnlyList<HolidayResponseDto> Holidays);

/// <summary>Paginated holiday results.</summary>
public sealed record HolidayPageResponseDto(
    IReadOnlyList<HolidayResponseDto> Data,
    int CurrentPage,
    int PageSize,
    int TotalRecords,
    int TotalPages);
