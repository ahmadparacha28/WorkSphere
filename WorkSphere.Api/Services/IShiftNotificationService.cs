using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public interface IShiftNotificationService
{
    Task NotifyShiftAssignedAsync(ShiftAssignmentResponseDto assignment, CancellationToken cancellationToken = default);
    Task NotifyBulkShiftsAssignedAsync(IReadOnlyCollection<ShiftAssignmentResponseDto> assignments, CancellationToken cancellationToken = default);
    Task NotifyShiftUpdatedAsync(ShiftAssignmentResponseDto assignment, CancellationToken cancellationToken = default);
    Task NotifyShiftCancelledAsync(ShiftAssignmentResponseDto assignment, string? reason, CancellationToken cancellationToken = default);
    Task NotifySwapSubmittedAsync(ShiftSwapRequestResponseDto request, CancellationToken cancellationToken = default);
    Task NotifySwapPeerRespondedAsync(ShiftSwapRequestResponseDto request, bool accepted, CancellationToken cancellationToken = default);
    Task NotifySwapDecisionAsync(ShiftSwapRequestResponseDto request, string decision, CancellationToken cancellationToken = default);
    Task NotifyChangeSubmittedAsync(ShiftChangeRequestResponseDto request, CancellationToken cancellationToken = default);
    Task NotifyChangeDecisionAsync(ShiftChangeRequestResponseDto request, string decision, CancellationToken cancellationToken = default);
    Task NotifyOvertimeCandidatesAsync(int count, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);
    Task NotifyOvertimeDecisionAsync(OvertimeRecordResponseDto record, string decision, CancellationToken cancellationToken = default);
}
