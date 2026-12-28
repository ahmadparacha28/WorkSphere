using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Tests;

public class ShiftSchedulingTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void MorningShiftCalculatesTotalAndNetHours()
    {
        var duration = ShiftSchedulingTimeHelper.CalculateTemplateDuration(
            new TimeSpan(8, 0, 0),
            new TimeSpan(16, 0, 0),
            isOvernight: false);

        Assert.Equal(8m, ShiftSchedulingTimeHelper.CalculateTotalHours(duration));
        Assert.Equal(7.5m, ShiftSchedulingTimeHelper.CalculateNetHours(duration, 30));
    }

    [Fact]
    public void OvernightShiftCrossesMidnightCorrectly()
    {
        var (start, end) = ShiftSchedulingTimeHelper.BuildShiftWindow(
            new DateTime(2026, 12, 22),
            new TimeSpan(22, 0, 0),
            new TimeSpan(6, 0, 0),
            isOvernight: true);

        Assert.Equal(new DateTime(2026, 12, 22, 22, 0, 0), start);
        Assert.Equal(new DateTime(2026, 12, 23, 6, 0, 0), end);
        Assert.Equal(7.5m, ShiftSchedulingTimeHelper.CalculateNetHours(start, end, 30));
    }

    [Fact]
    public void EveningShiftEndingAtMidnightValidatesWhenOvernight()
    {
        var dto = new ShiftTemplateCreateDto
        {
            Name = "Evening Shift",
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = TimeSpan.Zero,
            BreakDurationMinutes = 30,
            IsOvernight = true
        };

        Assert.Empty(Validate(dto));

        var duration = ShiftSchedulingTimeHelper.CalculateTemplateDuration(
            dto.StartTime, dto.EndTime, dto.IsOvernight);
        Assert.Equal(8m, ShiftSchedulingTimeHelper.CalculateTotalHours(duration));
    }

    [Fact]
    public void NonOvernightShiftRejectsEndBeforeStart()
    {
        var dto = new ShiftTemplateCreateDto
        {
            Name = "Invalid Shift",
            StartTime = new TimeSpan(16, 0, 0),
            EndTime = new TimeSpan(8, 0, 0),
            BreakDurationMinutes = 0,
            IsOvernight = false
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void BreakEqualToOrExceedingDurationIsRejected()
    {
        var dto = new ShiftTemplateCreateDto
        {
            Name = "Short Shift",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(10, 0, 0),
            BreakDurationMinutes = 60,
            IsOvernight = false
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void NegativeBreakDurationIsRejected()
    {
        var dto = new ShiftTemplateCreateDto
        {
            Name = "Negative Break",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            BreakDurationMinutes = -15,
            IsOvernight = false
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void TemplateNameIsRequired()
    {
        var dto = new ShiftTemplateCreateDto
        {
            Name = "",
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            BreakDurationMinutes = 30,
            IsOvernight = false
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void RecurrenceDailyReturnsEveryDateInRange()
    {
        var dates = ShiftAssignmentService.BuildRecurrenceDates(
            new DateTime(2026, 12, 21),
            new DateTime(2026, 12, 25),
            ShiftRecurrenceType.Daily,
            null);

        Assert.Equal(5, dates.Count);
    }

    [Fact]
    public void RecurrenceWeekdaysFiltersSelectedDays()
    {
        var dates = ShiftAssignmentService.BuildRecurrenceDates(
            new DateTime(2026, 12, 21), // Monday
            new DateTime(2026, 12, 27), // Sunday
            ShiftRecurrenceType.Weekdays,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);

        Assert.Equal(3, dates.Count);
        Assert.All(dates, d =>
            Assert.Contains(d.DayOfWeek, new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday }));
    }

    [Fact]
    public void RecurrenceWeeklyMatchesStartDayOfWeek()
    {
        var dates = ShiftAssignmentService.BuildRecurrenceDates(
            new DateTime(2026, 12, 21), // Monday
            new DateTime(2027, 1, 11),  // 4 Mondays
            ShiftRecurrenceType.Weekly,
            null);

        Assert.Equal(4, dates.Count);
        Assert.All(dates, d => Assert.Equal(DayOfWeek.Monday, d.DayOfWeek));
    }

    [Fact]
    public void AssignmentRequiresTemplateOrCustomWindow()
    {
        var dto = new ShiftAssignmentCreateDto
        {
            EmployeeId = 1,
            ShiftDate = new DateTime(2026, 12, 22)
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void AssignmentOverrideRequiresReason()
    {
        var dto = new ShiftAssignmentCreateDto
        {
            EmployeeId = 1,
            ShiftTemplateId = 1,
            ShiftDate = new DateTime(2026, 12, 22),
            AllowOverride = true,
            OverrideReason = ""
        };

        Assert.NotEmpty(Validate(dto));
    }

    private static ShiftConflictService CreateConflictService() =>
        new(null!, Options.Create(new ShiftSchedulingOptions
        {
            MinimumRestHoursBetweenShifts = 11,
            MaxWeeklyScheduledHours = 40
        }));

    [Fact]
    public void ConflictDetectsDuplicateAndOverlapAsHardBlock()
    {
        var service = CreateConflictService();
        var shiftDate = new DateTime(2026, 12, 22);
        var existing = new List<ShiftAssignment>
        {
            new()
            {
                Id = 10,
                EmployeeId = 1,
                ShiftTemplateId = 2,
                ShiftDate = shiftDate,
                ScheduledStart = shiftDate.AddHours(8),
                ScheduledEnd = shiftDate.AddHours(16),
                Status = ShiftAssignmentStatus.Scheduled
            }
        };

        var result = service.EvaluateInMemory(
            new ShiftConflictCheckRequest(1, 1, 2, shiftDate, shiftDate.AddHours(8), shiftDate.AddHours(16), 30),
            todayLocal: new DateTime(2026, 12, 21),
            existing, [], [], []);

        Assert.True(result.HasHardBlock);
        Assert.Contains(result.Conflicts, c => c.Code == "DUPLICATE_ASSIGNMENT");
        Assert.Contains(result.Conflicts, c => c.Code == "OVERLAPPING_SHIFT");
    }

    [Fact]
    public void ConflictDetectsApprovedLeaveAndOffboardingAsCriticalOverridable()
    {
        var service = CreateConflictService();
        var shiftDate = new DateTime(2026, 12, 22);
        var leaves = new List<LeaveRequest>
        {
            new()
            {
                EmployeeId = 1,
                LeaveType = "Annual Leave",
                StartDate = shiftDate,
                EndDate = shiftDate.AddDays(1),
                Status = "Approved"
            }
        };
        var offboardings = new List<EmployeeOffboarding>
        {
            new()
            {
                EmployeeId = 1,
                LastWorkingDate = shiftDate.AddDays(-1),
                Status = "Completed"
            }
        };

        var result = service.EvaluateInMemory(
            new ShiftConflictCheckRequest(1, 1, 2, shiftDate, shiftDate.AddHours(8), shiftDate.AddHours(16), 30),
            todayLocal: new DateTime(2026, 12, 21),
            [], leaves, [], offboardings);

        Assert.False(result.HasHardBlock);
        Assert.True(result.HasCritical);
        Assert.Contains(result.Conflicts, c => c.Code == "APPROVED_LEAVE");
        Assert.Contains(result.Conflicts, c => c.Code == "EMPLOYEE_OFFBOARDED");
    }

    [Fact]
    public void ConflictDetectsInsufficientRestBetweenShifts()
    {
        var service = CreateConflictService();
        var day1 = new DateTime(2026, 12, 22);
        var day2 = day1.AddDays(1);
        var existing = new List<ShiftAssignment>
        {
            new()
            {
                Id = 11,
                EmployeeId = 1,
                ShiftDate = day1,
                ScheduledStart = day1.AddHours(16),
                ScheduledEnd = day2, // ends 00:00
                Status = ShiftAssignmentStatus.Scheduled
            }
        };

        // Starts 08:00 -> only 8h rest (< 11h configured)
        var result = service.EvaluateInMemory(
            new ShiftConflictCheckRequest(1, 1, 2, day2, day2.AddHours(8), day2.AddHours(16), 0),
            todayLocal: new DateTime(2026, 12, 21),
            existing, [], [], []);

        Assert.True(result.HasCritical);
        Assert.False(result.HasHardBlock);
        Assert.Contains(result.Conflicts, c => c.Code == "INSUFFICIENT_REST");
    }

    [Fact]
    public void ConflictWarnsWhenOutsideAvailabilityAndWeeklyHoursExceeded()
    {
        var service = CreateConflictService();
        var monday = new DateTime(2026, 12, 21);
        var tuesday = monday.AddDays(1);
        var existing = Enumerable.Range(0, 4).Select(i => new ShiftAssignment
        {
            Id = 20 + i,
            EmployeeId = 1,
            ShiftDate = monday.AddDays(i + 2),
            ScheduledStart = monday.AddDays(i + 2).AddHours(8),
            ScheduledEnd = monday.AddDays(i + 2).AddHours(17),
            BreakDurationMinutes = 0,
            Status = ShiftAssignmentStatus.Scheduled
        }).ToList(); // 36h already scheduled

        var availability = new List<EmployeeAvailability>
        {
            new()
            {
                EmployeeId = 1,
                DayOfWeek = tuesday.DayOfWeek,
                IsAvailable = true,
                AvailableFrom = new TimeSpan(9, 0, 0),
                AvailableUntil = new TimeSpan(17, 0, 0),
                EffectiveFrom = monday
            }
        };

        var result = service.EvaluateInMemory(
            new ShiftConflictCheckRequest(1, 1, 3, tuesday, tuesday.AddHours(8), tuesday.AddHours(16), 0),
            todayLocal: monday,
            existing, [], availability, []);

        Assert.False(result.HasCritical);
        Assert.True(result.HasWarning);
        Assert.Contains(result.Conflicts, c => c.Code == "OUTSIDE_AVAILABILITY");
        Assert.Contains(result.Conflicts, c => c.Code == "WEEKLY_HOURS_EXCEEDED");
    }

    [Fact]
    public void RosterWindowResolvesDailyWeeklyAndMonthlyViews()
    {
        var anchor = new DateTime(2026, 12, 23); // Wednesday

        var (dView, dFrom, dTo) = ShiftRosterService.ResolveDateWindow("daily", anchor, null, null, anchor);
        Assert.Equal("daily", dView);
        Assert.Equal(anchor, dFrom);
        Assert.Equal(anchor, dTo);

        var (wView, wFrom, wTo) = ShiftRosterService.ResolveDateWindow("weekly", anchor, null, null, anchor);
        Assert.Equal("weekly", wView);
        Assert.Equal(new DateTime(2026, 12, 21), wFrom);
        Assert.Equal(new DateTime(2026, 12, 27), wTo);

        var (mView, mFrom, mTo) = ShiftRosterService.ResolveDateWindow("monthly", anchor, null, null, anchor);
        Assert.Equal("monthly", mView);
        Assert.Equal(new DateTime(2026, 12, 1), mFrom);
        Assert.Equal(new DateTime(2026, 12, 31), mTo);
    }

    [Theory]
    [InlineData(5, 3, StaffingCoverageStatus.Understaffed)]
    [InlineData(5, 5, StaffingCoverageStatus.FullyStaffed)]
    [InlineData(5, 7, StaffingCoverageStatus.Overstaffed)]
    public void CoverageStatusMatchesRequiredVsAssigned(
        int required,
        int assigned,
        StaffingCoverageStatus expected)
    {
        Assert.Equal(expected, ShiftRosterService.CalculateCoverageStatus(required, assigned));
    }

    [Fact]
    public void AvailabilityRejectsInvalidTimeAndDateRanges()
    {
        var invalidTime = new EmployeeAvailabilityDto
        {
            DayOfWeek = DayOfWeek.Monday,
            IsAvailable = true,
            AvailableFrom = new TimeSpan(17, 0, 0),
            AvailableUntil = new TimeSpan(9, 0, 0),
            EffectiveFrom = new DateTime(2026, 12, 21)
        };
        Assert.NotEmpty(Validate(invalidTime));

        var invalidDate = new EmployeeAvailabilityDto
        {
            DayOfWeek = DayOfWeek.Monday,
            IsAvailable = false,
            EffectiveFrom = new DateTime(2026, 12, 25),
            EffectiveUntil = new DateTime(2026, 12, 20)
        };
        Assert.NotEmpty(Validate(invalidDate));
    }

    [Fact]
    public void ConflictSpecificDateUnavailabilityOverridesRecurringWeekday()
    {
        var service = CreateConflictService();
        var monday = new DateTime(2026, 12, 21);
        var availabilities = new List<EmployeeAvailability>
        {
            new()
            {
                EmployeeId = 1,
                DayOfWeek = DayOfWeek.Monday,
                IsAvailable = true,
                AvailableFrom = new TimeSpan(8, 0, 0),
                AvailableUntil = new TimeSpan(17, 0, 0),
                EffectiveFrom = monday
            },
            new()
            {
                EmployeeId = 1,
                DayOfWeek = DayOfWeek.Monday,
                SpecificDate = monday,
                IsAvailable = false,
                EffectiveFrom = monday,
                EffectiveUntil = monday
            }
        };

        var result = service.EvaluateInMemory(
            new ShiftConflictCheckRequest(1, 1, 1, monday, monday.AddHours(8), monday.AddHours(16), 30),
            todayLocal: monday,
            [], [], availabilities, []);

        Assert.True(result.HasWarning);
        Assert.Contains(result.Conflicts, c => c.Code == "OUTSIDE_AVAILABILITY");
    }

    [Theory]
    [InlineData(ShiftAssignmentStatus.Scheduled, 1, true)]
    [InlineData(ShiftAssignmentStatus.Confirmed, 0, true)]
    [InlineData(ShiftAssignmentStatus.Scheduled, -1, false)]
    [InlineData(ShiftAssignmentStatus.Completed, 1, false)]
    [InlineData(ShiftAssignmentStatus.Cancelled, 1, false)]
    [InlineData(ShiftAssignmentStatus.InProgress, 1, false)]
    public void RequestEligibilityBlocksPastCompletedAndCancelledShifts(
        ShiftAssignmentStatus status,
        int dayOffset,
        bool expected)
    {
        var today = new DateTime(2026, 12, 21);
        var assignment = new ShiftAssignment
        {
            Status = status,
            ShiftDate = today.AddDays(dayOffset)
        };

        Assert.Equal(expected, ShiftRequestService.IsAssignmentEligibleForRequest(assignment, today));
    }

    [Fact]
    public void ChangeRequestRejectsInvalidScheduleWindow()
    {
        var dto = new ShiftChangeRequestCreateDto
        {
            ShiftAssignmentId = 1,
            RequestedStart = new DateTime(2026, 12, 22, 16, 0, 0),
            RequestedEnd = new DateTime(2026, 12, 22, 10, 0, 0),
            Reason = "Need later start"
        };

        Assert.NotEmpty(Validate(dto));
    }

    private static ShiftAttendanceService CreateAttendanceService() =>
        new(null!, Options.Create(new ShiftSchedulingOptions
        {
            TimeZoneId = "UTC",
            GracePeriodMinutes = 10,
            EarlyDepartureGraceMinutes = 10,
            OvertimeThresholdMinutes = 15
        }));

    [Fact]
    public void AttendanceComparisonDetectsLateEarlyAndOvertime()
    {
        var service = CreateAttendanceService();
        var day = new DateTime(2026, 12, 22);
        var employee = new Employee { Id = 1, FirstName = "Ali", LastName = "Raza" };
        var shift = new ShiftAssignment
        {
            Id = 5,
            EmployeeId = 1,
            ShiftDate = day,
            ScheduledStart = day.AddHours(8),
            ScheduledEnd = day.AddHours(16),
            BreakDurationMinutes = 30,
            IsOvernight = false
        };

        // Late by 20m, stayed late -> 08:20 to 17:20 (9h gross, 8.5h net vs 7.5h scheduled = +60m OT)
        var lateAndOt = new Attendance
        {
            Id = 100,
            EmployeeId = 1,
            Date = day,
            CheckIn = DateTime.SpecifyKind(day.AddHours(8).AddMinutes(20), DateTimeKind.Utc),
            CheckOut = DateTime.SpecifyKind(day.AddHours(17).AddMinutes(20), DateTimeKind.Utc),
            Status = "Late"
        };

        var result = service.EvaluateComparison(day, employee, shift, lateAndOt, false, day.AddHours(18));
        Assert.Equal(20, result.LateMinutes);
        Assert.Equal(60, result.OvertimeMinutes);
        Assert.Contains("Late", result.Indicators);
        Assert.Contains("Overtime", result.Indicators);

        // Early departure by 30m
        var early = new Attendance
        {
            Id = 101,
            EmployeeId = 1,
            Date = day,
            CheckIn = DateTime.SpecifyKind(day.AddHours(8), DateTimeKind.Utc),
            CheckOut = DateTime.SpecifyKind(day.AddHours(15).AddMinutes(30), DateTimeKind.Utc),
            Status = "Present"
        };
        var earlyResult = service.EvaluateComparison(day, employee, shift, early, false, day.AddHours(18));
        Assert.Equal(30, earlyResult.EarlyDepartureMinutes);
        Assert.Contains("On Time", earlyResult.Indicators);
        Assert.Contains("Early Departure", earlyResult.Indicators);
    }

    [Fact]
    public void AttendanceComparisonHandlesOvernightLeaveRestDayAndFutureShift()
    {
        var service = CreateAttendanceService();
        var day = new DateTime(2026, 12, 22);
        var nextDay = day.AddDays(1);
        var employee = new Employee { Id = 1, FirstName = "Sara", LastName = "Khan" };
        var nightShift = new ShiftAssignment
        {
            Id = 6,
            EmployeeId = 1,
            ShiftDate = day,
            ScheduledStart = day.AddHours(22),
            ScheduledEnd = nextDay.AddHours(6),
            BreakDurationMinutes = 30,
            IsOvernight = true
        };
        var attendance = new Attendance
        {
            Id = 102,
            EmployeeId = 1,
            Date = day,
            CheckIn = DateTime.SpecifyKind(day.AddHours(22), DateTimeKind.Utc),
            CheckOut = DateTime.SpecifyKind(nextDay.AddHours(6), DateTimeKind.Utc),
            Status = "Present"
        };

        var nightResult = service.EvaluateComparison(day, employee, nightShift, attendance, false, nextDay.AddHours(8));
        Assert.Equal(7.5m, nightResult.ScheduledHours);
        Assert.Equal(7.5m, nightResult.ActualHours);
        Assert.Equal(0m, nightResult.VarianceHours);
        Assert.Contains("On Time", nightResult.Indicators);

        Assert.Equal("Leave", service.EvaluateComparison(day, employee, nightShift, null, true, nextDay.AddHours(8)).AttendanceStatus);
        Assert.Equal("Rest Day", service.EvaluateComparison(day, employee, null, null, false, nextDay.AddHours(8)).AttendanceStatus);
        Assert.Equal("Scheduled", service.EvaluateComparison(day, employee, nightShift, null, false, day.AddHours(23)).AttendanceStatus);
        Assert.Equal("Absent", service.EvaluateComparison(day, employee, nightShift, null, false, nextDay.AddHours(7)).AttendanceStatus);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-10, 0)]
    [InlineData(30, 0.5)]
    [InlineData(90, 1.5)]
    [InlineData(75, 1.25)]
    public void OvertimeMinutesConvertToRoundedHours(int minutes, decimal expectedHours)
    {
        Assert.Equal(expectedHours, ShiftOvertimeService.MinutesToRoundedHours(minutes));
    }

    [Fact]
    public void OvertimeRejectRequiresComments()
    {
        var dto = new OvertimeRejectDto { ReviewComments = "" };
        Assert.NotEmpty(Validate(dto));
    }

    [Theory]
    [InlineData("=SUM(A1:A2)", "\"'=SUM(A1:A2)\"")]
    [InlineData("+cmd", "\"'+cmd\"")]
    [InlineData("-1", "\"'-1\"")]
    [InlineData("@foo", "\"'@foo\"")]
    [InlineData("Morning \"Shift\"", "\"Morning \"\"Shift\"\"\"")]
    public void CsvExportEscapesFormulaInjectionAndQuotes(string input, string expected)
    {
        Assert.Equal(expected, ShiftReportService.EscapeCsv(input));
    }
}
