using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WorkSphere.Api.Configuration;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ShiftRequestService : IShiftRequestService
{
    private readonly AppDbContext _context;
    private readonly IShiftConflictService _conflictService;
    private readonly ShiftSchedulingOptions _options;

    public ShiftRequestService(
        AppDbContext context,
        IShiftConflictService conflictService,
        IOptions<ShiftSchedulingOptions> options)
    {
        _context = context;
        _conflictService = conflictService;
        _options = options.Value;
    }

    public static bool IsAssignmentEligibleForRequest(ShiftAssignment assignment, DateTime todayLocal) =>
        (assignment.Status == ShiftAssignmentStatus.Scheduled ||
         assignment.Status == ShiftAssignmentStatus.Confirmed) &&
        assignment.ShiftDate.Date >= todayLocal.Date;

    // =========================================
    // SHIFT SWAP REQUESTS
    // =========================================

    public async Task<PagedResponse<ShiftSwapRequestResponseDto>> GetSwapRequestsAsync(
        int? currentEmployeeId,
        bool isAdminOrHr,
        ShiftRequestStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildSwapQuery();

        if (!isAdminOrHr)
        {
            if (!currentEmployeeId.HasValue)
                throw ShiftOperationException.Forbidden("Account is not linked to an employee record.");

            var empId = currentEmployeeId.Value;
            query = query.Where(r =>
                r.RequestedByEmployeeId == empId ||
                r.TargetEmployeeId == empId ||
                (r.TargetEmployeeId == null && r.Status == ShiftRequestStatus.Pending));
        }

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        var totalRecords = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<ShiftSwapRequestResponseDto>(
            items.Select(ToSwapResponse).ToList(),
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize)));
    }

    public async Task<ShiftSwapRequestResponseDto?> GetSwapRequestByIdAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default)
    {
        var request = await BuildSwapQuery()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            return null;

        if (!isAdminOrHr)
        {
            if (!currentEmployeeId.HasValue)
                throw ShiftOperationException.Forbidden("Account is not linked to an employee record.");

            var empId = currentEmployeeId.Value;
            var canView = request.RequestedByEmployeeId == empId ||
                          request.TargetEmployeeId == empId ||
                          (request.TargetEmployeeId == null && request.Status == ShiftRequestStatus.Pending);

            if (!canView)
                throw ShiftOperationException.Forbidden("You do not have permission to view this swap request.");
        }

        return ToSwapResponse(request);
    }

    public async Task<ShiftSwapRequestResponseDto> CreateSwapRequestAsync(
        int requestedByEmployeeId,
        ShiftSwapRequestCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;

        var originalShift = await _context.ShiftAssignments
            .FirstOrDefaultAsync(a => a.Id == dto.OriginalShiftAssignmentId, cancellationToken);

        if (originalShift == null)
            throw ShiftOperationException.NotFound("Original shift assignment not found.");

        if (originalShift.EmployeeId != requestedByEmployeeId)
            throw ShiftOperationException.Forbidden("You can only request swaps for your own assigned shifts.");

        if (!IsAssignmentEligibleForRequest(originalShift, todayLocal))
            throw new ShiftOperationException("Only upcoming Scheduled or Confirmed shifts can be swapped.");

        var pendingDuplicate = await _context.ShiftSwapRequests
            .AnyAsync(r =>
                r.Status == ShiftRequestStatus.Pending &&
                (r.OriginalShiftAssignmentId == originalShift.Id ||
                 r.ProposedShiftAssignmentId == originalShift.Id),
                cancellationToken);

        if (pendingDuplicate)
            throw ShiftOperationException.Conflict("A pending swap request already exists for this shift assignment.");

        if (dto.TargetEmployeeId.HasValue)
        {
            if (dto.TargetEmployeeId.Value == requestedByEmployeeId)
                throw new ShiftOperationException("You cannot request a shift swap with yourself.");

            var targetExists = await _context.Employees
                .AnyAsync(e => e.Id == dto.TargetEmployeeId.Value, cancellationToken);
            if (!targetExists)
                throw ShiftOperationException.NotFound("Target employee not found.");

            var targetOffboarded = await _context.EmployeeOffboardings
                .AnyAsync(o =>
                    o.EmployeeId == dto.TargetEmployeeId.Value &&
                    (o.Status == "Completed" || o.LastWorkingDate < originalShift.ShiftDate),
                    cancellationToken);
            if (targetOffboarded)
                throw new ShiftOperationException("Selected colleague is not eligible to receive this shift.");
        }

        if (dto.ProposedShiftAssignmentId.HasValue)
        {
            if (!dto.TargetEmployeeId.HasValue)
                throw new ShiftOperationException("TargetEmployeeId is required when proposing an exchange shift.");

            var proposedShift = await _context.ShiftAssignments
                .FirstOrDefaultAsync(a => a.Id == dto.ProposedShiftAssignmentId.Value, cancellationToken);

            if (proposedShift == null)
                throw ShiftOperationException.NotFound("Proposed shift assignment not found.");

            if (proposedShift.EmployeeId != dto.TargetEmployeeId.Value)
                throw new ShiftOperationException("Proposed shift must belong to the selected target employee.");

            if (!IsAssignmentEligibleForRequest(proposedShift, todayLocal))
                throw new ShiftOperationException("Proposed shift is not eligible for swapping.");

            var proposedPending = await _context.ShiftSwapRequests
                .AnyAsync(r =>
                    r.Status == ShiftRequestStatus.Pending &&
                    (r.OriginalShiftAssignmentId == proposedShift.Id ||
                     r.ProposedShiftAssignmentId == proposedShift.Id),
                    cancellationToken);

            if (proposedPending)
                throw ShiftOperationException.Conflict("A pending swap request already involves the proposed shift.");
        }

        var now = DateTime.UtcNow;
        var entity = new ShiftSwapRequest
        {
            RequestedByEmployeeId = requestedByEmployeeId,
            TargetEmployeeId = dto.TargetEmployeeId,
            OriginalShiftAssignmentId = originalShift.Id,
            ProposedShiftAssignmentId = dto.ProposedShiftAssignmentId,
            RequestDate = now,
            Reason = dto.Reason.Trim(),
            Status = ShiftRequestStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        _context.ShiftSwapRequests.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        return ToSwapResponse(await BuildSwapQuery().FirstAsync(r => r.Id == entity.Id, cancellationToken));
    }

    public async Task<ShiftSwapRequestResponseDto> RespondToSwapRequestAsync(
        int id,
        int respondingEmployeeId,
        ShiftSwapTargetResponseDto dto,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.ShiftSwapRequests
            .Include(r => r.OriginalShiftAssignment)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift swap request not found.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending swap requests can be responded to.");

        if (request.RequestedByEmployeeId == respondingEmployeeId)
            throw new ShiftOperationException("You cannot respond to your own swap request.");

        if (request.TargetEmployeeId.HasValue && request.TargetEmployeeId.Value != respondingEmployeeId)
            throw ShiftOperationException.Forbidden("Only the targeted colleague can respond to this swap request.");

        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;

        if (dto.Accepted)
        {
            if (dto.ProposedShiftAssignmentId.HasValue)
            {
                var proposed = await _context.ShiftAssignments
                    .FirstOrDefaultAsync(a => a.Id == dto.ProposedShiftAssignmentId.Value, cancellationToken);

                if (proposed == null || proposed.EmployeeId != respondingEmployeeId)
                    throw new ShiftOperationException("Proposed shift must belong to you.");

                if (!IsAssignmentEligibleForRequest(proposed, todayLocal))
                    throw new ShiftOperationException("Proposed shift is not eligible for swapping.");

                request.ProposedShiftAssignmentId = proposed.Id;
            }

            request.TargetEmployeeId ??= respondingEmployeeId;
            request.TargetAccepted = true;
            request.TargetRespondedAt = DateTime.UtcNow;
        }
        else
        {
            request.TargetAccepted = false;
            request.TargetRespondedAt = DateTime.UtcNow;
            if (request.TargetEmployeeId == respondingEmployeeId)
            {
                request.Status = ShiftRequestStatus.Rejected;
                request.ReviewComments = string.IsNullOrWhiteSpace(dto.Comments)
                    ? "Declined by target colleague."
                    : dto.Comments.Trim();
                request.ReviewedAt = DateTime.UtcNow;
            }
        }

        request.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return ToSwapResponse(await BuildSwapQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    public async Task<ShiftSwapRequestResponseDto> ApproveSwapRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var request = await _context.ShiftSwapRequests
            .Include(r => r.OriginalShiftAssignment)
            .Include(r => r.ProposedShiftAssignment)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift swap request not found.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending swap requests can be approved.");

        if (!request.TargetEmployeeId.HasValue)
            throw new ShiftOperationException("A target employee must be assigned before approving this swap request.");

        if (reviewerEmployeeId.HasValue &&
            (reviewerEmployeeId.Value == request.RequestedByEmployeeId ||
             reviewerEmployeeId.Value == request.TargetEmployeeId.Value))
        {
            throw ShiftOperationException.Forbidden("You cannot approve your own shift swap request.");
        }

        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        var originalShift = request.OriginalShiftAssignment
            ?? throw ShiftOperationException.NotFound("Original shift assignment not found.");

        if (!IsAssignmentEligibleForRequest(originalShift, todayLocal))
            throw new ShiftOperationException("Original shift is no longer eligible for swapping.");

        var proposedShift = request.ProposedShiftAssignment;
        if (proposedShift != null && !IsAssignmentEligibleForRequest(proposedShift, todayLocal))
            throw new ShiftOperationException("Proposed shift is no longer eligible for swapping.");

        var targetEmployeeId = request.TargetEmployeeId.Value;
        var requesterEmployeeId = request.RequestedByEmployeeId;

        // Validate target receiving original shift
        var targetConflict = await ValidateSwapLegAsync(
            targetEmployeeId,
            originalShift,
            excludeAssignmentIds: proposedShift != null ? [originalShift.Id, proposedShift.Id] : [originalShift.Id],
            cancellationToken);

        if (targetConflict != null)
            throw ShiftOperationException.Conflict($"Target employee conflict: {targetConflict}");

        // Validate requester receiving proposed shift (if two-way swap)
        if (proposedShift != null)
        {
            var requesterConflict = await ValidateSwapLegAsync(
                requesterEmployeeId,
                proposedShift,
                excludeAssignmentIds: [originalShift.Id, proposedShift.Id],
                cancellationToken);

            if (requesterConflict != null)
                throw ShiftOperationException.Conflict($"Requesting employee conflict: {requesterConflict}");
        }

        // Perform atomic swap while preserving each shift's DepartmentId for staffing coverage
        var now = DateTime.UtcNow;
        originalShift.EmployeeId = targetEmployeeId;
        originalShift.UpdatedAt = now;

        if (proposedShift != null)
        {
            proposedShift.EmployeeId = requesterEmployeeId;
            proposedShift.UpdatedAt = now;
        }

        request.Status = ShiftRequestStatus.Approved;
        request.ReviewedByEmployeeId = reviewerEmployeeId;
        request.ReviewedByUserId = reviewerUserId;
        request.ReviewComments = reviewComments?.Trim();
        request.ReviewedAt = now;
        request.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToSwapResponse(await BuildSwapQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    public async Task<ShiftSwapRequestResponseDto> RejectSwapRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reviewComments))
            throw new ShiftOperationException("Rejection reason is required.");

        var request = await _context.ShiftSwapRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift swap request not found.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending swap requests can be rejected.");

        var now = DateTime.UtcNow;
        request.Status = ShiftRequestStatus.Rejected;
        request.ReviewedByEmployeeId = reviewerEmployeeId;
        request.ReviewedByUserId = reviewerUserId;
        request.ReviewComments = reviewComments.Trim();
        request.ReviewedAt = now;
        request.UpdatedAt = now;

        await _context.SaveChangesAsync(cancellationToken);
        return ToSwapResponse(await BuildSwapQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    public async Task<ShiftSwapRequestResponseDto> CancelSwapRequestAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.ShiftSwapRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift swap request not found.");

        if (!isAdminOrHr && request.RequestedByEmployeeId != currentEmployeeId)
            throw ShiftOperationException.Forbidden("Only the requester or Admin/HR can cancel this swap request.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending swap requests can be cancelled.");

        request.Status = ShiftRequestStatus.Cancelled;
        request.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return ToSwapResponse(await BuildSwapQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    // =========================================
    // SHIFT CHANGE REQUESTS
    // =========================================

    public async Task<PagedResponse<ShiftChangeRequestResponseDto>> GetChangeRequestsAsync(
        int? currentEmployeeId,
        bool isAdminOrHr,
        ShiftRequestStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = BuildChangeQuery();

        if (!isAdminOrHr)
        {
            if (!currentEmployeeId.HasValue)
                throw ShiftOperationException.Forbidden("Account is not linked to an employee record.");

            query = query.Where(r => r.EmployeeId == currentEmployeeId.Value);
        }

        if (status.HasValue)
            query = query.Where(r => r.Status == status.Value);

        var totalRecords = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResponse<ShiftChangeRequestResponseDto>(
            items.Select(ToChangeResponse).ToList(),
            page,
            pageSize,
            totalRecords,
            Math.Max(1, (int)Math.Ceiling((double)totalRecords / pageSize)));
    }

    public async Task<ShiftChangeRequestResponseDto> CreateChangeRequestAsync(
        int employeeId,
        ShiftChangeRequestCreateDto dto,
        CancellationToken cancellationToken = default)
    {
        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;

        var assignment = await _context.ShiftAssignments
            .FirstOrDefaultAsync(a => a.Id == dto.ShiftAssignmentId, cancellationToken);

        if (assignment == null)
            throw ShiftOperationException.NotFound("Shift assignment not found.");

        if (assignment.EmployeeId != employeeId)
            throw ShiftOperationException.Forbidden("You can only request changes for your own shifts.");

        if (!IsAssignmentEligibleForRequest(assignment, todayLocal))
            throw new ShiftOperationException("Only upcoming Scheduled or Confirmed shifts can be modified.");

        if (dto.RequestedStart.Date < todayLocal)
            throw new ShiftOperationException("Requested shift date cannot be in the past.");

        var pendingDuplicate = await _context.ShiftChangeRequests
            .AnyAsync(r =>
                r.ShiftAssignmentId == assignment.Id &&
                r.Status == ShiftRequestStatus.Pending,
                cancellationToken);

        if (pendingDuplicate)
            throw ShiftOperationException.Conflict("A pending change request already exists for this shift.");

        var entity = new ShiftChangeRequest
        {
            EmployeeId = employeeId,
            ShiftAssignmentId = assignment.Id,
            RequestedStart = dto.RequestedStart,
            RequestedEnd = dto.RequestedEnd,
            RequestedBreakDurationMinutes = dto.RequestedBreakDurationMinutes,
            Reason = dto.Reason.Trim(),
            Status = ShiftRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.ShiftChangeRequests.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);

        return ToChangeResponse(await BuildChangeQuery().FirstAsync(r => r.Id == entity.Id, cancellationToken));
    }

    public async Task<ShiftChangeRequestResponseDto> ApproveChangeRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string? reviewComments,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var request = await _context.ShiftChangeRequests
            .Include(r => r.ShiftAssignment)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift change request not found.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending change requests can be approved.");

        if (reviewerEmployeeId.HasValue && reviewerEmployeeId.Value == request.EmployeeId)
            throw ShiftOperationException.Forbidden("You cannot approve your own shift change request.");

        var assignment = request.ShiftAssignment
            ?? throw ShiftOperationException.NotFound("Shift assignment not found.");

        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        if (!IsAssignmentEligibleForRequest(assignment, todayLocal))
            throw new ShiftOperationException("Shift assignment is no longer eligible for modification.");

        var breakMinutes = request.RequestedBreakDurationMinutes ?? assignment.BreakDurationMinutes;
        var conflictResult = await _conflictService.CheckConflictsAsync(
            new ShiftConflictCheckRequest(
                assignment.EmployeeId,
                assignment.DepartmentId,
                assignment.ShiftTemplateId,
                request.RequestedStart.Date,
                request.RequestedStart,
                request.RequestedEnd,
                breakMinutes,
                ExcludeAssignmentId: assignment.Id),
            cancellationToken);

        if (conflictResult.HasHardBlock || conflictResult.HasCritical)
        {
            var messages = string.Join(" ", conflictResult.Conflicts
                .Where(c => string.Equals(c.Severity, nameof(ShiftConflictSeverity.Critical), StringComparison.OrdinalIgnoreCase))
                .Select(c => c.Message));
            throw ShiftOperationException.Conflict($"Cannot approve shift change due to conflict(s): {messages}");
        }

        var now = DateTime.UtcNow;
        assignment.ShiftDate = request.RequestedStart.Date;
        assignment.ScheduledStart = request.RequestedStart;
        assignment.ScheduledEnd = request.RequestedEnd;
        assignment.BreakDurationMinutes = breakMinutes;
        assignment.IsOvernight = request.RequestedEnd.Date > request.RequestedStart.Date;
        assignment.UpdatedAt = now;

        request.Status = ShiftRequestStatus.Approved;
        request.ReviewedByEmployeeId = reviewerEmployeeId;
        request.ReviewedByUserId = reviewerUserId;
        request.ReviewComments = reviewComments?.Trim();
        request.ReviewedAt = now;

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ToChangeResponse(await BuildChangeQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    public async Task<ShiftChangeRequestResponseDto> RejectChangeRequestAsync(
        int id,
        int? reviewerEmployeeId,
        string? reviewerUserId,
        string reviewComments,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(reviewComments))
            throw new ShiftOperationException("Rejection reason is required.");

        var request = await _context.ShiftChangeRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift change request not found.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending change requests can be rejected.");

        request.Status = ShiftRequestStatus.Rejected;
        request.ReviewedByEmployeeId = reviewerEmployeeId;
        request.ReviewedByUserId = reviewerUserId;
        request.ReviewComments = reviewComments.Trim();
        request.ReviewedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return ToChangeResponse(await BuildChangeQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    public async Task<ShiftChangeRequestResponseDto> CancelChangeRequestAsync(
        int id,
        int? currentEmployeeId,
        bool isAdminOrHr,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.ShiftChangeRequests
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (request == null)
            throw ShiftOperationException.NotFound("Shift change request not found.");

        if (!isAdminOrHr && request.EmployeeId != currentEmployeeId)
            throw ShiftOperationException.Forbidden("Only the requester or Admin/HR can cancel this change request.");

        if (request.Status != ShiftRequestStatus.Pending)
            throw new ShiftOperationException("Only pending change requests can be cancelled.");

        request.Status = ShiftRequestStatus.Cancelled;
        await _context.SaveChangesAsync(cancellationToken);

        return ToChangeResponse(await BuildChangeQuery().FirstAsync(r => r.Id == id, cancellationToken));
    }

    private async Task<string?> ValidateSwapLegAsync(
        int employeeId,
        ShiftAssignment incomingShift,
        IReadOnlyCollection<int> excludeAssignmentIds,
        CancellationToken cancellationToken)
    {
        var queryStart = incomingShift.ScheduledStart.Date.AddDays(-2);
        var queryEnd = incomingShift.ScheduledEnd.Date.AddDays(3);

        var existing = await _context.ShiftAssignments
            .AsNoTracking()
            .Where(a =>
                a.EmployeeId == employeeId &&
                a.Status != ShiftAssignmentStatus.Cancelled &&
                !excludeAssignmentIds.Contains(a.Id) &&
                a.ScheduledStart < queryEnd &&
                a.ScheduledEnd > queryStart)
            .ToListAsync(cancellationToken);

        var leaves = await _context.LeaveRequests
            .AsNoTracking()
            .Where(l =>
                l.EmployeeId == employeeId &&
                l.Status == "Approved" &&
                l.StartDate <= incomingShift.ScheduledEnd.Date &&
                l.EndDate >= incomingShift.ShiftDate.Date)
            .ToListAsync(cancellationToken);

        var offboardings = await _context.EmployeeOffboardings
            .AsNoTracking()
            .Where(o => o.EmployeeId == employeeId)
            .ToListAsync(cancellationToken);

        var todayLocal = ShiftSchedulingTimeHelper.ToLocalTime(DateTime.UtcNow, _options.TimeZoneId).Date;
        var result = _conflictService.EvaluateInMemory(
            new ShiftConflictCheckRequest(
                employeeId,
                incomingShift.DepartmentId,
                incomingShift.ShiftTemplateId,
                incomingShift.ShiftDate,
                incomingShift.ScheduledStart,
                incomingShift.ScheduledEnd,
                incomingShift.BreakDurationMinutes),
            todayLocal,
            existing,
            leaves,
            [],
            offboardings);

        if (!result.HasHardBlock && !result.HasCritical)
            return null;

        return string.Join(" ", result.Conflicts
            .Where(c => string.Equals(c.Severity, nameof(ShiftConflictSeverity.Critical), StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Message));
    }

    private IQueryable<ShiftSwapRequest> BuildSwapQuery() =>
        _context.ShiftSwapRequests
            .AsNoTracking()
            .Include(r => r.RequestedByEmployee)
            .Include(r => r.TargetEmployee)
            .Include(r => r.OriginalShiftAssignment)
            .Include(r => r.ProposedShiftAssignment)
            .Include(r => r.ReviewedByEmployee);

    private IQueryable<ShiftChangeRequest> BuildChangeQuery() =>
        _context.ShiftChangeRequests
            .AsNoTracking()
            .Include(r => r.Employee)
            .Include(r => r.ShiftAssignment)
            .Include(r => r.ReviewedByEmployee);

    private static ShiftSwapRequestResponseDto ToSwapResponse(ShiftSwapRequest r) =>
        new(
            r.Id,
            r.RequestedByEmployeeId,
            r.RequestedByEmployee == null ? "Unknown" : $"{r.RequestedByEmployee.FirstName} {r.RequestedByEmployee.LastName}",
            r.TargetEmployeeId,
            r.TargetEmployee == null ? null : $"{r.TargetEmployee.FirstName} {r.TargetEmployee.LastName}",
            r.OriginalShiftAssignmentId,
            r.OriginalShiftAssignment?.ShiftDate ?? default,
            r.OriginalShiftAssignment?.ScheduledStart ?? default,
            r.OriginalShiftAssignment?.ScheduledEnd ?? default,
            r.ProposedShiftAssignmentId,
            r.ProposedShiftAssignment?.ShiftDate,
            r.ProposedShiftAssignment?.ScheduledStart,
            r.ProposedShiftAssignment?.ScheduledEnd,
            r.RequestDate,
            r.Reason,
            r.Status.ToString(),
            r.TargetAccepted,
            r.TargetRespondedAt,
            r.ReviewedByEmployeeId,
            r.ReviewedByEmployee == null ? null : $"{r.ReviewedByEmployee.FirstName} {r.ReviewedByEmployee.LastName}",
            r.ReviewComments,
            r.ReviewedAt,
            r.CreatedAt);

    private static ShiftChangeRequestResponseDto ToChangeResponse(ShiftChangeRequest r) =>
        new(
            r.Id,
            r.EmployeeId,
            r.Employee == null ? "Unknown" : $"{r.Employee.FirstName} {r.Employee.LastName}",
            r.ShiftAssignmentId,
            r.ShiftAssignment?.ScheduledStart ?? default,
            r.ShiftAssignment?.ScheduledEnd ?? default,
            r.RequestedStart,
            r.RequestedEnd,
            r.RequestedBreakDurationMinutes,
            r.Reason,
            r.Status.ToString(),
            r.ReviewedByEmployeeId,
            r.ReviewedByEmployee == null ? null : $"{r.ReviewedByEmployee.FirstName} {r.ReviewedByEmployee.LastName}",
            r.ReviewComments,
            r.CreatedAt,
            r.ReviewedAt);
}
