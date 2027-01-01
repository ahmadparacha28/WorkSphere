using System.ComponentModel.DataAnnotations;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Hubs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Tests;

public class RealTimeNotificationsTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Theory]
    [InlineData("leave", "Leave")]
    [InlineData("Expense", "Expenses")]
    [InlineData("ShiftSwap", "Shifts")]
    [InlineData("overtime", "Shifts")]
    [InlineData("authentication", "Security")]
    [InlineData("offboarding", "Onboarding")]
    [InlineData("unknown-type", "General")]
    [InlineData(null, "General")]
    public void CategoryNormalizationMapsLegacyAndModuleTypes(string? raw, string expected)
    {
        Assert.Equal(expected, NotificationCategories.Normalize(raw));
    }

    [Fact]
    public void SecurityCategoryIsMandatoryInApp()
    {
        Assert.Contains(NotificationCategories.Security, NotificationCategories.MandatoryInApp);
        Assert.DoesNotContain(NotificationCategories.Leave, NotificationCategories.MandatoryInApp);
    }

    [Fact]
    public void SignalRGroupNamesIsolateUsersRolesAndDepartments()
    {
        Assert.Equal("user:abc-123", NotificationHub.UserGroup("abc-123"));
        Assert.Equal("role:hr", NotificationHub.RoleGroup("HR"));
        Assert.Equal("role:admin", NotificationHub.RoleGroup(" Admin "));
        Assert.Equal("dept:5", NotificationHub.DepartmentGroup(5));
        Assert.NotEqual(NotificationHub.UserGroup("user-1"), NotificationHub.UserGroup("user-2"));
    }

    [Fact]
    public void NotificationToDtoMapsAllMetadata()
    {
        var now = DateTime.UtcNow;
        var entity = new Notification
        {
            Id = 42,
            UserId = "u1",
            Title = "Test Alert",
            Message = "Details",
            Type = "Shift",
            Category = NotificationCategories.Shifts,
            Priority = NotificationPriority.High,
            RelatedEntityType = "ShiftAssignment",
            RelatedEntityId = "99",
            IsRead = true,
            ReadAt = now,
            CreatedAt = now,
            ExpiresAt = now.AddDays(30),
            Link = "/my-shifts"
        };

        var dto = NotificationService.ToDto(entity);
        Assert.Equal(42, dto.Id);
        Assert.Equal("Shifts", dto.Category);
        Assert.Equal("High", dto.Priority);
        Assert.Equal("ShiftAssignment", dto.RelatedEntityType);
        Assert.Equal("99", dto.RelatedEntityId);
        Assert.True(dto.IsRead);
        Assert.Equal(now, dto.ReadAt);
    }

    [Fact]
    public void PreferencesAndBulkReadDtosRejectEmptyLists()
    {
        Assert.NotEmpty(Validate(new NotificationPreferencesUpdateDto { Preferences = [] }));
        Assert.NotEmpty(Validate(new NotificationBulkReadDto { Ids = [] }));
    }
}
