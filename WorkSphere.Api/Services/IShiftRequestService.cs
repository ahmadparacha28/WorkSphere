using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IShiftRequestService
{
    Task<PagedResponse<ShiftSwapRequestResponseDto>> GetSwapRequestsAsync(
        int? currentEmployeeId,
        bool isAdminOrHr,
        ShiftRequestStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto?> GetSwapRequestByIdAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto> CreateSwapRequestAsync(
        int requestedByEmployeeId,
        ShiftSwapRequestCreateDto dto,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto> RespondToSwapRequestAsync(
        int id,
        int respondingEmployeeId,
        ShiftSwapTargetResponseDto dto,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto> ApproveSwapRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto> RejectSwapRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default);

    Task<ShiftSwapRequestResponseDto> CancelSwapRequestAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default);

    Task<PagedResponse<ShiftChangeRequestResponseDto>> GetChangeRequestsAsync(
        int? currentEmployeeId,
        bool isAdminOrHr,
        ShiftRequestStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ShiftChangeRequestResponseDto> CreateChangeRequestAsync(
        int employeeId,
        ShiftChangeRequestCreateDto dto,
        CancellationToken cancellationToken = default);

    Task<ShiftChangeRequestResponseDto> ApproveChangeRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default);

    Task<ShiftChangeRequestResponseDto> RejectChangeRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default);

    Task<ShiftChangeRequestResponseDto> CancelChangeRequestAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default);
}
