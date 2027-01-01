using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;

namespace WorkSphere.Api.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    private readonly AppDbContext _context;
    private readonly ILogger<NotificationHub> _logger;

    public NotificationHub(
        AppDbContext context,
        ILogger<NotificationHub> logger)
    {
        _context = context;
        _logger = logger;
    }

    public static string UserGroup(string userId) => $"user:{userId}";
    public static string RoleGroup(string role) => $"role:{role.Trim().ToLowerInvariant()}";
    public static string DepartmentGroup(int departmentId) => $"dept:{departmentId}";

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger.LogWarning("Rejected SignalR connection {ConnectionId}: missing NameIdentifier claim.", Context.ConnectionId);
            Context.Abort();
            return;
        }

        // Strictly server-authorized group membership derived from verified JWT claims
        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));

        var roles = Context.User!.FindAll(ClaimTypes.Role)
            .Select(c => c.Value)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var role in roles)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, RoleGroup(role));
        }

        var employeeIdClaim = Context.User!.FindFirst("EmployeeId")?.Value;
        if (int.TryParse(employeeIdClaim, out var employeeId) && employeeId > 0)
        {
            var deptId = await _context.Employees
                .AsNoTracking()
                .Where(e => e.Id == employeeId)
                .Select(e => (int?)e.DepartmentId)
                .FirstOrDefaultAsync();

            if (deptId.HasValue)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, DepartmentGroup(deptId.Value));
            }
        }

        _logger.LogInformation("SignalR client connected for user {UserId} ({ConnectionId}).", userId, Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (exception != null)
        {
            _logger.LogWarning(exception, "SignalR client disconnected with error for user {UserId} ({ConnectionId}).", userId, Context.ConnectionId);
        }
        else
        {
            _logger.LogInformation("SignalR client disconnected for user {UserId} ({ConnectionId}).", userId, Context.ConnectionId);
        }

        await base.OnDisconnectedAsync(exception);
    }
}
