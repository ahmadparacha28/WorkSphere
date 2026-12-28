using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IShiftAssignmentService
{
    Task<PagedResponse<ShiftAssignmentResponseDto>> GetAssignmentsAsync(
        int? employeeId,
        int? departmentId,
        int? shiftTemplateId,
        ShiftAssignmentStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        string? search,
        string sort,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ShiftAssignmentResponseDto?> GetAssignmentByIdAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<ShiftAssignmentResponseDto> CreateAssignmentAsync(
        ShiftAssignmentCreateDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<BulkAssignmentPreviewResponseDto> PreviewBulkAssignmentsAsync(
        BulkShiftAssignmentDto dto,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ShiftAssignmentResponseDto>> CreateBulkAssignmentsAsync(
        BulkShiftAssignmentDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<ShiftAssignmentResponseDto> UpdateAssignmentAsync(
        int id,
        ShiftAssignmentUpdateDto dto,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default);

    Task<ShiftAssignmentResponseDto> CancelAssignmentAsync(
        int id,
        string? reason,
        int? actorEmployeeId,
        string? actorUserId,
        CancellationToken cancellationToken = default);
}
