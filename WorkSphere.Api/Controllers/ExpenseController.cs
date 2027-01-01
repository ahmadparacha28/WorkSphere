using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WorkSphere.Api.Data;
using WorkSphere.Api.DTOs;
using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ExpenseController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IExpenseWorkflowService _workflow;
    private readonly NotificationService _notifications;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;

    public ExpenseController(
        AppDbContext context,
        IExpenseWorkflowService workflow,
        NotificationService notifications,
        IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        _context = context;
        _workflow = workflow;
        _notifications = notifications;
        _environment = environment;
        _configuration = configuration;
    }

    private int? CurrentEmployeeId
    {
        get
        {
            var value = User.FindFirst("EmployeeId")?.Value;
            return int.TryParse(value, out var id) ? id : null;
        }
    }

    private bool CanViewAll => User.IsInRole("Admin") ||
                               User.IsInRole("HR") ||
                               User.IsInRole("Finance");

    private bool IsCategoryAdmin => User.IsInRole("Admin");

    private object ToExpenseResponse(Expense expense)
    {
        var paid = expense.Payments?.Sum(payment => payment.AmountPaid) ?? 0m;

        return new
        {
            expense.Id,
            expense.EmployeeId,
            employeeName = expense.Employee == null
                ? "Unknown"
                : $"{expense.Employee.FirstName} {expense.Employee.LastName}",
            departmentName = expense.Employee?.Department?.Name ?? "Unassigned",
            expense.CategoryId,
            categoryName = expense.Category?.Name ?? "Unknown",
            expense.Amount,
            expense.Currency,
            expense.ExpenseDate,
            expense.SubmissionDate,
            expense.Description,
            expense.BusinessPurpose,
            expense.MerchantName,
            status = expense.Status.ToString(),
            expense.RejectionReason,
            expense.CreatedAt,
            expense.UpdatedAt,
            amountPaid = paid,
            remainingAmount = expense.Amount - paid
        };
    }

    [HttpGet]
    public async Task<IActionResult> GetExpenses(
        [FromQuery] string? status,
        [FromQuery] int? employeeId,
        [FromQuery] int? departmentId,
        [FromQuery] int? categoryId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] decimal? minAmount,
        [FromQuery] decimal? maxAmount,
        [FromQuery] string? search,
        [FromQuery] string sort = "newest",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid pagination values." });
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            return BadRequest(new { message = "From date cannot be later than to date." });
        if (minAmount.HasValue && minAmount.Value < 0)
            return BadRequest(new { message = "Minimum amount cannot be negative." });
        if (maxAmount.HasValue && maxAmount.Value < 0)
            return BadRequest(new { message = "Maximum amount cannot be negative." });
        if (minAmount.HasValue && maxAmount.HasValue && minAmount.Value > maxAmount.Value)
            return BadRequest(new { message = "Minimum amount cannot exceed maximum amount." });

        var query = _context.Expenses
            .Include(expense => expense.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(expense => expense.Category)
            .Include(expense => expense.Payments)
            .AsQueryable();

        if (!CanViewAll)
        {
            if (!CurrentEmployeeId.HasValue)
                return Forbid();
            query = query.Where(expense => expense.EmployeeId == CurrentEmployeeId.Value);
        }

        if (employeeId.HasValue)
            query = query.Where(expense => expense.EmployeeId == employeeId.Value);
        if (departmentId.HasValue)
            query = query.Where(expense => expense.Employee != null &&
                                           expense.Employee.DepartmentId == departmentId.Value);
        if (categoryId.HasValue)
            query = query.Where(expense => expense.CategoryId == categoryId.Value);
        if (fromDate.HasValue)
            query = query.Where(expense => expense.ExpenseDate >= fromDate.Value.Date);
        if (toDate.HasValue)
            query = query.Where(expense => expense.ExpenseDate < toDate.Value.Date.AddDays(1));
        if (minAmount.HasValue)
            query = query.Where(expense => expense.Amount >= minAmount.Value);
        if (maxAmount.HasValue)
            query = query.Where(expense => expense.Amount <= maxAmount.Value);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ExpenseStatus>(status.Trim(), true, out var parsedStatus))
                return BadRequest(new { message = "Invalid expense status." });
            query = query.Where(expense => expense.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(expense =>
                expense.Description.Contains(term) ||
                expense.BusinessPurpose.Contains(term) ||
                expense.MerchantName.Contains(term) ||
                (expense.Employee != null &&
                 (expense.Employee.FirstName.Contains(term) ||
                  expense.Employee.LastName.Contains(term))));
        }

        var totalRecords = await query.CountAsync();

        query = string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase)
            ? query.OrderBy(expense => expense.CreatedAt).ThenBy(expense => expense.Id)
            : string.Equals(sort, "amount_desc", StringComparison.OrdinalIgnoreCase)
                ? query.OrderByDescending(expense => expense.Amount).ThenByDescending(expense => expense.Id)
                : string.Equals(sort, "amount_asc", StringComparison.OrdinalIgnoreCase)
                    ? query.OrderBy(expense => expense.Amount).ThenBy(expense => expense.Id)
                    : query.OrderByDescending(expense => expense.CreatedAt).ThenByDescending(expense => expense.Id);

        var expenses = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new
        {
            totalRecords,
            currentPage = page,
            pageSize,
            totalPages = (int)Math.Ceiling((double)totalRecords / pageSize),
            data = expenses.Select(ToExpenseResponse)
        });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetExpense(int id)
    {
        var expense = await _context.Expenses
            .Include(item => item.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(item => item.Category)
            .Include(item => item.Attachments)
            .Include(item => item.Approvals)!
            .ThenInclude(approval => approval.ReviewerEmployee)
            .Include(item => item.Payments)
            .ThenInclude(payment => payment.ProcessedByEmployee)
            .FirstOrDefaultAsync(item => item.Id == id);

        if (expense == null)
            return NotFound(new { message = "Expense not found." });

        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        return Ok(ToExpenseResponse(expense));
    }

    [HttpGet("approvals")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> GetApprovalQueue(
        [FromQuery] string? status,
        [FromQuery] int? employeeId,
        [FromQuery] int? departmentId,
        [FromQuery] int? categoryId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid pagination values." });

        var query = _context.Expenses
            .Include(expense => expense.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(expense => expense.Category)
            .Include(expense => expense.Payments)
            .Where(expense =>
                expense.Status == ExpenseStatus.Submitted ||
                expense.Status == ExpenseStatus.UnderReview ||
                expense.Status == ExpenseStatus.MoreInformationRequired ||
                expense.Status == ExpenseStatus.Approved ||
                expense.Status == ExpenseStatus.Rejected)
            .AsQueryable();

        if (employeeId.HasValue)
            query = query.Where(expense => expense.EmployeeId == employeeId.Value);
        if (departmentId.HasValue)
            query = query.Where(expense => expense.Employee != null &&
                                           expense.Employee.DepartmentId == departmentId.Value);
        if (categoryId.HasValue)
            query = query.Where(expense => expense.CategoryId == categoryId.Value);
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ExpenseStatus>(status.Trim(), true, out var parsedStatus))
                return BadRequest(new { message = "Invalid expense status." });
            query = query.Where(expense => expense.Status == parsedStatus);
        }

        var totalRecords = await query.CountAsync();
        var expenses = await query
            .OrderByDescending(expense => expense.SubmissionDate)
            .ThenByDescending(expense => expense.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var allQueueExpenses = await _context.Expenses
            .Where(expense =>
                expense.Status == ExpenseStatus.Submitted ||
                expense.Status == ExpenseStatus.UnderReview ||
                expense.Status == ExpenseStatus.MoreInformationRequired)
            .ToListAsync();

        var awaitingAmount = allQueueExpenses.Sum(expense => expense.Amount);

        return Ok(new
        {
            totalRecords,
            currentPage = page,
            pageSize,
            totalPages = (int)Math.Ceiling((double)totalRecords / pageSize),
            pendingRequests = allQueueExpenses.Count(expense =>
                expense.Status == ExpenseStatus.Submitted ||
                expense.Status == ExpenseStatus.UnderReview),
            underReview = allQueueExpenses.Count(expense => expense.Status == ExpenseStatus.UnderReview),
            awaitingAmount,
            data = expenses.Select(ToExpenseResponse)
        });
    }

    [HttpGet("{id:int}/approval-history")]
    public async Task<IActionResult> GetApprovalHistory(int id)
    {
        var expense = await _context.Expenses
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        var history = await _context.ExpenseApprovals
            .AsNoTracking()
            .Include(approval => approval.ReviewerEmployee)
            .Where(approval => approval.ExpenseId == id)
            .OrderByDescending(approval => approval.ReviewedAt)
            .ThenByDescending(approval => approval.Id)
            .Select(approval => new
            {
                approval.Id,
                approval.ExpenseId,
                approval.ReviewerEmployeeId,
                reviewerName = approval.ReviewerEmployee == null
                    ? "Unknown"
                    : approval.ReviewerEmployee.FirstName + " " + approval.ReviewerEmployee.LastName,
                approval.ApprovalLevel,
                decision = approval.Decision.ToString(),
                approval.Comments,
                approval.ReviewedAt,
                approval.CreatedAt
            })
            .ToListAsync();

        return Ok(history);
    }

    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> ApproveExpense(int id, ExpenseDecisionDto dto)
    {
        return await ApplyFinalDecision(
            id,
            ExpenseApprovalDecision.Approved,
            dto.Comments,
            null);
    }

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> RejectExpense(int id, ExpenseRejectDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.RejectionReason))
            return BadRequest(new { message = "A rejection reason is required." });

        return await ApplyFinalDecision(
            id,
            ExpenseApprovalDecision.Rejected,
            dto.Comments,
            dto.RejectionReason.Trim());
    }

    [HttpPost("{id:int}/request-info")]
    [Authorize(Roles = "Admin,HR")]
    public async Task<IActionResult> RequestExpenseInformation(int id, ExpenseDecisionDto dto)
    {
        var expense = await _context.Expenses
            .Include(item => item.Employee)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!TryGetReviewer(out var reviewerId))
            return BadForbidAccountLink();

        if (expense.EmployeeId == reviewerId)
            return BadRequest(new { message = "Reviewers cannot review their own expense claims." });
        if (expense.Status != ExpenseStatus.Submitted &&
            expense.Status != ExpenseStatus.UnderReview)
            return BadRequest(new { message = "Additional information can only be requested while the expense is pending review." });

        var conflictingDecision = await _context.ExpenseApprovals
            .AnyAsync(approval =>
                approval.ExpenseId == id &&
                (approval.Decision == ExpenseApprovalDecision.Approved ||
                 approval.Decision == ExpenseApprovalDecision.Rejected));
        if (conflictingDecision)
            return BadRequest(new { message = "This expense already has a final approval decision." });

        if (expense.Status == ExpenseStatus.Submitted)
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.UnderReview);
        _workflow.ValidateTransition(
            expense.Status == ExpenseStatus.Submitted ? ExpenseStatus.UnderReview : expense.Status,
            ExpenseStatus.MoreInformationRequired);

        expense.Status = ExpenseStatus.MoreInformationRequired;
        expense.UpdatedAt = DateTime.UtcNow;

        _context.ExpenseApprovals.Add(new ExpenseApproval
        {
            ExpenseId = expense.Id,
            ReviewerEmployeeId = reviewerId,
            ApprovalLevel = 1,
            Decision = ExpenseApprovalDecision.MoreInformationRequired,
            Comments = dto.Comments?.Trim() ?? string.Empty,
            ReviewedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        var employeeUser = await _context.Users
            .FirstOrDefaultAsync(user => user.EmployeeId == expense.EmployeeId);
        if (employeeUser != null)
        {
            await _notifications.CreateForUserAsync(
                employeeUser.Id,
                "Expense Needs More Information",
                $"Expense #{expense.Id} requires additional information.",
                "Expense",
                $"/expenses/{expense.Id}");
        }

        return Ok(new { message = "Additional information requested.", expenseId = expense.Id, status = expense.Status.ToString() });
    }

    [HttpGet("payments")]
    [Authorize(Roles = "Admin,Finance")]
    public async Task<IActionResult> GetPayments(
        [FromQuery] int? employeeId,
        [FromQuery] string? status,
        [FromQuery] string? paymentMethod,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest(new { message = "Invalid pagination values." });
        if (fromDate.HasValue && toDate.HasValue && fromDate.Value.Date > toDate.Value.Date)
            return BadRequest(new { message = "From date cannot be later than to date." });

        var expenseQuery = _context.Expenses
            .Include(expense => expense.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(expense => expense.Category)
            .Include(expense => expense.Payments)!
            .ThenInclude(payment => payment.ProcessedByEmployee)
            .Where(expense =>
                expense.Status == ExpenseStatus.Approved ||
                expense.Status == ExpenseStatus.PaymentPending ||
                expense.Status == ExpenseStatus.PartiallyPaid ||
                expense.Status == ExpenseStatus.Paid)
            .AsQueryable();

        if (employeeId.HasValue)
            expenseQuery = expenseQuery.Where(expense => expense.EmployeeId == employeeId.Value);

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<ExpenseStatus>(status.Trim(), true, out var parsedStatus))
                return BadRequest(new { message = "Invalid expense status." });
            expenseQuery = expenseQuery.Where(expense => expense.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(paymentMethod))
        {
            expenseQuery = expenseQuery.Where(expense =>
                expense.Payments.Any(payment => payment.PaymentMethod == paymentMethod.Trim()));
        }

        if (fromDate.HasValue)
            expenseQuery = expenseQuery.Where(expense =>
                expense.Payments.Any(payment => payment.PaymentDate >= fromDate.Value.Date));
        if (toDate.HasValue)
            expenseQuery = expenseQuery.Where(expense =>
                expense.Payments.Any(payment => payment.PaymentDate < toDate.Value.Date.AddDays(1)));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            expenseQuery = expenseQuery.Where(expense =>
                expense.MerchantName.Contains(term) ||
                expense.Description.Contains(term) ||
                (expense.Employee != null &&
                 (expense.Employee.FirstName.Contains(term) ||
                  expense.Employee.LastName.Contains(term))) ||
                expense.Payments.Any(payment =>
                    payment.TransactionReference != null &&
                    payment.TransactionReference.Contains(term)));
        }

        var totalRecords = await expenseQuery.CountAsync();
        var expenses = await expenseQuery
            .OrderByDescending(expense => expense.UpdatedAt)
            .ThenByDescending(expense => expense.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var data = expenses.Select(expense =>
        {
            var amountPaid = expense.Payments.Sum(payment => payment.AmountPaid);
            return new
            {
                expenseId = expense.Id,
                expense.EmployeeId,
                employeeName = expense.Employee == null
                    ? "Unknown"
                    : $"{expense.Employee.FirstName} {expense.Employee.LastName}",
                departmentName = expense.Employee?.Department?.Name ?? "Unassigned",
                approvedAmount = expense.Amount,
                amountPaid,
                remainingAmount = expense.Amount - amountPaid,
                status = expense.Status.ToString(),
                payments = expense.Payments
                    .OrderByDescending(payment => payment.PaymentDate)
                    .Select(payment => new
                    {
                        payment.Id,
                        payment.AmountPaid,
                        payment.PaymentDate,
                        payment.PaymentMethod,
                        payment.TransactionReference,
                        payment.PaymentNotes,
                        payment.CreatedAt,
                        processedByEmployeeId = payment.ProcessedByEmployeeId,
                        processedByName = payment.ProcessedByEmployee == null
                            ? "Unknown"
                            : $"{payment.ProcessedByEmployee.FirstName} {payment.ProcessedByEmployee.LastName}"
                    })
            };
        });

        return Ok(new
        {
            totalRecords,
            currentPage = page,
            pageSize,
            totalPages = (int)Math.Ceiling((double)totalRecords / pageSize),
            data
        });
    }

    [HttpGet("{id:int}/payments")]
    public async Task<IActionResult> GetExpensePayments(int id)
    {
        var expense = await _context.Expenses
            .Include(item => item.Payments)!
            .ThenInclude(payment => payment.ProcessedByEmployee)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        var amountPaid = expense.Payments.Sum(payment => payment.AmountPaid);
        return Ok(new
        {
            expenseId = expense.Id,
            approvedAmount = expense.Amount,
            amountPaid,
            remainingAmount = expense.Amount - amountPaid,
            status = expense.Status.ToString(),
            data = expense.Payments
                .OrderByDescending(payment => payment.PaymentDate)
                .ThenByDescending(payment => payment.Id)
                .Select(payment => new
                {
                    payment.Id,
                    payment.AmountPaid,
                    payment.PaymentDate,
                    payment.PaymentMethod,
                    payment.TransactionReference,
                    payment.PaymentNotes,
                    payment.CreatedAt,
                    processedByEmployeeId = payment.ProcessedByEmployeeId,
                    processedByName = payment.ProcessedByEmployee == null
                        ? "Unknown"
                        : $"{payment.ProcessedByEmployee.FirstName} {payment.ProcessedByEmployee.LastName}"
                })
        });
    }

    [HttpPost("{id:int}/payments")]
    [Authorize(Roles = "Admin,Finance")]
    public async Task<IActionResult> ProcessPayment(int id, ExpensePaymentDto dto)
    {
        if (!TryGetReviewer(out var processedByEmployeeId))
            return BadForbidAccountLink();
        if (dto.AmountPaid <= 0m)
            return BadRequest(new { message = "Payment amount must be greater than zero." });
        if (dto.PaymentDate == default)
            return BadRequest(new { message = "Payment date is required." });
        if (dto.PaymentDate.Date > DateTime.UtcNow.Date)
            return BadRequest(new { message = "Payment date cannot be in the future." });

        await using var transaction =
            await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);

        var expense = await _context.Expenses
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });

        try
        {
            _workflow.ValidatePayment(expense, dto.AmountPaid);
        }
        catch (InvalidOperationException exception)
        {
            await transaction.RollbackAsync();
            return BadRequest(new { message = exception.Message });
        }

        var amountPaid = decimal.Round(dto.AmountPaid, 2, MidpointRounding.AwayFromZero);
        var remaining = _workflow.GetRemainingBalance(expense);
        if (amountPaid > remaining)
        {
            await transaction.RollbackAsync();
            return BadRequest(new { message = "Payment amount cannot exceed the remaining approved balance." });
        }

        if (!string.IsNullOrWhiteSpace(dto.TransactionReference))
        {
            var reference = dto.TransactionReference.Trim();
            var duplicateReference = await _context.ExpensePayments
                .AnyAsync(payment => payment.TransactionReference == reference);
            if (duplicateReference)
            {
                await transaction.RollbackAsync();
                return BadRequest(new { message = "A payment with this transaction reference already exists." });
            }
        }

        if (expense.Status == ExpenseStatus.Approved)
        {
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.PaymentPending);
            expense.Status = ExpenseStatus.PaymentPending;
        }

        var payment = new ExpensePayment
        {
            ExpenseId = expense.Id,
            ProcessedByEmployeeId = processedByEmployeeId,
            AmountPaid = amountPaid,
            PaymentDate = dto.PaymentDate.Date,
            PaymentMethod = dto.PaymentMethod.Trim(),
            TransactionReference = dto.TransactionReference?.Trim(),
            PaymentNotes = dto.PaymentNotes?.Trim() ?? string.Empty,
            CreatedAt = DateTime.UtcNow
        };
        _context.ExpensePayments.Add(payment);
        expense.Payments.Add(payment);

        var paidAfterPayment = expense.Payments.Sum(item => item.AmountPaid);
        if (paidAfterPayment >= expense.Amount)
        {
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.Paid);
            expense.Status = ExpenseStatus.Paid;
        }
        else
        {
            if (expense.Status != ExpenseStatus.PartiallyPaid)
            {
                _workflow.ValidateTransition(expense.Status, ExpenseStatus.PartiallyPaid);
                expense.Status = ExpenseStatus.PartiallyPaid;
            }
        }

        expense.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var employeeUser = await _context.Users
            .FirstOrDefaultAsync(user => user.EmployeeId == expense.EmployeeId);
        if (employeeUser != null)
        {
            await _notifications.CreateForUserAsync(
                employeeUser.Id,
                expense.Status == ExpenseStatus.Paid
                    ? "Expense Fully Paid"
                    : "Expense Partially Paid",
                $"A reimbursement of {amountPaid:0.00} {expense.Currency} was processed for expense #{expense.Id}.",
                "Expense",
                $"/expenses/{expense.Id}");
        }

        return Ok(new
        {
            message = expense.Status == ExpenseStatus.Paid
                ? "Expense paid in full."
                : "Partial reimbursement recorded.",
            expenseId = expense.Id,
            paymentId = payment.Id,
            status = expense.Status.ToString(),
            remainingAmount = expense.Amount - expense.Payments.Sum(item => item.AmountPaid)
        });
    }

    [HttpGet("reports/summary")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetExpenseSummary(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var query = ApplyReportFilters(fromDate, toDate, departmentId, employeeId, categoryId);
        var expenses = await query
            .Include(expense => expense.Payments)
            .ToListAsync();

        var approved = expenses.Where(expense =>
            expense.Status is ExpenseStatus.Approved or
            ExpenseStatus.PaymentPending or
            ExpenseStatus.PartiallyPaid or
            ExpenseStatus.Paid).ToList();

        var pendingReimbursement = approved
            .Where(expense => expense.Status is ExpenseStatus.Approved or
                ExpenseStatus.PaymentPending or
                ExpenseStatus.PartiallyPaid)
            .Sum(expense => expense.Amount -
                             expense.Payments.Sum(payment => payment.AmountPaid));

        var completedReimbursement = approved
            .Sum(expense => expense.Payments.Sum(payment => payment.AmountPaid));

        return Ok(new
        {
            totalExpenses = expenses.Count,
            totalAmount = expenses.Sum(expense => expense.Amount),
            averageClaimValue = expenses.Count == 0 ? 0m : expenses.Average(expense => expense.Amount),
            approvedCount = approved.Count,
            rejectedCount = expenses.Count(expense => expense.Status == ExpenseStatus.Rejected),
            pendingReimbursement,
            completedReimbursement
        });
    }

    [HttpGet("reports/monthly")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetMonthlyExpenseReport(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var query = ApplyReportFilters(fromDate, toDate, departmentId, employeeId, categoryId);
        var data = await query
            .GroupBy(expense => new { expense.ExpenseDate.Year, expense.ExpenseDate.Month })
            .Select(group => new
            {
                year = group.Key.Year,
                month = group.Key.Month,
                count = group.Count(),
                amount = group.Sum(expense => expense.Amount)
            })
            .OrderBy(item => item.year)
            .ThenBy(item => item.month)
            .ToListAsync();
        return Ok(data);
    }

    [HttpGet("reports/department")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetDepartmentExpenseReport(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var query = ApplyReportFilters(fromDate, toDate, departmentId, employeeId, categoryId);
        var data = await query
            .Where(expense => expense.Employee != null)
            .GroupBy(expense => expense.Employee!.Department != null
                ? expense.Employee.Department.Name
                : "Unassigned")
            .Select(group => new
            {
                name = group.Key,
                count = group.Count(),
                amount = group.Sum(expense => expense.Amount)
            })
            .OrderByDescending(item => item.amount)
            .ToListAsync();
        return Ok(data);
    }

    [HttpGet("reports/category")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetCategoryExpenseReport(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var query = ApplyReportFilters(fromDate, toDate, departmentId, employeeId, categoryId);
        var data = await query
            .GroupBy(expense => expense.Category!.Name)
            .Select(group => new
            {
                name = group.Key,
                count = group.Count(),
                amount = group.Sum(expense => expense.Amount)
            })
            .OrderByDescending(item => item.amount)
            .ToListAsync();
        return Ok(data);
    }

    [HttpGet("reports/employee")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> GetEmployeeExpenseReport(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var query = ApplyReportFilters(fromDate, toDate, departmentId, employeeId, categoryId);
        var data = await query
            .Where(expense => expense.Employee != null)
            .GroupBy(expense => expense.Employee!.Id)
            .Select(group => new
            {
                employeeId = group.Key,
                name = group
                    .Select(expense => expense.Employee == null
                        ? "Unknown"
                        : expense.Employee.FirstName + " " + expense.Employee.LastName)
                    .FirstOrDefault() ?? "Unknown",
                count = group.Count(),
                amount = group.Sum(expense => expense.Amount)
            })
            .OrderByDescending(item => item.amount)
            .ToListAsync();
        return Ok(data);
    }

    [HttpGet("reports/export/csv")]
    [Authorize(Roles = "Admin,HR,Finance")]
    public async Task<IActionResult> ExportExpenseCsv(
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] int? departmentId,
        [FromQuery] int? employeeId,
        [FromQuery] int? categoryId)
    {
        var expenses = await ApplyReportFilters(
            fromDate,
            toDate,
            departmentId,
            employeeId,
            categoryId)
            .Include(expense => expense.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(expense => expense.Category)
            .Include(expense => expense.Payments)
            .OrderByDescending(expense => expense.ExpenseDate)
            .ToListAsync();

        var lines = new List<string>
        {
            "ExpenseId,Employee,Department,Category,Amount,Currency,ExpenseDate,Status,AmountPaid,Remaining"
        };

        foreach (var expense in expenses)
        {
            var paid = expense.Payments.Sum(payment => payment.AmountPaid);
            var employeeName = expense.Employee == null
                ? "Unknown"
                : $"{expense.Employee.FirstName} {expense.Employee.LastName}".Replace(",", " ");
            var department = expense.Employee?.Department?.Name.Replace(",", " ") ?? "Unassigned";
            var category = expense.Category?.Name.Replace(",", " ") ?? "Unknown";
            lines.Add(string.Join(",", [
                expense.Id.ToString(),
                $"\"{employeeName}\"",
                $"\"{department}\"",
                $"\"{category}\"",
                expense.Amount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                expense.Currency,
                expense.ExpenseDate.ToString("yyyy-MM-dd"),
                expense.Status.ToString(),
                paid.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                (expense.Amount - paid).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            ]));
        }

        return File(
            System.Text.Encoding.UTF8.GetBytes(string.Join(Environment.NewLine, lines)),
            "text/csv",
            $"expense-report-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    private IQueryable<Expense> ApplyReportFilters(
        DateTime? fromDate,
        DateTime? toDate,
        int? departmentId,
        int? employeeId,
        int? categoryId)
    {
        var query = _context.Expenses
            .Include(expense => expense.Employee)!
            .ThenInclude(employee => employee!.Department)
            .Include(expense => expense.Category)
            .AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(expense => expense.ExpenseDate >= fromDate.Value.Date);
        if (toDate.HasValue)
            query = query.Where(expense => expense.ExpenseDate < toDate.Value.Date.AddDays(1));
        if (departmentId.HasValue)
            query = query.Where(expense => expense.Employee != null &&
                                           expense.Employee.DepartmentId == departmentId.Value);
        if (employeeId.HasValue)
            query = query.Where(expense => expense.EmployeeId == employeeId.Value);
        if (categoryId.HasValue)
            query = query.Where(expense => expense.CategoryId == categoryId.Value);

        return query;
    }

    private async Task<IActionResult> ApplyFinalDecision(
        int id,
        ExpenseApprovalDecision decision,
        string comments,
        string? rejectionReason)
    {
        var expense = await _context.Expenses
            .Include(item => item.Employee)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!TryGetReviewer(out var reviewerId))
            return BadForbidAccountLink();

        if (expense.EmployeeId == reviewerId)
            return BadRequest(new { message = "Reviewers cannot approve or reject their own expense claims." });
        if (expense.Status != ExpenseStatus.Submitted &&
            expense.Status != ExpenseStatus.UnderReview)
            return BadRequest(new { message = "Only submitted or under-review expenses can receive a final decision." });

        var finalDecisionExists = await _context.ExpenseApprovals
            .AnyAsync(approval =>
                approval.ExpenseId == id &&
                (approval.Decision == ExpenseApprovalDecision.Approved ||
                 approval.Decision == ExpenseApprovalDecision.Rejected));
        if (finalDecisionExists)
            return BadRequest(new { message = "This expense already has a final approval decision." });

        if (expense.Status == ExpenseStatus.Submitted)
        {
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.UnderReview);
            expense.Status = ExpenseStatus.UnderReview;
        }

        var nextStatus = decision == ExpenseApprovalDecision.Approved
            ? ExpenseStatus.Approved
            : ExpenseStatus.Rejected;
        _workflow.ValidateTransition(expense.Status, nextStatus);
        expense.Status = nextStatus;
        expense.RejectionReason = nextStatus == ExpenseStatus.Rejected
            ? rejectionReason
            : null;
        expense.UpdatedAt = DateTime.UtcNow;

        _context.ExpenseApprovals.Add(new ExpenseApproval
        {
            ExpenseId = expense.Id,
            ReviewerEmployeeId = reviewerId,
            ApprovalLevel = 1,
            Decision = decision,
            Comments = comments?.Trim() ?? string.Empty,
            ReviewedAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        var employeeUser = await _context.Users
            .FirstOrDefaultAsync(user => user.EmployeeId == expense.EmployeeId);
        if (employeeUser != null)
        {
            var approved = decision == ExpenseApprovalDecision.Approved;
            await _notifications.CreateForUserAsync(
                employeeUser.Id,
                approved ? "Expense Approved" : "Expense Rejected",
                approved
                    ? $"Expense #{expense.Id} has been approved."
                    : $"Expense #{expense.Id} was rejected: {expense.RejectionReason}",
                "Expense",
                $"/expenses/{expense.Id}");
        }

        if (decision == ExpenseApprovalDecision.Approved)
        {
            await _notifications.CreateForRolesAsync(
                ["Admin", "Finance"],
                "Approved Expense Awaiting Payment",
                $"Expense #{expense.Id} was approved for {expense.Amount:0.00} {expense.Currency}.",
                "Expense",
                $"/expenses/{expense.Id}");
        }

        await _notifications.PublishDashboardEventAsync(
            ["Admin", "HR", "Finance"],
            "expenses",
            "Expense",
            decision == ExpenseApprovalDecision.Approved ? "Approved" : "Rejected");
        await _notifications.PublishActivityEventAsync(
            ["Admin", "HR", "Finance"],
            NotificationCategories.Expenses,
            decision == ExpenseApprovalDecision.Approved ? "Approved" : "Rejected",
            "Expense",
            $"Expense #{expense.Id} was {(decision == ExpenseApprovalDecision.Approved ? "approved" : "rejected")}.",
            User.Identity?.Name);

        return Ok(new
        {
            message = decision == ExpenseApprovalDecision.Approved
                ? "Expense approved successfully."
                : "Expense rejected successfully.",
            expenseId = expense.Id,
            status = expense.Status.ToString()
        });
    }

    private bool TryGetReviewer(out int reviewerEmployeeId)
    {
        reviewerEmployeeId = 0;
        var value = User.FindFirst("EmployeeId")?.Value;
        return int.TryParse(value, out reviewerEmployeeId) && reviewerEmployeeId > 0;
    }

    [HttpPost]
    public async Task<IActionResult> CreateExpense(ExpenseCreateDto dto)
    {
        if (!CurrentEmployeeId.HasValue)
            return BadForbidAccountLink();

        var category = await _context.ExpenseCategories
            .FirstOrDefaultAsync(item => item.Id == dto.CategoryId);
        if (category == null)
            return BadRequest(new { message = "Expense category not found." });
        if (!category.IsActive)
            return BadRequest(new { message = "Expense category is inactive." });

        var validationError = ValidateExpenseData(dto, category);
        if (validationError != null)
            return BadRequest(new { message = validationError });

        var expense = new Expense
        {
            EmployeeId = CurrentEmployeeId.Value,
            CategoryId = category.Id,
            Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero),
            Currency = dto.Currency.Trim().ToUpperInvariant(),
            ExpenseDate = dto.ExpenseDate,
            SubmissionDate = null,
            Description = dto.Description.Trim(),
            BusinessPurpose = dto.BusinessPurpose.Trim(),
            MerchantName = dto.MerchantName.Trim(),
            Status = ExpenseStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Expenses.Add(expense);
        await _context.SaveChangesAsync();

        return CreatedAtAction(
            nameof(GetExpense),
            new { id = expense.Id },
            new { message = "Expense draft created successfully.", expenseId = expense.Id, status = expense.Status.ToString() });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> UpdateExpense(int id, ExpenseUpdateDto dto)
    {
        var expense = await _context.Expenses
            .Include(item => item.Attachments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        try
        {
            _workflow.ValidateEditable(expense, allowMoreInformation: true);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }

        var category = await _context.ExpenseCategories
            .FirstOrDefaultAsync(item => item.Id == dto.CategoryId);
        if (category == null)
            return BadRequest(new { message = "Expense category not found." });
        if (!category.IsActive)
            return BadRequest(new { message = "Expense category is inactive." });

        var validationError = ValidateExpenseData(dto, category);
        if (validationError != null)
            return BadRequest(new { message = validationError });

        expense.CategoryId = category.Id;
        expense.Amount = decimal.Round(dto.Amount, 2, MidpointRounding.AwayFromZero);
        expense.Currency = dto.Currency.Trim().ToUpperInvariant();
        expense.ExpenseDate = dto.ExpenseDate;
        expense.Description = dto.Description.Trim();
        expense.BusinessPurpose = dto.BusinessPurpose.Trim();
        expense.MerchantName = dto.MerchantName.Trim();
        expense.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(new { message = "Expense updated successfully.", expenseId = expense.Id, status = expense.Status.ToString() });
    }

    [HttpPost("{id:int}/submit")]
    [HttpPost("{id:int}/resubmit")]
    public async Task<IActionResult> SubmitExpense(int id)
    {
        var expense = await _context.Expenses
            .Include(item => item.Employee)
            .Include(item => item.Category)
            .Include(item => item.Attachments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        if (expense.Status != ExpenseStatus.Draft &&
            expense.Status != ExpenseStatus.MoreInformationRequired)
            return BadRequest(new { message = "Only draft or information-requested expenses can be submitted." });

        if (expense.Category?.RequiresReceipt == true && !expense.Attachments.Any())
            return BadRequest(new { message = "A receipt is required for this expense category." });

        try
        {
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.Submitted);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }

        var wasResubmitted = expense.Status == ExpenseStatus.MoreInformationRequired;
        expense.Status = ExpenseStatus.Submitted;
        expense.SubmissionDate = DateTime.UtcNow;
        expense.RejectionReason = null;
        expense.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        await _notifications.CreateForRolesAsync(
            ["Admin", "HR"],
            wasResubmitted ? "Expense Resubmitted" : "New Expense Awaiting Review",
            wasResubmitted
                ? $"{expense.Employee?.FirstName} {expense.Employee?.LastName} resubmitted expense #{expense.Id}."
                : $"{expense.Employee?.FirstName} {expense.Employee?.LastName} submitted expense #{expense.Id}.",
            "Expense",
            $"/expenses/{expense.Id}");

        await _notifications.PublishDashboardEventAsync(
            ["Admin", "HR"],
            "expenses",
            "Expense",
            wasResubmitted ? "Resubmitted" : "Submitted");

        return Ok(new { message = "Expense submitted successfully.", expenseId = expense.Id, status = expense.Status.ToString() });
    }

    [HttpGet("{id:int}/attachments")]
    public async Task<IActionResult> GetAttachments(int id)
    {
        var expense = await _context.Expenses
            .Include(item => item.Attachments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        return Ok(expense.Attachments
            .OrderByDescending(attachment => attachment.UploadedAt)
            .Select(attachment => new
            {
                attachment.Id,
                attachment.ExpenseId,
                attachment.OriginalFileName,
                attachment.ContentType,
                attachment.FileSize,
                attachment.UploadedAt
            }));
    }

    [HttpPost("{id:int}/attachments")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10 * 1024 * 1024)]
    public async Task<IActionResult> UploadAttachment(int id, IFormFile file)
    {
        var expense = await _context.Expenses
            .Include(item => item.Attachments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (CurrentEmployeeId != expense.EmployeeId)
            return Forbid();
        if (expense.Status is not ExpenseStatus.Draft and
            not ExpenseStatus.MoreInformationRequired)
            return BadRequest(new { message = "Attachments can only be uploaded to draft or information-requested expenses." });

        if (file == null)
            return BadRequest(new { message = "A receipt file is required." });

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not ".pdf" and not ".jpg" and not ".jpeg" and not ".png")
            return BadRequest(new { message = "Only PDF, JPG, JPEG, and PNG files are allowed." });
        if (file.Length <= 0)
            return BadRequest(new { message = "The uploaded file is empty." });

        var maxFileSizeMB = _configuration.GetValue<int>("FileUpload:ExpenseMaxFileSizeMB", 5);
        if (maxFileSizeMB <= 0)
            maxFileSizeMB = 5;
        var maxFileSize = (long)maxFileSizeMB * 1024 * 1024;
        if (file.Length > maxFileSize)
            return BadRequest(new { message = $"Receipt file size cannot exceed {maxFileSizeMB} MB." });

        if (!await IsValidExpenseFile(file, extension))
            return BadRequest(new { message = "The uploaded file content does not match its PDF or image format." });

        var expenseFolder = _configuration["FileUpload:ExpenseFolder"] ?? "App_Data/ExpenseReceipts";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, expenseFolder));
        Directory.CreateDirectory(storageRoot);

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var storageKey = Path.Combine(expenseFolder.Replace("/", "\\"), storedFileName).Replace("\\", "/");
        var savedFilePath = Path.Combine(storageRoot, storedFileName);

        await using (var stream = new FileStream(savedFilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream);
        }

        var attachment = new ExpenseAttachment
        {
            ExpenseId = expense.Id,
            OriginalFileName = Path.GetFileName(file.FileName),
            StoredFileName = storedFileName,
            FilePath = storageKey,
            ContentType = file.ContentType,
            FileSize = file.Length,
            UploadedAt = DateTime.UtcNow
        };

        try
        {
            _context.ExpenseAttachments.Add(attachment);
            await _context.SaveChangesAsync();
        }
        catch
        {
            if (System.IO.File.Exists(savedFilePath))
                System.IO.File.Delete(savedFilePath);
            throw;
        }

        return Ok(new
        {
            message = "Receipt uploaded successfully.",
            attachmentId = attachment.Id,
            attachment.OriginalFileName,
            attachment.ContentType,
            attachment.FileSize,
            attachment.UploadedAt
        });
    }

    [HttpGet("attachments/{attachmentId:int}")]
    public async Task<IActionResult> DownloadAttachment(int attachmentId)
    {
        var attachment = await _context.ExpenseAttachments
            .Include(item => item.Expense)
            .FirstOrDefaultAsync(item => item.Id == attachmentId);
        if (attachment?.Expense == null)
            return NotFound(new { message = "Attachment not found." });
        if (!CanViewAll && CurrentEmployeeId != attachment.Expense.EmployeeId)
            return Forbid();

        var expenseFolder = _configuration["FileUpload:ExpenseFolder"] ?? "App_Data/ExpenseReceipts";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, expenseFolder));
        var storedFileName = Path.GetFileName(attachment.StoredFileName);
        var nameWithoutExtension = Path.GetFileNameWithoutExtension(storedFileName);
        var extension = Path.GetExtension(storedFileName).ToLowerInvariant();

        if (!Guid.TryParseExact(nameWithoutExtension, "N", out _) ||
            extension is not ".pdf" and not ".jpg" and not ".jpeg" and not ".png")
            return NotFound(new { message = "Attachment could not be found." });

        var filePath = Path.Combine(storageRoot, storedFileName);
        if (!System.IO.File.Exists(filePath))
            return NotFound(new { message = "Attachment file could not be found." });

        var contentType = extension switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => "application/octet-stream"
        };

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return File(stream, contentType, attachment.OriginalFileName);
    }

    [HttpDelete("attachments/{attachmentId:int}")]
    public async Task<IActionResult> DeleteAttachment(int attachmentId)
    {
        var attachment = await _context.ExpenseAttachments
            .Include(item => item.Expense)
            .FirstOrDefaultAsync(item => item.Id == attachmentId);
        if (attachment?.Expense == null)
            return NotFound(new { message = "Attachment not found." });
        if (CurrentEmployeeId != attachment.Expense.EmployeeId)
            return Forbid();
        if (attachment.Expense.Status is not ExpenseStatus.Draft and
            not ExpenseStatus.MoreInformationRequired)
            return BadRequest(new { message = "Attachments can only be deleted while the expense is editable." });

        var expenseFolder = _configuration["FileUpload:ExpenseFolder"] ?? "App_Data/ExpenseReceipts";
        var storageRoot = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, expenseFolder));
        var filePath = Path.Combine(storageRoot, Path.GetFileName(attachment.StoredFileName));

        _context.ExpenseAttachments.Remove(attachment);
        await _context.SaveChangesAsync();

        if (System.IO.File.Exists(filePath))
            System.IO.File.Delete(filePath);

        return Ok(new { message = "Receipt deleted successfully." });
    }

    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> CancelExpense(int id)
    {
        var expense = await _context.Expenses.FindAsync(id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (!CanViewAll && CurrentEmployeeId != expense.EmployeeId)
            return Forbid();

        if (expense.Status is ExpenseStatus.Approved or
            ExpenseStatus.PaymentPending or
            ExpenseStatus.PartiallyPaid or
            ExpenseStatus.Paid or
            ExpenseStatus.Rejected or
            ExpenseStatus.Cancelled)
            return BadRequest(new { message = "This expense cannot be cancelled in its current status." });

        try
        {
            _workflow.ValidateTransition(expense.Status, ExpenseStatus.Cancelled);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new { message = exception.Message });
        }

        expense.Status = ExpenseStatus.Cancelled;
        expense.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return Ok(new { message = "Expense cancelled successfully.", expenseId = expense.Id, status = expense.Status.ToString() });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteDraftExpense(int id)
    {
        var expense = await _context.Expenses
            .Include(item => item.Attachments)
            .Include(item => item.Approvals)
            .Include(item => item.Payments)
            .FirstOrDefaultAsync(item => item.Id == id);
        if (expense == null)
            return NotFound(new { message = "Expense not found." });
        if (CurrentEmployeeId != expense.EmployeeId)
            return Forbid();
        if (expense.Status != ExpenseStatus.Draft)
            return BadRequest(new { message = "Only draft expenses can be deleted." });
        if (expense.Approvals.Any() || expense.Payments.Any())
            return BadRequest(new { message = "Expense financial history prevents deletion." });

        _context.ExpenseAttachments.RemoveRange(expense.Attachments);
        _context.Expenses.Remove(expense);
        await _context.SaveChangesAsync();

        return Ok(new { message = "Draft expense deleted successfully." });
    }

    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories([FromQuery] bool includeInactive = false)
    {
        var query = _context.ExpenseCategories.AsQueryable();
        if (!includeInactive || !IsCategoryAdmin)
            query = query.Where(category => category.IsActive);

        var categories = await query
            .OrderBy(category => category.Name)
            .Select(category => new
            {
                category.Id,
                category.Name,
                category.Description,
                category.MaximumAllowedAmount,
                category.RequiresReceipt,
                category.IsActive,
                category.CreatedAt
            })
            .ToListAsync();

        return Ok(categories);
    }

    [HttpPost("categories")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateCategory(ExpenseCategoryDto dto)
    {
        var name = dto.Name.Trim();
        if (await _context.ExpenseCategories.AnyAsync(category => category.Name == name))
            return BadRequest(new { message = "An expense category with this name already exists." });

        var category = new ExpenseCategory
        {
            Name = name,
            Description = dto.Description.Trim(),
            MaximumAllowedAmount = dto.MaximumAllowedAmount,
            RequiresReceipt = dto.RequiresReceipt,
            IsActive = dto.IsActive,
            CreatedAt = DateTime.UtcNow
        };

        _context.ExpenseCategories.Add(category);
        await _context.SaveChangesAsync();

        return Created($"/api/Expense/categories/{category.Id}", new { message = "Expense category created.", categoryId = category.Id });
    }

    [HttpPut("categories/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateCategory(int id, ExpenseCategoryDto dto)
    {
        var category = await _context.ExpenseCategories.FindAsync(id);
        if (category == null)
            return NotFound(new { message = "Expense category not found." });

        var name = dto.Name.Trim();
        if (await _context.ExpenseCategories.AnyAsync(item => item.Id != id && item.Name == name))
            return BadRequest(new { message = "An expense category with this name already exists." });

        category.Name = name;
        category.Description = dto.Description.Trim();
        category.MaximumAllowedAmount = dto.MaximumAllowedAmount;
        category.RequiresReceipt = dto.RequiresReceipt;
        category.IsActive = dto.IsActive;

        await _context.SaveChangesAsync();
        return Ok(new { message = "Expense category updated.", categoryId = category.Id });
    }

    [HttpDelete("categories/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _context.ExpenseCategories.FindAsync(id);
        if (category == null)
            return NotFound(new { message = "Expense category not found." });

        var isUsed = await _context.Expenses.AnyAsync(expense => expense.CategoryId == id);
        if (isUsed)
        {
            category.IsActive = false;
            await _context.SaveChangesAsync();
            return Ok(new { message = "Expense category has been deactivated because it is in use." });
        }

        _context.ExpenseCategories.Remove(category);
        await _context.SaveChangesAsync();
        return Ok(new { message = "Expense category deleted successfully." });
    }

    private static async Task<bool> IsValidExpenseFile(IFormFile file, string extension)
    {
        await using var stream = file.OpenReadStream();
        var header = new byte[8];
        var bytesRead = await stream.ReadAsync(header, 0, header.Length);

        if (extension == ".pdf")
        {
            return bytesRead >= 5 &&
                   header[0] == 0x25 &&
                   header[1] == 0x50 &&
                   header[2] == 0x44 &&
                   header[3] == 0x46 &&
                   header[4] == 0x2D;
        }

        if (extension is ".jpg" or ".jpeg")
        {
            return bytesRead >= 3 &&
                   header[0] == 0xFF &&
                   header[1] == 0xD8 &&
                   header[2] == 0xFF;
        }

        if (extension == ".png")
        {
            byte[] pngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            return bytesRead == header.Length && header.SequenceEqual(pngSignature);
        }

        return false;
    }

    private string? ValidateExpenseData(ExpenseCreateDto dto, ExpenseCategory category)
    {
        if (dto.Amount <= 0m)
            return "Expense amount must be greater than zero.";
        if (dto.ExpenseDate == default)
            return "Expense date is required.";
        if (dto.ExpenseDate.Date > DateTime.UtcNow.Date)
            return "Expense date cannot be in the future.";
        if (category.MaximumAllowedAmount.HasValue &&
            dto.Amount > category.MaximumAllowedAmount.Value)
            return $"Expense amount cannot exceed the category limit of {category.MaximumAllowedAmount.Value:0.00}.";
        return null;
    }

    private IActionResult BadForbidAccountLink()
    {
        return StatusCode(StatusCodes.Status403Forbidden, new
        {
            message = "Your account is not linked to an employee record."
        });
    }
}
