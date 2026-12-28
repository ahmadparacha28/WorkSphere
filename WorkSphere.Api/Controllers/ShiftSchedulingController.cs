using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ShiftSchedulingController : ControllerBase
{
    private readonly IShiftTemplateService _templateService;
    private readonly IShiftAssignmentService _assignmentService;
    private readonly IShiftConflictService _conflictService;
    private readonly IShiftRosterService _rosterService;
    private readonly IEmployeeSchedulingService _employeeService;
    private readonly IShiftRequestService _requestService;
    private readonly IShiftAttendanceService _attendanceService;
    private readonly IShiftOvertimeService _overtimeService;
    private readonly IShiftNotificationService _notifications;
    private readonly IAuditLogService _auditLogService;
    private readonly IShiftReportService _reportService;
    private readonly ILogger<ShiftSchedulingController> _logger;

    public ShiftSchedulingController(
        IShiftTemplateService templateService,
        IShiftAssignmentService assignmentService,
        IShiftConflictService conflictService,
        IShiftRosterService rosterService,
        IEmployeeSchedulingService employeeService,
        IShiftRequestService requestService,
        IShiftAttendanceService attendanceService,
        IShiftOvertimeService overtimeService,
        IShiftNotificationService notifications,
        IAuditLogService auditLogService,
        IShiftReportService reportService,
        ILogger<ShiftSchedulingController> logger)
    {
        _templateService = templateService;
        _assignmentService = assignmentService;
        _conflictService = conflictService;
        _rosterService = rosterService;
        _employeeService = employeeService;
        _requestService = requestService;
        _attendanceService = attendanceService;
        _overtimeService = overtimeService;
        _notifications = notifications;
        _auditLogService = auditLogService;
        _reportService = reportService;
        _logger = logger;
    }

    private string? CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? User.Identity?.Name;
    private IEnumerable<string> CurrentUserRoles => User.FindAll(ClaimTypes.Role).Select(c => c.Value);
    private string? CurrentIpAddress => HttpContext.Connection.RemoteIpAddress?.ToString();

    private bool IsAdminOrHr => User.IsInRole("Admin") || User.IsInRole("HR");

    private int? CurrentEmployeeId
    {
        get
        {
            var value = User.FindFirst("EmployeeId")?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }
    }

    private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    // =========================================
    // SHIFT TEMPLATES
    // =========================================

    [HttpGet("templates")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetTemplates(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] bool? isActive,
        [FromQuery] string sort = "name",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        if (search?.Length > 100)
            return BadRequest(new { message = "Search must be 100 characters or fewer." });

        var result = await _templateService.GetTemplatesAsync(
            search, departmentId, isActive, sort, page, pageSize, cancellationToken);

        return Ok(result);
    }

    [HttpGet("templates/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetTemplateById(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Template ID must be positive." });

        var template = await _templateService.GetTemplateByIdAsync(id, cancellationToken);
        if (template == null)
            return NotFound(new { message = "Shift template not found." });

        return Ok(template);
    }

    [HttpPost("templates")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CreateTemplate(
        ShiftTemplateCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _templateService.CreateTemplateAsync(dto, cancellationToken);
            return CreatedAtAction(
                nameof(GetTemplateById),
                new { id = created.Id },
                created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while creating shift template.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while creating the shift template." });
        }
    }

    [HttpPut("templates/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> UpdateTemplate(
        int id,
        ShiftTemplateUpdateDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Template ID must be positive." });

        try
        {
            var updated = await _templateService.UpdateTemplateAsync(id, dto, cancellationToken);
            return Ok(updated);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while updating shift template {TemplateId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while updating the shift template." });
        }
    }

    [HttpPatch("templates/{id:int}/status")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> SetTemplateStatus(
        int id,
        [FromQuery] bool isActive,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Template ID must be positive." });

        try
        {
            var updated = await _templateService.SetTemplateStatusAsync(id, isActive, cancellationToken);
            if (!isActive)
            {
                await _auditLogService.RecordCustomEventAsync(
                    CurrentUserId, CurrentUserName, CurrentUserRoles,
                    "Deactivated", "ShiftTemplate", id.ToString(),
                    $"Shift template '{updated.Name}' deactivated.",
                    null, CurrentIpAddress, cancellationToken);
            }
            return Ok(new
            {
                message = isActive
                    ? "Shift template activated successfully."
                    : "Shift template deactivated successfully.",
                template = updated
            });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpDelete("templates/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> DeleteTemplate(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Template ID must be positive." });

        try
        {
            var (wasDeleted, message) = await _templateService.DeleteOrDeactivateTemplateAsync(id, cancellationToken);
            return Ok(new { deleted = wasDeleted, deactivated = !wasDeleted, message });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while deleting/deactivating shift template {TemplateId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while processing the shift template." });
        }
    }

    // =========================================
    // SHIFT ASSIGNMENTS & BULK SCHEDULING
    // =========================================

    [HttpGet("assignments")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetAssignments(
        [FromQuery] int? employeeId,
        [FromQuery] int? departmentId,
        [FromQuery] int? shiftTemplateId,
        [FromQuery] string? status,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? search,
        [FromQuery] string sort = "date",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            return BadRequest(new { message = "fromDate cannot be later than toDate." });

        ShiftAssignmentStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ShiftAssignmentStatus>(status.Trim(), true, out var s))
                return BadRequest(new { message = "Invalid shift assignment status." });
            parsedStatus = s;
        }

        var result = await _assignmentService.GetAssignmentsAsync(
            employeeId, departmentId, shiftTemplateId, parsedStatus,
            fromDate, toDate, search, sort, page, pageSize, cancellationToken);

        return Ok(result);
    }

    [HttpGet("assignments/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetAssignmentById(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Assignment ID must be positive." });

        var assignment = await _assignmentService.GetAssignmentByIdAsync(id, cancellationToken);
        if (assignment == null)
            return NotFound(new { message = "Shift assignment not found." });

        return Ok(assignment);
    }

    [HttpPost("assignments")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CreateAssignment(
        ShiftAssignmentCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _assignmentService.CreateAssignmentAsync(
                dto, CurrentEmployeeId, CurrentUserId, cancellationToken);

            await _notifications.NotifyShiftAssignedAsync(created, cancellationToken);

            return CreatedAtAction(
                nameof(GetAssignmentById),
                new { id = created.Id },
                created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while creating shift assignment.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while creating the shift assignment." });
        }
    }

    [HttpPost("assignments/bulk/preview")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> PreviewBulkAssignments(
        BulkShiftAssignmentDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var preview = await _assignmentService.PreviewBulkAssignmentsAsync(dto, cancellationToken);
            return Ok(preview);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("assignments/bulk")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CreateBulkAssignments(
        BulkShiftAssignmentDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _assignmentService.CreateBulkAssignmentsAsync(
                dto, CurrentEmployeeId, CurrentUserId, cancellationToken);

            await _auditLogService.RecordCustomEventAsync(
                CurrentUserId, CurrentUserName, CurrentUserRoles,
                "BulkAssigned", "ShiftAssignment", null,
                $"Bulk assigned {created.Count} shifts using template #{dto.ShiftTemplateId} ({dto.StartDate:yyyy-MM-dd} to {dto.EndDate:yyyy-MM-dd}).",
                null, CurrentIpAddress, cancellationToken);

            await _notifications.NotifyBulkShiftsAssignedAsync(created, cancellationToken);

            return Ok(new
            {
                message = $"{created.Count} shift assignment(s) created successfully.",
                count = created.Count,
                assignments = created
            });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while creating bulk shift assignments.");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while creating bulk shift assignments." });
        }
    }

    [HttpPut("assignments/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> UpdateAssignment(
        int id,
        ShiftAssignmentUpdateDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Assignment ID must be positive." });

        try
        {
            var updated = await _assignmentService.UpdateAssignmentAsync(
                id, dto, CurrentEmployeeId, CurrentUserId, cancellationToken);
            await _notifications.NotifyShiftUpdatedAsync(updated, cancellationToken);
            return Ok(updated);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error while updating shift assignment {AssignmentId}.", id);
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { message = "An error occurred while updating the shift assignment." });
        }
    }

    [HttpPost("assignments/{id:int}/cancel")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CancelAssignment(
        int id,
        [FromBody] ShiftAssignmentCancelDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Assignment ID must be positive." });

        try
        {
            var updated = await _assignmentService.CancelAssignmentAsync(
                id, dto?.Reason, CurrentEmployeeId, CurrentUserId, cancellationToken);

            await _notifications.NotifyShiftCancelledAsync(updated, dto?.Reason, cancellationToken);

            return Ok(new
            {
                message = "Shift assignment cancelled successfully.",
                assignment = updated
            });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpDelete("assignments/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> DeleteAssignment(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Assignment ID must be positive." });

        try
        {
            var updated = await _assignmentService.CancelAssignmentAsync(
                id, "Cancelled via delete endpoint.", CurrentEmployeeId, CurrentUserId, cancellationToken);

            return Ok(new
            {
                message = "Shift assignment cancelled to preserve schedule history.",
                assignment = updated
            });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // CONFLICT DETECTION
    // =========================================

    [HttpPost("conflicts/check")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CheckConflicts(
        [FromBody] ShiftConflictCheckRequest dto,
        CancellationToken cancellationToken = default)
    {
        if (dto.EmployeeId < 1 || dto.DepartmentId < 1)
            return BadRequest(new { message = "EmployeeId and DepartmentId must be positive." });

        if (dto.ScheduledEnd <= dto.ScheduledStart)
            return BadRequest(new { message = "ScheduledEnd must be after ScheduledStart." });

        var result = await _conflictService.CheckConflictsAsync(dto, cancellationToken);
        return Ok(result);
    }

    // =========================================
    // ROSTER & STAFFING COVERAGE
    // =========================================

    [HttpGet("roster")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetRoster(
        [FromQuery] string view = "weekly",
        [FromQuery] DateTime? anchorDate = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] int? shiftTemplateId = null,
        [FromQuery] string? search = null,
        [FromQuery] bool includeCancelled = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var roster = await _rosterService.GetRosterAsync(
                view, anchorDate, fromDate, toDate,
                departmentId, employeeId, shiftTemplateId,
                search, includeCancelled, cancellationToken);

            return Ok(roster);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("staffing-requirements")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetStaffingRequirements(
        [FromQuery] int? departmentId = null,
        [FromQuery] int? shiftTemplateId = null,
        [FromQuery] bool? isActive = null,
        CancellationToken cancellationToken = default)
    {
        var items = await _rosterService.GetStaffingRequirementsAsync(
            departmentId, shiftTemplateId, isActive, cancellationToken);
        return Ok(items);
    }

    [HttpPost("staffing-requirements")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CreateStaffingRequirement(
        [FromBody] StaffingRequirementDto dto,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _rosterService.CreateStaffingRequirementAsync(dto, cancellationToken);
            return CreatedAtAction(nameof(GetStaffingRequirements), new { id = created.Id }, created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPut("staffing-requirements/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> UpdateStaffingRequirement(
        int id,
        [FromBody] StaffingRequirementDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Staffing requirement ID must be positive." });

        try
        {
            var updated = await _rosterService.UpdateStaffingRequirementAsync(id, dto, cancellationToken);
            return Ok(updated);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpDelete("staffing-requirements/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> DeactivateStaffingRequirement(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Staffing requirement ID must be positive." });

        try
        {
            await _rosterService.DeactivateStaffingRequirementAsync(id, cancellationToken);
            return Ok(new { message = "Staffing requirement deactivated successfully." });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("coverage")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetStaffingCoverage(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? shiftTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var coverage = await _rosterService.GetStaffingCoverageAsync(
                fromDate, toDate, departmentId, shiftTemplateId, cancellationToken);
            return Ok(coverage);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // EMPLOYEE MY SHIFTS & COLLEAGUES
    // =========================================

    [HttpGet("my-shifts")]
    public async Task<IActionResult> GetMyShifts(
        [FromQuery] string view = "weekly",
        [FromQuery] DateTime? anchorDate = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        try
        {
            var result = await _employeeService.GetMyShiftsAsync(
                CurrentEmployeeId.Value, view, anchorDate, fromDate, toDate, cancellationToken);
            return Ok(result);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("my-shifts/upcoming")]
    public async Task<IActionResult> GetMyUpcomingShifts(
        [FromQuery] int days = 14,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        var shifts = await _employeeService.GetMyUpcomingShiftsAsync(
            CurrentEmployeeId.Value, days, cancellationToken);
        return Ok(shifts);
    }

    [HttpGet("my-shifts/{id:int}")]
    public async Task<IActionResult> GetMyShiftById(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        if (id < 1)
            return BadRequest(new { message = "Shift ID must be positive." });

        var shift = await _employeeService.GetMyShiftByIdAsync(
            CurrentEmployeeId.Value, id, cancellationToken);

        if (shift == null)
            return NotFound(new { message = "Shift assignment not found." });

        return Ok(shift);
    }

    [HttpGet("colleagues/eligible")]
    public async Task<IActionResult> GetEligibleColleagues(
        [FromQuery] int? departmentId = null,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        var colleagues = await _employeeService.GetEligibleColleaguesAsync(
            CurrentEmployeeId.Value, departmentId, cancellationToken);
        return Ok(colleagues);
    }

    // =========================================
    // EMPLOYEE AVAILABILITY
    // =========================================

    [HttpGet("availability")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetTeamAvailability(
        [FromQuery] int? employeeId = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] DayOfWeek? dayOfWeek = null,
        [FromQuery] bool? isAvailable = null,
        CancellationToken cancellationToken = default)
    {
        var items = await _employeeService.GetTeamAvailabilityAsync(
            employeeId, departmentId, dayOfWeek, isAvailable, cancellationToken);
        return Ok(items);
    }

    [HttpGet("availability/my")]
    public async Task<IActionResult> GetMyAvailability(
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        var items = await _employeeService.GetMyAvailabilityAsync(
            CurrentEmployeeId.Value, cancellationToken);
        return Ok(items);
    }

    [HttpPost("availability")]
    public async Task<IActionResult> CreateAvailability(
        [FromBody] EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        try
        {
            var created = await _employeeService.CreateAvailabilityAsync(
                CurrentEmployeeId.Value, dto, cancellationToken);
            return Ok(created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPut("availability/{id:int}")]
    public async Task<IActionResult> UpdateAvailability(
        int id,
        [FromBody] EmployeeAvailabilityDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Availability ID must be positive." });

        try
        {
            var updated = await _employeeService.UpdateAvailabilityAsync(
                id, CurrentEmployeeId, IsAdminOrHr, dto, cancellationToken);
            return Ok(updated);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpDelete("availability/{id:int}")]
    public async Task<IActionResult> DeleteAvailability(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Availability ID must be positive." });

        try
        {
            await _employeeService.DeleteAvailabilityAsync(
                id, CurrentEmployeeId, IsAdminOrHr, cancellationToken);
            return Ok(new { message = "Availability record deleted successfully." });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // SHIFT SWAP REQUESTS
    // =========================================

    [HttpGet("swap-requests")]
    public async Task<IActionResult> GetSwapRequests(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        ShiftRequestStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ShiftRequestStatus>(status.Trim(), true, out var s))
                return BadRequest(new { message = "Invalid request status." });
            parsedStatus = s;
        }

        try
        {
            var result = await _requestService.GetSwapRequestsAsync(
                CurrentEmployeeId, IsAdminOrHr, parsedStatus, page, pageSize, cancellationToken);
            return Ok(result);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("swap-requests/{id:int}")]
    public async Task<IActionResult> GetSwapRequestById(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var request = await _requestService.GetSwapRequestByIdAsync(
                id, CurrentEmployeeId, IsAdminOrHr, cancellationToken);
            return request == null ? NotFound(new { message = "Swap request not found." }) : Ok(request);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("swap-requests")]
    public async Task<IActionResult> CreateSwapRequest(
        [FromBody] ShiftSwapRequestCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        try
        {
            var created = await _requestService.CreateSwapRequestAsync(
                CurrentEmployeeId.Value, dto, cancellationToken);
            await _notifications.NotifySwapSubmittedAsync(created, cancellationToken);
            return CreatedAtAction(nameof(GetSwapRequestById), new { id = created.Id }, created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("swap-requests/{id:int}/respond")]
    public async Task<IActionResult> RespondToSwapRequest(
        int id,
        [FromBody] ShiftSwapTargetResponseDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.RespondToSwapRequestAsync(
                id, CurrentEmployeeId.Value, dto, cancellationToken);
            await _notifications.NotifySwapPeerRespondedAsync(updated, dto.Accepted, cancellationToken);
            return Ok(updated);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("swap-requests/{id:int}/approve")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> ApproveSwapRequest(
        int id,
        [FromBody] ShiftRequestDecisionDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.ApproveSwapRequestAsync(
                id, CurrentEmployeeId, CurrentUserId, dto?.ReviewComments, cancellationToken);
            await _notifications.NotifySwapDecisionAsync(updated, "Approved", cancellationToken);
            return Ok(new { message = "Shift swap approved and schedules updated.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("swap-requests/{id:int}/reject")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> RejectSwapRequest(
        int id,
        [FromBody] ShiftRequestRejectDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.RejectSwapRequestAsync(
                id, CurrentEmployeeId, CurrentUserId, dto.ReviewComments, cancellationToken);
            await _notifications.NotifySwapDecisionAsync(updated, "Rejected", cancellationToken);
            return Ok(new { message = "Shift swap request rejected.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("swap-requests/{id:int}/cancel")]
    public async Task<IActionResult> CancelSwapRequest(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.CancelSwapRequestAsync(
                id, CurrentEmployeeId, IsAdminOrHr, cancellationToken);
            return Ok(new { message = "Shift swap request cancelled.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // SHIFT CHANGE REQUESTS
    // =========================================

    [HttpGet("change-requests")]
    public async Task<IActionResult> GetChangeRequests(
        [FromQuery] string? status = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        ShiftRequestStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ShiftRequestStatus>(status.Trim(), true, out var s))
                return BadRequest(new { message = "Invalid request status." });
            parsedStatus = s;
        }

        try
        {
            var result = await _requestService.GetChangeRequestsAsync(
                CurrentEmployeeId, IsAdminOrHr, parsedStatus, page, pageSize, cancellationToken);
            return Ok(result);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("change-requests")]
    public async Task<IActionResult> CreateChangeRequest(
        [FromBody] ShiftChangeRequestCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        if (!CurrentEmployeeId.HasValue)
            return Forbid();

        try
        {
            var created = await _requestService.CreateChangeRequestAsync(
                CurrentEmployeeId.Value, dto, cancellationToken);
            await _notifications.NotifyChangeSubmittedAsync(created, cancellationToken);
            return Ok(created);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("change-requests/{id:int}/approve")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> ApproveChangeRequest(
        int id,
        [FromBody] ShiftRequestDecisionDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.ApproveChangeRequestAsync(
                id, CurrentEmployeeId, CurrentUserId, dto?.ReviewComments, cancellationToken);
            await _notifications.NotifyChangeDecisionAsync(updated, "Approved", cancellationToken);
            return Ok(new { message = "Shift change approved and assignment updated.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("change-requests/{id:int}/reject")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> RejectChangeRequest(
        int id,
        [FromBody] ShiftRequestRejectDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.RejectChangeRequestAsync(
                id, CurrentEmployeeId, CurrentUserId, dto.ReviewComments, cancellationToken);
            await _notifications.NotifyChangeDecisionAsync(updated, "Rejected", cancellationToken);
            return Ok(new { message = "Shift change request rejected.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("change-requests/{id:int}/cancel")]
    public async Task<IActionResult> CancelChangeRequest(
        int id,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Request ID must be positive." });

        try
        {
            var updated = await _requestService.CancelChangeRequestAsync(
                id, CurrentEmployeeId, IsAdminOrHr, cancellationToken);
            return Ok(new { message = "Shift change request cancelled.", request = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // ATTENDANCE COMPARISON
    // =========================================

    [HttpGet("attendance-comparison")]
    public async Task<IActionResult> GetAttendanceComparison(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        int? scopedEmployeeId = employeeId;
        int? scopedDepartmentId = departmentId;

        if (!IsAdminOrHr)
        {
            if (!CurrentEmployeeId.HasValue)
                return Forbid();

            scopedEmployeeId = CurrentEmployeeId.Value;
            scopedDepartmentId = null;
        }

        try
        {
            var data = await _attendanceService.GetAttendanceComparisonAsync(
                fromDate, toDate, scopedDepartmentId, scopedEmployeeId, cancellationToken);
            return Ok(data);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // OVERTIME MANAGEMENT & READ-ONLY PAYROLL SUMMARY
    // =========================================

    [HttpGet("overtime")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetOvertimeRecords(
        [FromQuery] int? employeeId = null,
        [FromQuery] int? departmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] DateTime? fromDate = null,
        [FromQuery] DateTime? toDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });

        OvertimeApprovalStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OvertimeApprovalStatus>(status.Trim(), true, out var s))
                return BadRequest(new { message = "Invalid overtime approval status." });
            parsedStatus = s;
        }

        var result = await _overtimeService.GetOvertimeRecordsAsync(
            employeeId, departmentId, parsedStatus, fromDate, toDate, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpPost("overtime/generate")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GenerateOvertimeCandidates(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var created = await _overtimeService.GenerateCandidatesAsync(
                fromDate, toDate, departmentId, employeeId, cancellationToken);
            await _notifications.NotifyOvertimeCandidatesAsync(created.Count, fromDate, toDate, cancellationToken);
            return Ok(new
            {
                message = created.Count > 0
                    ? $"{created.Count} overtime candidate(s) identified for review."
                    : "No new overtime candidates found for the selected period.",
                count = created.Count,
                records = created
            });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("overtime/{id:int}/approve")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> ApproveOvertime(
        int id,
        [FromBody] OvertimeDecisionDto? dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Overtime record ID must be positive." });

        try
        {
            var updated = await _overtimeService.ApproveOvertimeAsync(
                id, CurrentEmployeeId, CurrentUserId, dto?.ReviewComments, cancellationToken);
            await _notifications.NotifyOvertimeDecisionAsync(updated, "Approved", cancellationToken);
            return Ok(new { message = "Overtime approved successfully.", record = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpPost("overtime/{id:int}/reject")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> RejectOvertime(
        int id,
        [FromBody] OvertimeRejectDto dto,
        CancellationToken cancellationToken = default)
    {
        if (id < 1)
            return BadRequest(new { message = "Overtime record ID must be positive." });

        try
        {
            var updated = await _overtimeService.RejectOvertimeAsync(
                id, CurrentEmployeeId, CurrentUserId, dto.ReviewComments, cancellationToken);
            await _notifications.NotifyOvertimeDecisionAsync(updated, "Rejected", cancellationToken);
            return Ok(new { message = "Overtime rejected.", record = updated });
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("overtime/payroll-summary")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetApprovedOvertimePayrollSummary(
        [FromQuery] int month,
        [FromQuery] int year,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var summary = await _overtimeService.GetApprovedPayrollSummaryAsync(
                month, year, departmentId, employeeId, cancellationToken);
            return Ok(summary);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    // =========================================
    // REPORTS & CSV EXPORT
    // =========================================

    [HttpGet("reports/summary")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetSummaryReport(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] int? shiftTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var report = await _reportService.GetSummaryReportAsync(
                fromDate, toDate, departmentId, employeeId, shiftTemplateId, cancellationToken);
            return Ok(report);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("reports/coverage")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetCoverageReport(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? shiftTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var report = await _reportService.GetCoverageReportAsync(
                fromDate, toDate, departmentId, shiftTemplateId, cancellationToken);
            return Ok(report);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("reports/attendance")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetAttendanceReport(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var report = await _reportService.GetAttendanceReportAsync(
                fromDate, toDate, departmentId, employeeId, cancellationToken);
            return Ok(report);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("reports/overtime")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetOvertimeReport(
        [FromQuery] DateTime fromDate,
        [FromQuery] DateTime toDate,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] string? status = null,
        CancellationToken cancellationToken = default)
    {
        OvertimeApprovalStatus? parsedStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<OvertimeApprovalStatus>(status.Trim(), true, out var s))
                return BadRequest(new { message = "Invalid overtime approval status." });
            parsedStatus = s;
        }

        try
        {
            var report = await _reportService.GetOvertimeReportAsync(
                fromDate, toDate, departmentId, employeeId, parsedStatus, cancellationToken);
            return Ok(report);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }

    [HttpGet("reports/export/csv")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> ExportReportCsv(
        [FromQuery] string reportType = "summary",
        [FromQuery] DateTime fromDate = default,
        [FromQuery] DateTime toDate = default,
        [FromQuery] int? departmentId = null,
        [FromQuery] int? employeeId = null,
        [FromQuery] int? shiftTemplateId = null,
        CancellationToken cancellationToken = default)
    {
        if (!IsAdminOrHr && !string.Equals(reportType?.Trim(), "overtime", StringComparison.OrdinalIgnoreCase))
            return Forbid();

        if (fromDate == default || toDate == default)
            return BadRequest(new { message = "fromDate and toDate are required." });

        try
        {
            var (bytes, fileName) = await _reportService.ExportReportCsvAsync(
                reportType ?? "summary", fromDate, toDate, departmentId, employeeId, shiftTemplateId, cancellationToken);
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }
        catch (ShiftOperationException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
    }
}
