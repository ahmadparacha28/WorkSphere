using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IShiftReportService
{
    Task<ShiftSummaryReportDto> GetSummaryReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default);

    Task<ShiftCoverageReportDto> GetCoverageReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default);

    Task<ShiftAttendanceReportDto> GetAttendanceReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken = default);

    Task<ShiftOvertimeReportDto> GetOvertimeReportAsync(
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        OvertimeApprovalStatus? status,
        CancellationToken cancellationToken = default);

    Task<(byte[] Content, string FileName)> ExportReportCsvAsync(
        string reportType,
        DateTime fromDate,
        DateTime toDate,
        int? departmentId,
        int? employeeId,
        int? shiftTemplateId,
        CancellationToken cancellationToken = default);
}
