using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController : ControllerBase
{
    private readonly ICompanySettingsService _companySettings;

    public SettingsController(ICompanySettingsService companySettings)
    {
        _companySettings = companySettings;
    }

    [HttpGet("company")]
    [Authorize(Roles = "Admin,HR,Finance,Employee")]
    [ProducesResponseType(typeof(CompanySettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCompany(
        CancellationToken cancellationToken)
    {
        return Ok(await _companySettings.GetOrDefaultAsync(cancellationToken));
    }

    [HttpPut("company")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(CompanySettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(object), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateCompany(
        [FromBody] CompanySettingsUpdateDto dto,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        try
        {
            var response = await _companySettings.UpdateAsync(dto, cancellationToken);
            return Ok(new { message = "Company profile saved successfully.", data = response });
        }
        catch (CompanySettingsValidationException exception)
        {
            return BadRequest(new { message = exception.Message, errors = exception.Errors });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The company profile changed while it was being edited. Refresh and try again." });
        }
    }

    [HttpPost("company/logo")]
    [Authorize(Roles = "Admin")]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 2 * 1024 * 1024)]
    [ProducesResponseType(typeof(CompanySettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadLogo(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await _companySettings.UploadLogoAsync(file, cancellationToken);
            return Ok(new { message = "Company logo uploaded successfully.", data = response });
        }
        catch (CompanyLogoException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The company profile changed while the logo was being uploaded." });
        }
    }

    [HttpDelete("company/logo")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> RemoveLogo(CancellationToken cancellationToken)
    {
        try
        {
            var response = await _companySettings.RemoveLogoAsync(cancellationToken);
            return Ok(new { message = "Company logo removed successfully.", data = response });
        }
        catch (CompanyLogoException exception)
        {
            return BadRequest(new { message = exception.Message });
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "The company profile changed while the logo was being removed." });
        }
    }

    [HttpGet("company/logo")]
    [AllowAnonymous]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> GetLogo(CancellationToken cancellationToken)
    {
        var logo = await _companySettings.GetLogoAsync(cancellationToken);
        if (logo == null)
            return NotFound(new { message = "No company logo is configured." });

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(logo.Value.Stream, logo.Value.ContentType, enableRangeProcessing: false);
    }
}
