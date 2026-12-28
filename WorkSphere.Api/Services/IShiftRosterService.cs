using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IShiftRosterService
{
    Task<ShiftRosterResponseDto> GetRosterAsync(
        string view,
        DateTime? anchorDate,
        DateTime? fromDate,
        DateTime? toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        string? search,
        bool includeCancelled,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffingRequirementResponseDto>> GetStaffingRequirementsAsync(
        int? departmentId,
        int? shiftTemplateId,
        bool? isActive,
        CancellationToken cancellationToken = default);

    Task<StaffingRequirementResponseDto> CreateStaffingRequirementAsync(
        StaffingRequirementDto dto,
        CancellationToken cancellationToken = default);

    Task<StaffingRequirementResponseDto> UpdateStaffingRequirementAsync(
        int id,
        StaffingRequirementDto dto,
        CancellationToken cancellationToken = default);

    Task DeactivateStaffingRequirementAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StaffingCoverageItemDto>> GetStaffingCoverageAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default);
}
