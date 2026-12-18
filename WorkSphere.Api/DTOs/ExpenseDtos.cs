using System.ComponentModel.DataAnnotations;
using WorkSphere.Api.Models;

namespace WorkSphere.Api.DTOs;

public class ExpenseCreateDto
{
    [Required]
    public int CategoryId { get; set; }

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335")]
    public decimal Amount { get; set; }

    [Required]
    [RegularExpression("^[A-Z]{3}$", ErrorMessage = "Currency must be a three-letter ISO code.")]
    public string Currency { get; set; } = "USD";

    [Required]
    public DateTime ExpenseDate { get; set; }

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string BusinessPurpose { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string MerchantName { get; set; } = string.Empty;
}

public class ExpenseUpdateDto : ExpenseCreateDto
{
}

public class ExpenseDecisionDto
{
    [StringLength(2000)]
    public string Comments { get; set; } = string.Empty;
}

public class ExpenseRejectDto : ExpenseDecisionDto
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string RejectionReason { get; set; } = string.Empty;
}

public class ExpensePaymentDto
{
    [Range(typeof(decimal), "0.01", "79228162514264337593543950335")]
    public decimal AmountPaid { get; set; }

    [Required]
    public DateTime PaymentDate { get; set; }

    [Required]
    [RegularExpression("^(Bank Transfer|Cash|Other)$")]
    public string PaymentMethod { get; set; } = string.Empty;

    [StringLength(200)]
    public string? TransactionReference { get; set; }

    [StringLength(2000)]
    public string PaymentNotes { get; set; } = string.Empty;
}

public class ExpenseCategoryDto
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string Description { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.01", "79228162514264337593543950335")]
    public decimal? MaximumAllowedAmount { get; set; }

    public bool RequiresReceipt { get; set; }
    public bool IsActive { get; set; } = true;
}
