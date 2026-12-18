
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;
using Microsoft.AspNetCore.Authorization;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly IAuditLogService _auditLogService;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        IConfiguration configuration,
        IAuditLogService auditLogService)
    {
        _userManager = userManager;
        _configuration = configuration;
        _auditLogService = auditLogService;
    }

    // POST: api/Auth/register
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var existingUser = await _userManager.FindByEmailAsync(dto.Email);

        if (existingUser != null)
            return BadRequest("Email is already registered.");

        var user = new ApplicationUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            FullName = dto.FullName
        };

        var result = await _userManager.CreateAsync(
            user, dto.Password);

        if (!result.Succeeded)
        {
            return BadRequest(result.Errors.Select(e => e.Description));
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user, "Employee");

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            return StatusCode(500,
                "Could not assign the Employee role.");
        }

        return Ok(new
        {
            Message = "Registration successful.",
            UserId = user.Id,
            user.FullName,
            user.Email,
            Role = "Employee"
        });
    }

    // POST: api/Auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        LoginDto dto,
        CancellationToken cancellationToken)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);

        if (user == null)
            return Unauthorized("Invalid email or password.");

        var passwordValid = await _userManager.CheckPasswordAsync(
            user, dto.Password);

        if (!passwordValid)
            return Unauthorized("Invalid email or password.");

        var roles = await _userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email ?? ""),
            new Claim(JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString())
        };

        if (user.EmployeeId.HasValue)
{
    claims.Add(new Claim(
        "EmployeeId",
        user.EmployeeId.Value.ToString()
    ));
}

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                _configuration["Jwt:Key"]!));

        var credentials = new SigningCredentials(
            key, SecurityAlgorithms.HmacSha256);

        var expiryMinutes = _configuration.GetValue<int>(
            "Jwt:ExpiryMinutes");

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"],
            audience: _configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: credentials
        );

        await _auditLogService.RecordAuthenticationEventAsync(
            user.Id,
            user.FullName,
            roles,
            "Login",
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return Ok(new
        {
            Message = "Login successful.",
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            Expiration = token.ValidTo,
            User = new
            {
                user.Id,
                user.FullName,
                user.Email,
                Roles = roles
            }
        });
    }

    // POST: api/Auth/logout
    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await _auditLogService.RecordAuthenticationEventAsync(
            User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            User.FindFirst(ClaimTypes.Name)?.Value ?? User.Identity?.Name,
            User.FindAll(ClaimTypes.Role).Select(claim => claim.Value),
            "Logout",
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        return Ok(new { Message = "Logout recorded successfully." });
    }
}
