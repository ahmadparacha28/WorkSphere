using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize]
public sealed class WorkCalendarController : ControllerBase
{
    private readonly IWorkCalendarService _calendar;

    public WorkCalendarController(IWorkCalendarService calendar)
    {
        _calendar = calendar;
    }

    [HttpGet("settings/workweek")]
    [Authorize(Roles = "Admin,HR,Finance,Employee")]
    public async Task<IActionResult> GetWorkWeek(CancellationToken cancellationToken)
    {
        return Ok(await _calendar.GetWorkWeekAsync(cancellationToken));
    }

    [HttpPut("settings/workweek")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> UpdateWorkWeek(
        [FromBody] WorkWeekUpdateDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await _calendar.UpdateWorkWeekAsync(request, cancellationToken));
        }
        catch (WorkCalendarException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Workweek settings changed while being edited. Reload and try again." });
        }
    }

    [HttpGet("holidays")]
    [Authorize(Roles = "Admin,HR,Finance,Employee")]
    public async Task<IActionResult> GetHolidays(
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] int? departmentId,
        [FromQuery] string? holidayType,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Page must be positive and pageSize must be between 1 and 100." });
        if (year.HasValue && year.Value is < 1900 or > 9998)
            return BadRequest(new { message = "Year must be between 1900 and 9998." });
        if (month.HasValue && month.Value is < 1 or > 12)
            return BadRequest(new { message = "Month must be between 1 and 12." });
        if (search?.Length > 150)
            return BadRequest(new { message = "Search must be 150 characters or fewer." });
        if (holidayType?.Length > 30)
            return BadRequest(new { message = "Holiday type is too long." });

        var includeAllDepartments = CanViewAllDepartments;
        if (!includeAllDepartments)
        {
            var employeeId = CurrentEmployeeId;
            if (!employeeId.HasValue)
                return Forbid();
            departmentId = await _calendar.GetEmployeeDepartmentIdAsync(employeeId.Value, cancellationToken);
        }

        try
        {
            var result = await _calendar.GetHolidaysAsync(
                year,
                month,
                departmentId,
                includeAllDepartments,
                holidayType,
                search,
                page,
                pageSize,
                cancellationToken);
            return Ok(result);
        }
        catch (WorkCalendarException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpGet("holidays/calendar")]
    [Authorize(Roles = "Admin,HR,Finance,Employee")]
    public async Task<IActionResult> GetCalendar(
        [FromQuery] DateOnly? fromDate,
        [FromQuery] DateOnly? toDate,
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);
        if (!fromDate.HasValue || !toDate.HasValue)
            return BadRequest(new { message = "fromDate and toDate are required using yyyy-MM-dd format." });

        var includeAllDepartments = CanViewAllDepartments;
        if (!includeAllDepartments)
        {
            var employeeId = CurrentEmployeeId;
            if (!employeeId.HasValue)
                return Forbid();
            departmentId = await _calendar.GetEmployeeDepartmentIdAsync(employeeId.Value, cancellationToken);
        }

        try
        {
            return Ok(await _calendar.GetCalendarDaysAsync(
                fromDate.Value, toDate.Value, departmentId, includeAllDepartments, cancellationToken));
        }
        catch (WorkCalendarException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
    }

    [HttpGet("holidays/{id:int}")]
    [Authorize(Roles = "Admin,HR,Finance,Employee")]
    public async Task<IActionResult> GetHoliday(int id, CancellationToken cancellationToken)
    {
        if (id < 1)
            return BadRequest(new { message = "Holiday ID must be positive." });

        var includeAllDepartments = CanViewAllDepartments;
        int? departmentId = null;
        if (!includeAllDepartments)
        {
            var employeeId = CurrentEmployeeId;
            if (!employeeId.HasValue)
                return Forbid();
            departmentId = await _calendar.GetEmployeeDepartmentIdAsync(employeeId.Value, cancellationToken);
        }

        var holiday = await _calendar.GetHolidayAsync(
            id, departmentId, includeAllDepartments, cancellationToken);
        return holiday == null ? NotFound() : Ok(holiday);
    }

    [HttpPost("holidays")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> CreateHoliday(
        [FromBody] HolidayCreateDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await _calendar.CreateHolidayAsync(
                request, CurrentUserId, cancellationToken);
            return CreatedAtAction(nameof(GetHoliday), new { id = created.Id }, created);
        }
        catch (WorkCalendarException exception)
        {
            return StatusCode(exception.StatusCode, new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The holiday calendar changed while the holiday was being created. Retry the request." });
        }
    }

    [HttpPut("holidays/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> UpdateHoliday(
        int id,
        [FromBody] HolidayUpdateDto request,
        CancellationToken cancellationToken)
    {
        if (id < 1)
            return BadRequest(new { message = "Holiday ID must be positive." });
        try
        {
            return Ok(await _calendar.UpdateHolidayAsync(
                id, request, CurrentUserId, cancellationToken));
        }
        catch (WorkCalendarException exception)
        {
            return StatusCode(exception.StatusCode, new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The holiday changed while being edited. Reload and try again." });
        }
    }

    [HttpDelete("holidays/{id:int}")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> DeleteHoliday(int id, CancellationToken cancellationToken)
    {
        if (id < 1)
            return BadRequest(new { message = "Holiday ID must be positive." });
        try
        {
            await _calendar.DeleteHolidayAsync(id, cancellationToken);
            return NoContent();
        }
        catch (WorkCalendarException exception)
        {
            return StatusCode(exception.StatusCode, new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The holiday changed while being deleted. Reload and try again." });
        }
    }

    private bool CanManage => User.IsInRole("Admin") || User.IsInRole("HR");
    private bool CanViewAllDepartments =>
        CanManage || User.IsInRole("Finance");

    private int? CurrentEmployeeId =>
        int.TryParse(User.FindFirst("EmployeeId")?.Value, out var employeeId)
            ? employeeId
            : null;

    private string? CurrentUserId =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
}
