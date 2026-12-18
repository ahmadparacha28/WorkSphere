namespace WorkSphere.Api.Models;

public class Expense
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public int CategoryId { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "USD";
    public DateTime ExpenseDate { get; set; }
    public DateTime? SubmissionDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public string BusinessPurpose { get; set; } = string.Empty;
    public string MerchantName { get; set; } = string.Empty;
    public ExpenseStatus Status { get; set; } = ExpenseStatus.Draft;
    public string? RejectionReason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Employee? Employee { get; set; }
    public ExpenseCategory? Category { get; set; }
    public ICollection<ExpenseAttachment> Attachments { get; set; } = new List<ExpenseAttachment>();
    public ICollection<ExpenseApproval> Approvals { get; set; } = new List<ExpenseApproval>();
    public ICollection<ExpensePayment> Payments { get; set; } = new List<ExpensePayment>();
}
