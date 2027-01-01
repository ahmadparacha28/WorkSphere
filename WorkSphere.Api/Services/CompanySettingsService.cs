using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class CompanySettingsService : ICompanySettingsService
{
    private const int SingletonId = 1;
    private readonly AppDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp" };

    public CompanySettingsService(
        AppDbContext context,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _environment = environment;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<CompanySettings?> GetEntityAsync(CancellationToken cancellationToken)
    {
        return _context.CompanySettings
            .AsNoTracking()
            .FirstOrDefaultAsync(settings => settings.Id == SingletonId, cancellationToken);
    }

    public async Task<CompanySettingsResponse> GetOrDefaultAsync(CancellationToken cancellationToken)
    {
        var settings = await GetEntityAsync(cancellationToken);
        return settings == null
            ? new CompanySettingsResponse(
                SingletonId,
                "WorkSphere",
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                null,
                "UTC",
                "USD",
                "yyyy-MM-dd",
                "HH:mm",
                null,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow)
            : ToResponse(settings);
    }

    public async Task<CompanySettingsResponse> UpdateAsync(
        CompanySettingsUpdateDto dto,
        CancellationToken cancellationToken)
    {
        Validate(dto);

        var settings = await _context.CompanySettings
            .FirstOrDefaultAsync(item => item.Id == SingletonId, cancellationToken);
        var isCreate = settings == null;

        if (settings == null)
        {
            settings = new CompanySettings
            {
                Id = SingletonId,
                CompanyName = dto.CompanyName.Trim(),
                CreatedAt = DateTimeOffset.UtcNow
            };
            _context.CompanySettings.Add(settings);
        }
        else
        {
            settings.CompanyName = dto.CompanyName.Trim();
        }

        ApplyOptional(settings, dto);
        settings.UpdatedAt = DateTimeOffset.UtcNow;
        settings.UpdatedByUserId = CurrentUserId();

        await _context.SaveChangesAsync(cancellationToken);
        return ToResponse(settings);
    }

    public async Task<CompanySettingsResponse> UploadLogoAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            throw new CompanyLogoException("A logo file is required.");

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new CompanyLogoException("Only PNG, JPG, JPEG, and WebP logo files are allowed.");

        var maxSizeMb = _configuration.GetValue<int>("FileUpload:CompanyLogoMaxFileSizeMB", 2);
        if (maxSizeMb <= 0) maxSizeMb = 2;
        var maxSize = (long)maxSizeMb * 1024 * 1024;
        if (file.Length > maxSize)
            throw new CompanyLogoException($"Logo file size cannot exceed {maxSizeMb} MB.");

        var allowedMimeTypes = extension switch
        {
            ".png" => new[] { "image/png" },
            ".jpg" or ".jpeg" => new[] { "image/jpeg", "image/pjpeg" },
            ".webp" => new[] { "image/webp" },
            _ => Array.Empty<string>()
        };

        if (!allowedMimeTypes.Contains(file.ContentType, StringComparer.OrdinalIgnoreCase))
            throw new CompanyLogoException("The uploaded logo MIME type does not match the file extension.");

        if (!await HasValidImageSignature(file, extension))
            throw new CompanyLogoException("The uploaded file content does not match a supported image format.");

        var settings = await _context.CompanySettings
            .FirstOrDefaultAsync(item => item.Id == SingletonId, cancellationToken);
        if (settings == null)
            throw new CompanyLogoException("Create the company profile before uploading a logo.");

        var folder = _configuration["FileUpload:CompanyLogoFolder"] ?? "App_Data/CompanyLogos";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, folder));
        Directory.CreateDirectory(storageRoot);

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var savedFilePath = Path.Combine(storageRoot, storedFileName);
        await using (var stream = new FileStream(savedFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        var previousFileName = settings.LogoFileName;
        var replaced = !string.IsNullOrWhiteSpace(previousFileName);
        settings.LogoFileName = storedFileName;
        settings.UpdatedAt = DateTimeOffset.UtcNow;
        settings.UpdatedByUserId = CurrentUserId();

        _context.AuditLogs.Add(CreateLogoAudit(replaced ? "LogoReplaced" : "LogoUploaded",
            replaced ? "Company logo replaced." : "Company logo uploaded."));

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (File.Exists(savedFilePath))
                File.Delete(savedFilePath);
            throw;
        }

        DeleteLogoFile(previousFileName);
        return ToResponse(settings);
    }

    public async Task<CompanySettingsResponse> RemoveLogoAsync(CancellationToken cancellationToken)
    {
        var settings = await _context.CompanySettings
            .FirstOrDefaultAsync(item => item.Id == SingletonId, cancellationToken);
        if (settings == null)
            throw new CompanyLogoException("The company profile does not exist.");

        var previousFileName = settings.LogoFileName;
        if (string.IsNullOrWhiteSpace(previousFileName))
            return ToResponse(settings);

        settings.LogoFileName = null;
        settings.UpdatedAt = DateTimeOffset.UtcNow;
        settings.UpdatedByUserId = CurrentUserId();

        _context.AuditLogs.Add(CreateLogoAudit("LogoRemoved", "Company logo removed."));
        await _context.SaveChangesAsync(cancellationToken);
        DeleteLogoFile(previousFileName);
        return ToResponse(settings);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)?> GetLogoAsync(
        CancellationToken cancellationToken)
    {
        var settings = await GetEntityAsync(cancellationToken);
        if (settings?.LogoFileName == null)
            return null;

        var safeFileName = Path.GetFileName(settings.LogoFileName);
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(safeFileName);
        var extension = Path.GetExtension(safeFileName).ToLowerInvariant();
        if (!Guid.TryParseExact(nameWithoutExtension, "N", out _) ||
            !AllowedExtensions.Contains(extension))
            return null;

        var folder = _configuration["FileUpload:CompanyLogoFolder"] ?? "App_Data/CompanyLogos";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, folder));
        var filePath = Path.Combine(storageRoot, safeFileName);
        if (!File.Exists(filePath))
            return null;

        var contentType = extension switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            _ => "application/octet-stream"
        };

        return (new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read),
            contentType,
            safeFileName);
    }

    private static void ApplyOptional(CompanySettings settings, CompanySettingsUpdateDto dto)
    {
        if (dto.Description != null) settings.Description = TrimNullable(dto.Description);
        if (dto.OfficialEmail != null) settings.OfficialEmail = TrimNullable(dto.OfficialEmail)?.ToLowerInvariant();
        if (dto.PhoneNumber != null) settings.PhoneNumber = TrimNullable(dto.PhoneNumber);
        if (dto.Website != null) settings.Website = TrimNullable(dto.Website);
        if (dto.Address != null) settings.Address = TrimNullable(dto.Address);
        if (dto.City != null) settings.City = TrimNullable(dto.City);
        if (dto.StateOrProvince != null) settings.StateOrProvince = TrimNullable(dto.StateOrProvince);
        if (dto.PostalCode != null) settings.PostalCode = TrimNullable(dto.PostalCode);
        if (dto.Country != null) settings.Country = TrimNullable(dto.Country);
        if (dto.TimeZone != null) settings.TimeZone = TrimNullable(dto.TimeZone);
        if (dto.DefaultCurrency != null) settings.DefaultCurrency = TrimNullable(dto.DefaultCurrency)?.ToUpperInvariant();
        if (dto.DateFormat != null) settings.DateFormat = TrimNullable(dto.DateFormat);
        if (dto.TimeFormat != null) settings.TimeFormat = TrimNullable(dto.TimeFormat);
    }

    private static void Validate(CompanySettingsUpdateDto dto)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(dto.CompanyName))
            errors["companyName"] = ["Company name is required."];
        if (dto.OfficialEmail != null && !IsValidEmail(dto.OfficialEmail))
            errors["officialEmail"] = ["Official email is invalid."];
        if (dto.Website != null && !IsValidWebsite(dto.Website))
            errors["website"] = ["Website must be a valid HTTP or HTTPS URL."];
        if (dto.TimeZone != null && !IsValidTimeZone(dto.TimeZone))
            errors["timeZone"] = ["Time zone identifier is invalid."];
        if (dto.DefaultCurrency != null && !IsValidCurrency(dto.DefaultCurrency))
            errors["defaultCurrency"] = ["Default currency must be a valid three-letter ISO 4217 code."];
        if (dto.DateFormat != null &&
            (dto.DateFormat.Length > 30 || string.IsNullOrWhiteSpace(dto.DateFormat)))
            errors["dateFormat"] = ["Date format is invalid."];
        if (dto.TimeFormat != null &&
            (dto.TimeFormat.Length > 30 || string.IsNullOrWhiteSpace(dto.TimeFormat)))
            errors["timeFormat"] = ["Time format is invalid."];

        if (errors.Count > 0)
            throw new CompanySettingsValidationException(errors);
    }

    private static bool IsValidEmail(string email)
    {
        return new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
            .IsValid(email.Trim());
    }

    private static bool IsValidWebsite(string website)
    {
        return Uri.TryCreate(website.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && !string.IsNullOrWhiteSpace(uri.Host);
    }

    private static bool IsValidTimeZone(string timeZone)
    {
        var value = timeZone.Trim();
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(value);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                if (TimeZoneInfo.TryConvertIanaIdToWindowsId(value, out var windowsId))
                {
                    _ = TimeZoneInfo.FindSystemTimeZoneById(windowsId);
                    return true;
                }
            }
            catch (InvalidTimeZoneException) { }

            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }

    private static bool IsValidCurrency(string currency)
    {
        var code = currency.Trim().ToUpperInvariant();
        if (code.Length != 3 || !code.All(char.IsAsciiLetter)) return false;

        foreach (var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures))
        {
            try
            {
                if (string.Equals(new RegionInfo(culture.Name).ISOCurrencySymbol, code,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch (ArgumentException) { }
        }

        return false;
    }

    private static async Task<bool> HasValidImageSignature(IFormFile file, string extension)
    {
        await using var stream = file.OpenReadStream();
        var header = new byte[12];
        var bytesRead = await stream.ReadAsync(header, 0, header.Length);

        if (extension == ".png")
            return bytesRead >= 8 && header.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        if (extension is ".jpg" or ".jpeg")
            return bytesRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
        if (extension == ".webp")
            return bytesRead >= 12 &&
                header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50;
        return false;
    }

    private AuditLog CreateLogoAudit(string action, string description)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var roles = user?.FindAll(ClaimTypes.Role).Select(claim => claim.Value).Distinct().ToArray() ?? [];
        return new AuditLog
        {
            UserId = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            UserName = user?.FindFirst(ClaimTypes.Name)?.Value ?? user?.Identity?.Name,
            UserRole = string.Join(", ", roles),
            Action = action,
            EntityName = nameof(CompanySettings),
            EntityId = SingletonId.ToString(CultureInfo.InvariantCulture),
            Description = description,
            IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = DateTimeOffset.UtcNow
        };
    }

    private void DeleteLogoFile(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;
        var safeFileName = Path.GetFileName(fileName);
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(safeFileName);
        var extension = Path.GetExtension(safeFileName).ToLowerInvariant();
        if (!Guid.TryParseExact(nameWithoutExtension, "N", out _) ||
            !AllowedExtensions.Contains(extension))
            return;

        var folder = _configuration["FileUpload:CompanyLogoFolder"] ?? "App_Data/CompanyLogos";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, folder));
        var filePath = Path.Combine(storageRoot, safeFileName);
        if (File.Exists(filePath)) File.Delete(filePath);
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

    private static CompanySettingsResponse ToResponse(CompanySettings settings)
    {
        return new CompanySettingsResponse(
            settings.Id,
            settings.CompanyName,
            settings.Description,
            settings.OfficialEmail,
            settings.PhoneNumber,
            settings.Website,
            settings.Address,
            settings.City,
            settings.StateOrProvince,
            settings.PostalCode,
            settings.Country,
            settings.TimeZone,
            settings.DefaultCurrency,
            settings.DateFormat,
            settings.TimeFormat,
            settings.LogoFileName == null ? null : "/api/settings/company/logo",
            settings.CreatedAt,
            settings.UpdatedAt);
    }
}
