using Microsoft.AspNetCore.SignalR;
using WorkSphere.Api.Hubs;

namespace WorkSphere.Api.Services;

public interface INotificationRealtimeDispatcher
{
    Task DispatchAsync(
        string eventType,
        string targetType,
        string targetValue,
        object payload,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationRealtimeDispatcher : INotificationRealtimeDispatcher
{
    private readonly IHubContext<NotificationHub> _hubContext;

    public NotificationRealtimeDispatcher(IHubContext<NotificationHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task DispatchAsync(
        string eventType,
        string targetType,
        string targetValue,
        object payload,
        CancellationToken cancellationToken = default)
    {
        var groupName = targetType.ToLowerInvariant() switch
        {
            "user" => NotificationHub.UserGroup(targetValue),
            "role" => NotificationHub.RoleGroup(targetValue),
            "department" when int.TryParse(targetValue, out var deptId) => NotificationHub.DepartmentGroup(deptId),
            _ => throw new ArgumentException($"Unsupported notification target type: {targetType}", nameof(targetType))
        };

        return _hubContext.Clients.Group(groupName).SendAsync(eventType, payload, cancellationToken);
    }
}
