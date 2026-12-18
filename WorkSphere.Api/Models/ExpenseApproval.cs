namespace WorkSphere.Api.Models;

public class ExpenseApproval
{
    public int Id { get; set; }
    public int ExpenseId { get; set; }
    public int ReviewerEmployeeId { get; set; }
    public int ApprovalLevel { get; set; } = 1;
    public ExpenseApprovalDecision Decision { get; set; }
    public string Comments { get; set; } = string.Empty;
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Expense? Expense { get; set; }
    public Employee? ReviewerEmployee { get; set; }
}

public enum ExpenseApprovalDecision
{
    Approved,
    Rejected,
    MoreInformationRequired
}
