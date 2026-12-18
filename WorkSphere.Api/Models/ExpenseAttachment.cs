namespace WorkSphere.Api.Models;

public class ExpenseAttachment
{
    public int Id { get; set; }
    public int ExpenseId { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Expense? Expense { get; set; }
}
