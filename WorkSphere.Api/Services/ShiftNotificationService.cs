using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;

namespace WorkSphere.Api.Services;

public sealed class ShiftNotificationService : IShiftNotificationService
{
    private static readonly string[] ReviewerRoles = ["Admin", "HR"];

    private readonly AppDbContext _context;
    private readonly NotificationService _notificationService;
    private readonly ILogger<ShiftNotificationService> _logger;

    public ShiftNotificationService(
        AppDbContext context,
        NotificationService notificationService,
        ILogger<ShiftNotificationService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task NotifyShiftAssignedAsync(ShiftAssignmentResponseDto a, CancellationToken cancellationToken = default)
    {
        await SafeNotifyEmployeeAsync(
            a.EmployeeId,
            "New Shift Assigned",
            $"You have been assigned {a.ShiftTemplateName ?? "a shift"} on {a.ShiftDate:yyyy-MM-dd} ({a.ScheduledStart:HH:mm}–{a.ScheduledEnd:HH:mm}).",
            "Shift",
            "/my-shifts",
            cancellationToken);

        await _notificationService.PublishDashboardEventAsync(ReviewerRoles, "shifts", "ShiftAssignment", "Assigned");
        await _notificationService.PublishActivityEventAsync(
            ReviewerRoles, "Shifts", "Created", "ShiftAssignment",
            $"Shift assigned for {a.EmployeeName} on {a.ShiftDate:yyyy-MM-dd}.");
    }

    public async Task NotifyBulkShiftsAssignedAsync(
        IReadOnlyCollection<ShiftAssignmentResponseDto> assignments,
        CancellationToken cancellationToken = default)
    {
        var byEmployee = assignments.GroupBy(a => a.EmployeeId);
        foreach (var group in byEmployee)
        {
            var ordered = group.OrderBy(x => x.ShiftDate).ToList();
            var message = ordered.Count == 1
                ? $"You have been assigned {ordered[0].ShiftTemplateName ?? "a shift"} on {ordered[0].ShiftDate:yyyy-MM-dd}."
                : $"{ordered.Count} shifts have been assigned to you ({ordered.First().ShiftDate:yyyy-MM-dd} to {ordered.Last().ShiftDate:yyyy-MM-dd}).";

            await SafeNotifyEmployeeAsync(group.Key, "Schedule Updated", message, "Shift", "/my-shifts", cancellationToken);
        }
    }

    public Task NotifyShiftUpdatedAsync(ShiftAssignmentResponseDto a, CancellationToken cancellationToken = default) =>
        SafeNotifyEmployeeAsync(
            a.EmployeeId,
            "Shift Updated",
            $"Your shift on {a.ShiftDate:yyyy-MM-dd} was updated to {a.ScheduledStart:HH:mm}–{a.ScheduledEnd:HH:mm}.",
            "Shift",
            "/my-shifts",
            cancellationToken);

    public Task NotifyShiftCancelledAsync(ShiftAssignmentResponseDto a, string? reason, CancellationToken cancellationToken = default)
    {
        var suffix = string.IsNullOrWhiteSpace(reason) ? "" : $" Reason: {reason.Trim()}";
        return SafeNotifyEmployeeAsync(
            a.EmployeeId,
            "Shift Cancelled",
            $"Your shift on {a.ShiftDate:yyyy-MM-dd} ({a.ScheduledStart:HH:mm}–{a.ScheduledEnd:HH:mm}) has been cancelled.{suffix}",
            "Shift",
            "/my-shifts",
            cancellationToken);
    }

    public async Task NotifySwapSubmittedAsync(ShiftSwapRequestResponseDto r, CancellationToken cancellationToken = default)
    {
        if (r.TargetEmployeeId.HasValue)
        {
            await SafeNotifyEmployeeAsync(
                r.TargetEmployeeId.Value,
                "Shift Swap Request",
                $"{r.RequestedByEmployeeName} requested to swap their shift on {r.OriginalShiftDate:yyyy-MM-dd} with you.",
                "ShiftSwap",
                "/my-shifts",
                cancellationToken);
        }

        await SafeNotifyRolesAsync(
            ReviewerRoles,
            "New Shift Swap Request",
            $"{r.RequestedByEmployeeName} submitted a shift swap request for {r.OriginalShiftDate:yyyy-MM-dd}.",
            "ShiftSwap",
            "/shift-scheduling",
            cancellationToken);

        await _notificationService.PublishDashboardEventAsync(ReviewerRoles, "shifts", "ShiftSwapRequest", "Created");
    }

    public async Task NotifySwapPeerRespondedAsync(ShiftSwapRequestResponseDto r, bool accepted, CancellationToken cancellationToken = default)
    {
        var actionText = accepted ? "accepted" : "declined";
        await SafeNotifyEmployeeAsync(
            r.RequestedByEmployeeId,
            $"Swap Request {char.ToUpperInvariant(actionText[0]) + actionText[1..]}",
            $"{r.TargetEmployeeName ?? "A colleague"} has {actionText} your shift swap request for {r.OriginalShiftDate:yyyy-MM-dd}.",
            "ShiftSwap",
            "/my-shifts",
            cancellationToken);

        if (accepted)
        {
            await SafeNotifyRolesAsync(
                ReviewerRoles,
                "Shift Swap Ready for Review",
                $"Shift swap request #{r.Id} ({r.OriginalShiftDate:yyyy-MM-dd}) was accepted by a colleague and is awaiting approval.",
                "ShiftSwap",
                "/shift-scheduling",
                cancellationToken);
        }
    }

    public async Task NotifySwapDecisionAsync(ShiftSwapRequestResponseDto r, string decision, CancellationToken cancellationToken = default)
    {
        var notified = new HashSet<int>();
        if (notified.Add(r.RequestedByEmployeeId))
        {
            await SafeNotifyEmployeeAsync(
                r.RequestedByEmployeeId,
                $"Shift Swap {decision}",
                $"Your shift swap request for {r.OriginalShiftDate:yyyy-MM-dd} has been {decision.ToLowerInvariant()}.",
                "ShiftSwap",
                "/my-shifts",
                cancellationToken);
        }

        if (r.TargetEmployeeId.HasValue && notified.Add(r.TargetEmployeeId.Value))
        {
            await SafeNotifyEmployeeAsync(
                r.TargetEmployeeId.Value,
                $"Shift Swap {decision}",
                $"The shift swap request for {r.OriginalShiftDate:yyyy-MM-dd} has been {decision.ToLowerInvariant()}.",
                "ShiftSwap",
                "/my-shifts",
                cancellationToken);
        }
    }

    public Task NotifyChangeSubmittedAsync(ShiftChangeRequestResponseDto r, CancellationToken cancellationToken = default) =>
        SafeNotifyRolesAsync(
            ReviewerRoles,
            "New Shift Change Request",
            $"{r.EmployeeName} requested a schedule change for shift #{r.ShiftAssignmentId}.",
            "ShiftChange",
            "/shift-scheduling",
            cancellationToken);

    public Task NotifyChangeDecisionAsync(ShiftChangeRequestResponseDto r, string decision, CancellationToken cancellationToken = default) =>
        SafeNotifyEmployeeAsync(
            r.EmployeeId,
            $"Shift Change {decision}",
            $"Your schedule change request for shift #{r.ShiftAssignmentId} has been {decision.ToLowerInvariant()}.",
            "ShiftChange",
            "/my-shifts",
            cancellationToken);

    public Task NotifyOvertimeCandidatesAsync(int count, DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default) =>
        count <= 0
            ? Task.CompletedTask
            : SafeNotifyRolesAsync(
                ReviewerRoles,
                "Overtime Awaiting Review",
                $"{count} overtime record(s) from {fromDate:yyyy-MM-dd} to {toDate:yyyy-MM-dd} are pending review.",
                "Overtime",
                "/shift-scheduling",
                cancellationToken);

    public Task NotifyOvertimeDecisionAsync(OvertimeRecordResponseDto record, string decision, CancellationToken cancellationToken = default) =>
        SafeNotifyEmployeeAsync(
            record.EmployeeId,
            $"Overtime {decision}",
            $"Your overtime record ({record.OvertimeHours:0.##}h) has been {decision.ToLowerInvariant()}.",
            "Overtime",
            "/my-shifts",
            cancellationToken);

    private async Task SafeNotifyEmployeeAsync(
        int employeeId,
        string title,
        string message,
        string type,
        string? link,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = await _context.Users
                .AsNoTracking()
                .Where(u => u.EmployeeId == employeeId)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (!string.IsNullOrEmpty(userId))
            {
                await _notificationService.CreateForUserAsync(userId, title, message, type, link);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create shift notification for employee {EmployeeId}.", employeeId);
        }
    }

    private async Task SafeNotifyRolesAsync(
        IEnumerable<string> roles,
        string title,
        string message,
        string type,
        string? link,
        CancellationToken cancellationToken)
    {
        try
        {
            await _notificationService.CreateForRolesAsync(roles, title, message, type, link);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create role-based shift notification: {Title}.", title);
        }
    }
}
