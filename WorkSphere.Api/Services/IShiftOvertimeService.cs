using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IShiftOvertimeService
{
    Task<PagedResponse<OvertimeRecordResponseDto>> GetOvertimeRecordsAsync(
        int? employeeId,
        int? departmentId,
        OvertimeApprovalStatus? status,
        DateTime? fromDate,
        DateTime? toDate,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OvertimeRecordResponseDto>> GenerateCandidatesAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default);

    Task<OvertimeRecordResponseDto> ApproveOvertimeAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default);

    Task<OvertimeRecordResponseDto> RejectOvertimeAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovedOvertimePayrollSummaryDto>> GetApprovedPayrollSummaryAsync(
        int month,
        int year,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default);
}
