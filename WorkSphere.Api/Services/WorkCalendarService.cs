using System.Data;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class WorkCalendarService : IWorkCalendarService
{
    private const int SingletonId = 1;
    private const int DefaultWorkingDaysMask = 31;
    private static readonly string[] HolidayTypes =
        ["Public Holiday", "Company Holiday", "Regional Holiday", "Department Holiday"];
    private static readonly DayOfWeek[] WeekOrder =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday
    ];

    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ShiftSchedulingOptions _schedulingOptions;

    public WorkCalendarService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IOptions<ShiftSchedulingOptions> schedulingOptions)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _schedulingOptions = schedulingOptions.Value;
    }

    public async Task<WorkWeekResponseDto> GetWorkWeekAsync(CancellationToken cancellationToken)
    {
        var settings = await _context.WorkWeekSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == SingletonId, cancellationToken);

        return settings == null
            ? new WorkWeekResponseDto(GetDayNames(DefaultWorkingDaysMask), DateTimeOffset.UtcNow)
            : new WorkWeekResponseDto(GetDayNames(settings.WorkingDaysMask), settings.UpdatedAt);
    }

    public async Task<WorkWeekResponseDto> UpdateWorkWeekAsync(
        WorkWeekUpdateDto request,
        CancellationToken cancellationToken)
    {
        var mask = ParseWorkingDays(request.WorkingDays);

        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var settings = await _context.WorkWeekSettings
            .FirstOrDefaultAsync(item => item.Id == SingletonId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (settings == null)
        {
            settings = new WorkWeekSettings
            {
                Id = SingletonId,
                WorkingDaysMask = mask,
                CreatedAt = now,
                UpdatedAt = now,
                UpdatedByUserId = CurrentUserId()
            };
            _context.WorkWeekSettings.Add(settings);
        }
        else
        {
            settings.WorkingDaysMask = mask;
            settings.UpdatedAt = now;
            settings.UpdatedByUserId = CurrentUserId();
        }

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new WorkWeekResponseDto(GetDayNames(mask), settings.UpdatedAt);
    }

    public async Task<HolidayPageResponseDto> GetHolidaysAsync(
        int? year,
        int? month,
        int? departmentId,
        bool includeAllDepartments,
        string? holidayType,
        string? search,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var selectedYear = year ?? DateTime.UtcNow.Year;
        var query = _context.Holidays
            .AsNoTracking()
            .Include(item => item.Department)
            .Where(item => item.IsRecurring || item.HolidayDate.Year == selectedYear);

        if (departmentId.HasValue)
            query = query.Where(item => item.DepartmentId == null || item.DepartmentId == departmentId.Value);
        else if (!includeAllDepartments)
            query = query.Where(item => item.DepartmentId == null);
        if (month.HasValue)
            query = query.Where(item => item.HolidayDate.Month == month.Value);
        if (!string.IsNullOrWhiteSpace(holidayType))
            query = query.Where(item => item.HolidayType == holidayType);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(item =>
                item.Name.Contains(term) ||
                (item.Description != null && item.Description.Contains(term)));
        }

        if (!DateTime.IsLeapYear(selectedYear))
            query = query.Where(item =>
                !item.IsRecurring ||
                item.HolidayDate.Month != 2 ||
                item.HolidayDate.Day != 29);

        var totalRecords = await query.CountAsync(cancellationToken);
        var holidays = await query
            .Include(item => item.Department)
            .OrderBy(item => item.HolidayDate.Month)
            .ThenBy(item => item.HolidayDate.Day)
            .ThenBy(item => item.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var mapped = holidays
            .Select(item => ToResponse(item, item.IsRecurring
                ? new DateOnly(selectedYear, item.HolidayDate.Month, item.HolidayDate.Day)
                : item.HolidayDate))
            .ToList();

        return new HolidayPageResponseDto(
            mapped,
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize)));
    }

    public async Task<HolidayResponseDto?> GetHolidayAsync(
        int id,
        int? departmentId,
        bool includeAllDepartments,
        CancellationToken cancellationToken)
    {
        var query = _context.Holidays
            .AsNoTracking()
            .Include(holiday => holiday.Department)
            .Where(holiday => holiday.Id == id);
        if (!includeAllDepartments)
            query = query.Where(holiday =>
                holiday.DepartmentId == null ||
                (departmentId.HasValue && holiday.DepartmentId == departmentId.Value));
        var item = await query.FirstOrDefaultAsync(cancellationToken);

        return item == null ? null : ToResponse(item);
    }

    public async Task<HolidayResponseDto> CreateHolidayAsync(
        HolidayCreateDto request,
        string? userId,
        CancellationToken cancellationToken)
    {
        ValidateHoliday(request.Name, request.Date, request.HolidayType, request.DepartmentId);
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        await ValidateDepartmentAsync(request.DepartmentId, cancellationToken);
        await EnsureNoConflictAsync(
            request.Date,
            request.IsRecurring,
            request.DepartmentId,
            null,
            cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var holiday = new Holiday
        {
            Name = request.Name.Trim(),
            Description = TrimNullable(request.Description),
            HolidayDate = request.Date,
            HolidayType = request.HolidayType.Trim(),
            IsHalfDay = request.IsHalfDay,
            IsRecurring = request.IsRecurring,
            DepartmentId = request.DepartmentId,
            CreatedAt = now,
            UpdatedAt = now,
            CreatedByUserId = userId,
            UpdatedByUserId = userId
        };

        _context.Holidays.Add(holiday);
        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _context.Entry(holiday).Reference(item => item.Department).LoadAsync(cancellationToken);
        return ToResponse(holiday);
    }

    public async Task<HolidayResponseDto> UpdateHolidayAsync(
        int id,
        HolidayUpdateDto request,
        string? userId,
        CancellationToken cancellationToken)
    {
        ValidateHoliday(request.Name, request.Date, request.HolidayType, request.DepartmentId);
        await using var transaction = await _context.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var holiday = await _context.Holidays
            .Include(item => item.Department)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (holiday == null)
            throw WorkCalendarException.NotFound("Holiday was not found.");

        await ValidateDepartmentAsync(request.DepartmentId, cancellationToken);
        await EnsureNoConflictAsync(
            request.Date,
            request.IsRecurring,
            request.DepartmentId,
            id,
            cancellationToken);

        holiday.Name = request.Name.Trim();
        holiday.Description = TrimNullable(request.Description);
        holiday.HolidayDate = request.Date;
        holiday.HolidayType = request.HolidayType.Trim();
        holiday.IsHalfDay = request.IsHalfDay;
        holiday.IsRecurring = request.IsRecurring;
        holiday.DepartmentId = request.DepartmentId;
        holiday.UpdatedAt = DateTimeOffset.UtcNow;
        holiday.UpdatedByUserId = userId;

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        await _context.Entry(holiday).Reference(item => item.Department).LoadAsync(cancellationToken);
        return ToResponse(holiday);
    }

    public async Task DeleteHolidayAsync(int id, CancellationToken cancellationToken)
    {
        var holiday = await _context.Holidays
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (holiday == null)
            throw WorkCalendarException.NotFound("Holiday was not found.");

        _context.Holidays.Remove(holiday);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<HolidayCalendarDayDto>> GetCalendarDaysAsync(
        DateOnly startDate,
        DateOnly endDate,
        int? departmentId,
        bool includeAllDepartments,
        CancellationToken cancellationToken)
    {
        ValidateDateRange(startDate, endDate);

        var start = startDate.ToDateTime(TimeOnly.MinValue);
        var end = endDate.ToDateTime(TimeOnly.MinValue);
        var crossesYear = startDate.Year != endDate.Year;
        var query = _context.Holidays
            .AsNoTracking()
            .Include(item => item.Department)
            .Where(item =>
                (item.HolidayDate >= DateOnly.FromDateTime(start) &&
                 item.HolidayDate <= DateOnly.FromDateTime(end)) ||
                (item.IsRecurring &&
                 (crossesYear
                     ? ((item.HolidayDate.Month > startDate.Month) ||
                        (item.HolidayDate.Month == startDate.Month &&
                         item.HolidayDate.Day >= startDate.Day) ||
                        (item.HolidayDate.Month < endDate.Month) ||
                        (item.HolidayDate.Month == endDate.Month &&
                         item.HolidayDate.Day <= endDate.Day))
                     : ((item.HolidayDate.Month > startDate.Month) ||
                        (item.HolidayDate.Month == startDate.Month &&
                         item.HolidayDate.Day >= startDate.Day)) &&
                       ((item.HolidayDate.Month < endDate.Month) ||
                        (item.HolidayDate.Month == endDate.Month &&
                         item.HolidayDate.Day <= endDate.Day)))));

        if (departmentId.HasValue)
        {
            query = query.Where(item =>
                item.DepartmentId == null ||
                item.DepartmentId == departmentId.Value);
        }
        else if (!includeAllDepartments)
        {
            query = query.Where(item => item.DepartmentId == null);
        }

        var holidays = await query.ToListAsync(cancellationToken);
        var week = await GetWorkingDaysMaskAsync(cancellationToken);
        var result = new List<HolidayCalendarDayDto>((endDate.DayNumber - startDate.DayNumber) + 1);

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            var dayHolidays = holidays
                .Where(item => IsOccurrenceOn(item, date))
                .Select(item => ToResponse(item, date))
                .ToList();
            var weeklyOff = !IsConfiguredWorkday(week, date.DayOfWeek);
            var hasFullDayHoliday = dayHolidays.Any(item =>
                !item.IsHalfDay &&
                (!includeAllDepartments || departmentId.HasValue || item.DepartmentId == null));
            result.Add(new HolidayCalendarDayDto(
                date,
                weeklyOff,
                !weeklyOff && !hasFullDayHoliday,
                dayHolidays));
        }

        return result;
    }

    public async Task<int?> GetEmployeeDepartmentIdAsync(
        int employeeId,
        CancellationToken cancellationToken)
    {
        return await _context.Employees
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId)
            .Select(employee => (int?)employee.DepartmentId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsWorkingDayAsync(
        DateOnly date,
        int? departmentId,
        CancellationToken cancellationToken)
    {
        var calendarDay = (await GetCalendarDaysAsync(
            date, date, departmentId, false, cancellationToken))[0];
        return calendarDay.IsWorkingDay;
    }

    public async Task<decimal> CountWorkingDaysAsync(
        DateOnly startDate,
        DateOnly endDate,
        int? departmentId,
        int? employeeId,
        CancellationToken cancellationToken)
    {
        var days = await GetCalendarDaysAsync(startDate, endDate, departmentId, false, cancellationToken);
        var scheduledShiftDates = employeeId.HasValue
            ? (await _context.ShiftAssignments
                .AsNoTracking()
                .Where(assignment =>
                    assignment.EmployeeId == employeeId.Value &&
                    assignment.Status != ShiftAssignmentStatus.Cancelled &&
                    assignment.ShiftDate >= startDate.ToDateTime(TimeOnly.MinValue) &&
                    assignment.ShiftDate < endDate.AddDays(1).ToDateTime(TimeOnly.MinValue))
                .Select(assignment => assignment.ShiftDate.Date)
                .Distinct()
                .ToListAsync(cancellationToken))
                .Select(DateOnly.FromDateTime)
                .ToHashSet()
            : [];

        return days.Sum(day =>
        {
            var isScheduled = scheduledShiftDates.Contains(day.Date);
            var hasFullDayHoliday = day.Holidays.Any(holiday => !holiday.IsHalfDay);
            return CalculateWorkingDayValue(
                day.IsWorkingDay || isScheduled,
                hasFullDayHoliday && !isScheduled,
                day.Holidays.Any(holiday => holiday.IsHalfDay) && !hasFullDayHoliday);
        });
    }

    public async Task<DateOnly> GetOrganizationDateAsync(
        DateTime utcDateTime,
        CancellationToken cancellationToken)
    {
        var timeZone = await GetOrganizationTimeZoneAsync(cancellationToken);
        var utc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, timeZone));
    }

    public async Task<TimeZoneInfo> GetOrganizationTimeZoneAsync(CancellationToken cancellationToken)
    {
        var configuredTimeZone = await _context.CompanySettings
            .AsNoTracking()
            .Where(settings => settings.Id == 1)
            .Select(settings => settings.TimeZone)
            .FirstOrDefaultAsync(cancellationToken);
        var timeZoneId = string.IsNullOrWhiteSpace(configuredTimeZone)
            ? _schedulingOptions.TimeZoneId
            : configuredTimeZone.Trim();

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            if (TimeZoneInfo.TryConvertIanaIdToWindowsId(timeZoneId, out var windowsId))
                return TimeZoneInfo.FindSystemTimeZoneById(windowsId);
            if (TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZoneId, out var ianaId))
                return TimeZoneInfo.FindSystemTimeZoneById(ianaId);
            throw new InvalidOperationException($"Configured company timezone '{timeZoneId}' is not available.");
        }
        catch (InvalidTimeZoneException exception)
        {
            throw new InvalidOperationException($"Configured company timezone '{timeZoneId}' is invalid.", exception);
        }
    }

    public static bool IsLeapYearRecurringOccurrence(DateOnly sourceDate, DateOnly occurrenceDate)
    {
        return (sourceDate.Month != 2 || sourceDate.Day != 29 || DateTime.IsLeapYear(occurrenceDate.Year)) &&
               sourceDate.Month == occurrenceDate.Month &&
               sourceDate.Day == occurrenceDate.Day;
    }

    public static bool HasHolidayConflict(
        DateOnly requestedDate,
        bool isRecurring,
        IEnumerable<(DateOnly HolidayDate, bool IsRecurring)> existingHolidays)
    {
        return existingHolidays.Any(item =>
            item.IsRecurring || isRecurring
                ? item.HolidayDate.Month == requestedDate.Month &&
                  item.HolidayDate.Day == requestedDate.Day
                : item.HolidayDate == requestedDate);
    }

    public static decimal CalculateWorkingDayValue(
        bool isConfiguredWorkday,
        bool isFullDayHoliday,
        bool isHalfDayHoliday)
    {
        if (!isConfiguredWorkday || isFullDayHoliday)
            return 0m;

        return isHalfDayHoliday ? 0.5m : 1m;
    }

    private async Task<int> GetWorkingDaysMaskAsync(CancellationToken cancellationToken)
    {
        return await _context.WorkWeekSettings
            .AsNoTracking()
            .Where(item => item.Id == SingletonId)
            .Select(item => (int?)item.WorkingDaysMask)
            .FirstOrDefaultAsync(cancellationToken) ?? DefaultWorkingDaysMask;
    }

    private async Task EnsureNoConflictAsync(
        DateOnly date,
        bool isRecurring,
        int? departmentId,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        var candidates = await _context.Holidays
            .Where(item =>
                (item.DepartmentId == departmentId ||
                 item.DepartmentId == null ||
                 departmentId == null) &&
                (!exceptId.HasValue || item.Id != exceptId.Value) &&
                (item.IsRecurring ||
                 (item.HolidayDate.Month == date.Month && item.HolidayDate.Day == date.Day) ||
                 (!isRecurring && item.HolidayDate == date)))
            .Select(item => new { item.HolidayDate, item.IsRecurring })
            .ToListAsync(cancellationToken);

        var conflict = HasHolidayConflict(
            date,
            isRecurring,
            candidates.Select(item => (item.HolidayDate, item.IsRecurring)));
        if (conflict)
            throw WorkCalendarException.Conflict(
                "Another holiday already applies to this date and department scope.");
    }

    private async Task ValidateDepartmentAsync(int? departmentId, CancellationToken cancellationToken)
    {
        if (departmentId.HasValue &&
            !await _context.Departments.AnyAsync(
                department => department.Id == departmentId.Value,
                cancellationToken))
        {
            throw new WorkCalendarException("Selected department does not exist.");
        }
    }

    private static void ValidateHoliday(
        string name,
        DateOnly date,
        string type,
        int? departmentId)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new WorkCalendarException("Holiday name is required.");
        if (date == default)
            throw new WorkCalendarException("A valid holiday date is required.");
        if (!HolidayTypes.Contains(type.Trim(), StringComparer.OrdinalIgnoreCase))
            throw new WorkCalendarException("Holiday type is invalid.");
        if (departmentId.HasValue && departmentId.Value < 1)
            throw new WorkCalendarException("Department ID must be positive.");
        if (string.Equals(type.Trim(), "Department Holiday", StringComparison.OrdinalIgnoreCase) &&
            !departmentId.HasValue)
            throw new WorkCalendarException("A department holiday must be assigned to a department.");
    }

    private static void ValidateDateRange(DateOnly startDate, DateOnly endDate)
    {
        if (endDate < startDate)
            throw new WorkCalendarException("End date cannot be before start date.");
        if (endDate.DayNumber - startDate.DayNumber > 92)
            throw new WorkCalendarException("Calendar date range cannot exceed 93 days.");
    }

    public static int ParseWorkingDays(IReadOnlyList<string> days)
    {
        if (days == null)
            throw new WorkCalendarException("Working days are required.");
        if (days.Count > WeekOrder.Length)
            throw new WorkCalendarException("A workweek cannot contain more than seven days.");

        var mask = 0;
        foreach (var value in days)
        {
            if (!Enum.TryParse<DayOfWeek>(value, true, out var day) ||
                !Enum.IsDefined(day))
            {
                throw new WorkCalendarException($"'{value}' is not a valid weekday.");
            }

            mask |= 1 << WeekIndex(day);
        }

        if (mask == 0)
            throw new WorkCalendarException("At least one working day must remain enabled.");

        return mask;
    }

    private static IReadOnlyList<string> GetDayNames(int mask)
    {
        return WeekOrder
            .Where(day => IsConfiguredWorkday(mask, day))
            .Select(day => day.ToString())
            .ToArray();
    }

    private static bool IsConfiguredWorkday(int mask, DayOfWeek day)
    {
        return (mask & (1 << WeekIndex(day))) != 0;
    }

    private static int WeekIndex(DayOfWeek day)
    {
        return ((int)day + 6) % 7;
    }

    private static bool IsOccurrenceOn(Holiday holiday, DateOnly date)
    {
        return holiday.HolidayDate == date ||
               (holiday.IsRecurring && IsLeapYearRecurringOccurrence(holiday.HolidayDate, date));
    }

    private static HolidayResponseDto ToResponse(Holiday holiday, DateOnly? occurrenceDate = null)
    {
        var responseDate = occurrenceDate ?? holiday.HolidayDate;
        return new HolidayResponseDto(
            holiday.Id,
            holiday.Name,
            holiday.Description,
            responseDate,
            holiday.HolidayType,
            holiday.IsHalfDay,
            holiday.IsRecurring,
            holiday.DepartmentId,
            holiday.Department?.Name,
            holiday.CreatedAt,
            holiday.UpdatedAt);
    }

    private string? CurrentUserId()
    {
        return _httpContextAccessor.HttpContext?.User
            .FindFirst(ClaimTypes.NameIdentifier)?.Value;
    }

    private static string? TrimNullable(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
