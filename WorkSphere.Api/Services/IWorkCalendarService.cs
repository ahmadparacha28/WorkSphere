using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IWorkCalendarService
{
    Task<WorkWeekResponseDto> GetWorkWeekAsync(CancellationToken cancellationToken);
    Task<WorkWeekResponseDto> UpdateWorkWeekAsync(WorkWeekUpdateDto request, CancellationToken cancellationToken);
    Task<HolidayPageResponseDto> GetHolidaysAsync(
        int? year,
        int? month,
        int? departmentId,
        bool includeAllDepartments,
        string? holidayType,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken);
    Task<HolidayResponseDto?> GetHolidayAsync(
        int id,
        int? departmentId,
        bool includeAllDepartments,
        CancellationToken cancellationToken);
    Task<HolidayResponseDto> CreateHolidayAsync(HolidayCreateDto request, string? userId, CancellationToken cancellationToken);
    Task<HolidayResponseDto> UpdateHolidayAsync(int id, HolidayUpdateDto request, string? userId, CancellationToken cancellationToken);
    Task DeleteHolidayAsync(int id, CancellationToken cancellationToken);
    Task<IReadOnlyList<HolidayCalendarDayDto>> GetCalendarDaysAsync(
        DateOnly startDate,
        DateOnly endDate,
        int? departmentId,
        bool includeAllDepartments,
        CancellationToken cancellationToken);
    Task<int?> GetEmployeeDepartmentIdAsync(int employeeId, CancellationToken cancellationToken);
    Task<bool> IsWorkingDayAsync(DateOnly date, int? departmentId, CancellationToken cancellationToken);
    Task<decimal> CountWorkingDaysAsync(
        DateOnly startDate,
        DateOnly endDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken);
    Task<DateOnly> GetOrganizationDateAsync(DateTime utcDateTime, CancellationToken cancellationToken);
    Task<TimeZoneInfo> GetOrganizationTimeZoneAsync(CancellationToken cancellationToken);
}
