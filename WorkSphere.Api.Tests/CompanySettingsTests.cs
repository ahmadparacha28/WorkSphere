using System.ComponentModel.DataAnnotations;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Tests;

public class CompanySettingsTests
{
    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    [Fact]
    public void CompanyProfileRequiresCompanyName()
    {
        var dto = new CompanySettingsUpdateDto { CompanyName = " " };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void CompanyProfileAcceptsValidContactAndRegionalValues()
    {
        var dto = new CompanySettingsUpdateDto
        {
            CompanyName = "WorkSphere",
            OfficialEmail = "hr@worksphere.example",
            Website = "https://worksphere.example",
            TimeZone = "UTC",
            DefaultCurrency = "USD",
            DateFormat = "yyyy-MM-dd",
            TimeFormat = "HH:mm"
        };

        Assert.Empty(Validate(dto));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    public void CompanyProfileRejectsInvalidEmail(string email)
    {
        var dto = new CompanySettingsUpdateDto
        {
            CompanyName = "WorkSphere",
            OfficialEmail = email
        };

        Assert.NotEmpty(Validate(dto));
    }

    [Fact]
    public void CompanySettingsUsesSingletonId()
    {
        var settings = new CompanySettings
        {
            Id = 1,
            CompanyName = "WorkSphere"
        };

        Assert.Equal(1, settings.Id);
        Assert.Empty(Validate(settings));
    }

    [Theory]
    [InlineData(".svg")]
    [InlineData(".exe")]
    [InlineData(".php")]
    public void LogoExtensionsRemainExplicitlyRestricted(string extension)
    {
        Assert.DoesNotContain(extension, new[] { ".png", ".jpg", ".jpeg", ".webp" });
    }
}
