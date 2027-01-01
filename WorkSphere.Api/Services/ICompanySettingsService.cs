using Microsoft.AspNetCore.Http;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface ICompanySettingsService
{
    Task<CompanySettings?> GetEntityAsync(CancellationToken cancellationToken);
    Task<CompanySettingsResponse> GetOrDefaultAsync(CancellationToken cancellationToken);
    Task<CompanySettingsResponse> UpdateAsync(
        CompanySettingsUpdateDto dto,
        CancellationToken cancellationToken);
    Task<CompanySettingsResponse> UploadLogoAsync(
        IFormFile file,
        CancellationToken cancellationToken);
    Task<CompanySettingsResponse> RemoveLogoAsync(CancellationToken cancellationToken);
    Task<(Stream Stream, string ContentType, string FileName)?> GetLogoAsync(CancellationToken cancellationToken);
}
