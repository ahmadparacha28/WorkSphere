namespace WorkSphere.Api.Models;

public class ExpensePayment
{
    public int Id { get; set; }
    public int ExpenseId { get; set; }
    public int ProcessedByEmployeeId { get; set; }
    public decimal AmountPaid { get; set; }
    public DateTime PaymentDate { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? TransactionReference { get; set; }
    public string PaymentNotes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Expense? Expense { get; set; }
    public Employee? ProcessedByEmployee { get; set; }
}
