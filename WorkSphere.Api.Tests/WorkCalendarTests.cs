using WorkSphere.Api.Services;

namespace WorkSphere.Api.Tests;

public class WorkCalendarTests
{
    [Fact]
    public void WorkingDayParserMapsNamesAndRejectsAnEmptyWeek()
    {
        Assert.Equal(31, WorkCalendarService.ParseWorkingDays(
            ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"]));
        Assert.Equal(64, WorkCalendarService.ParseWorkingDays(["Sunday"]));
        Assert.Throws<WorkCalendarException>(
            () => WorkCalendarService.ParseWorkingDays([]));
        Assert.Throws<WorkCalendarException>(
            () => WorkCalendarService.ParseWorkingDays(["Funday"]));
        Assert.Throws<WorkCalendarException>(
            () => WorkCalendarService.ParseWorkingDays(
                ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday", "Monday"]));
    }

    [Fact]
    public void RecurringFebruaryTwentyNinthOccursOnlyInLeapYears()
    {
        var recurringDate = new DateOnly(2024, 2, 29);

        Assert.True(WorkCalendarService.IsLeapYearRecurringOccurrence(
            recurringDate, new DateOnly(2028, 2, 29)));
        Assert.False(WorkCalendarService.IsLeapYearRecurringOccurrence(
            recurringDate, new DateOnly(2027, 2, 28)));
    }

    [Fact]
    public void RecurringHolidayConflictsWithMatchingAnnualDate()
    {
        var existing = new[]
        {
            (new DateOnly(2024, 12, 25), true)
        };

        Assert.True(WorkCalendarService.HasHolidayConflict(
            new DateOnly(2027, 12, 25), false, existing));
        Assert.False(WorkCalendarService.HasHolidayConflict(
            new DateOnly(2027, 12, 26), false, existing));
    }

    [Theory]
    [InlineData(true, false, false, 1)]
    [InlineData(true, true, false, 0)]
    [InlineData(true, false, true, 0.5)]
    [InlineData(false, false, true, 0)]
    public void WorkingDayValueRespectsWorkweekAndHolidayDuration(
        bool configuredWorkingDay,
        bool fullDayHoliday,
        bool halfDayHoliday,
        decimal expected)
    {
        Assert.Equal(expected, WorkCalendarService.CalculateWorkingDayValue(
            configuredWorkingDay,
            fullDayHoliday,
            halfDayHoliday));
    }
}
