using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IEmployeeSchedulingService
{
    Task<MyShiftsOverviewResponseDto> GetMyShiftsAsync(
        int employeeId,
        string view,
        DateTime? anchorDate,
        DateTime? fromDate,
        DateTime? toDate,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShiftAssignmentResponseDto>> GetMyUpcomingShiftsAsync(
        int employeeId,
        int days,
        CancellationToken cancellationToken = default);

    Task<ShiftAssignmentResponseDto?> GetMyShiftByIdAsync(
        int employeeId,
        int assignmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EligibleColleagueDto>> GetEligibleColleaguesAsync(
        int currentEmployeeId,
        int? departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmployeeAvailabilityResponseDto>> GetTeamAvailabilityAsync(
        int? employeeId,
        int? departmentId,
        DayOfWeek? dayOfWeek,
        bool? isAvailable,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmployeeAvailabilityResponseDto>> GetMyAvailabilityAsync(
        int employeeId,
        CancellationToken cancellationToken = default);

    Task<EmployeeAvailabilityResponseDto> CreateAvailabilityAsync(
        int employeeId,
        EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default);

    Task<EmployeeAvailabilityResponseDto> UpdateAvailabilityAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default);

    Task DeleteAvailabilityAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default);
}
