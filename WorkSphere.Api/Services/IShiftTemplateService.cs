using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IShiftTemplateService
{
    Task<PagedResponse<ShiftTemplateResponseDto>> GetTemplatesAsync(
        string? search,
        int? departmentId,
        bool? isActive,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ShiftTemplateResponseDto?> GetTemplateByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ShiftTemplateResponseDto> CreateTemplateAsync(
        ShiftTemplateCreateDto dto,
        CancellationToken cancellationToken = default);

    Task<ShiftTemplateResponseDto> UpdateTemplateAsync(
        int id,
        ShiftTemplateUpdateDto dto,
        CancellationToken cancellationToken = default);

    Task<ShiftTemplateResponseDto> SetTemplateStatusAsync(
        int id,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<(bool WasDeleted, string Message)> DeleteOrDeactivateTemplateAsync(
        int id,
        CancellationToken cancellationToken = default);
}
