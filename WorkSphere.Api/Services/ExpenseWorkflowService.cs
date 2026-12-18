using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public sealed class ExpenseWorkflowService : IExpenseWorkflowService
{
    private static readonly IReadOnlyDictionary<ExpenseStatus, HashSet<ExpenseStatus>> AllowedTransitions =
        new Dictionary<ExpenseStatus, HashSet<ExpenseStatus>>
        {
            [ExpenseStatus.Draft] = [ExpenseStatus.Submitted, ExpenseStatus.Cancelled],
            [ExpenseStatus.Submitted] = [ExpenseStatus.UnderReview, ExpenseStatus.Cancelled],
            [ExpenseStatus.UnderReview] = [ExpenseStatus.Approved, ExpenseStatus.Rejected, ExpenseStatus.MoreInformationRequired],
            [ExpenseStatus.MoreInformationRequired] = [ExpenseStatus.Submitted, ExpenseStatus.Cancelled],
            [ExpenseStatus.Approved] = [ExpenseStatus.PaymentPending, ExpenseStatus.Cancelled],
            [ExpenseStatus.PaymentPending] = [ExpenseStatus.PartiallyPaid, ExpenseStatus.Paid],
            [ExpenseStatus.PartiallyPaid] = [ExpenseStatus.Paid],
            [ExpenseStatus.Paid] = [],
            [ExpenseStatus.Rejected] = [],
            [ExpenseStatus.Cancelled] = []
        };

    public void ValidateTransition(ExpenseStatus current, ExpenseStatus next)
    {
        if (!AllowedTransitions.TryGetValue(current, out var allowed) || !allowed.Contains(next))
            throw new InvalidOperationException($"Expense status transition from {current} to {next} is not allowed.");
    }

    public void ValidateEditable(Expense expense, bool allowMoreInformation = false)
    {
        var eligible = expense.Status == ExpenseStatus.Draft ||
            (allowMoreInformation && expense.Status == ExpenseStatus.MoreInformationRequired);

        if (!eligible)
            throw new InvalidOperationException("This expense cannot be edited in its current status.");
    }

    public decimal GetRemainingBalance(Expense expense)
    {
        var paid = expense.Payments?.Sum(payment => payment.AmountPaid) ?? 0m;
        return expense.Amount - paid;
    }

    public void ValidatePayment(Expense expense, decimal amountPaid)
    {
        if (expense.Status != ExpenseStatus.Approved &&
            expense.Status != ExpenseStatus.PaymentPending &&
            expense.Status != ExpenseStatus.PartiallyPaid)
            throw new InvalidOperationException("Only approved expenses can be paid.");

        if (amountPaid <= 0m)
            throw new InvalidOperationException("Payment amount must be greater than zero.");

        var remaining = GetRemainingBalance(expense);
        if (amountPaid > remaining)
            throw new InvalidOperationException("Payment amount cannot exceed the remaining approved balance.");

        if (expense.Status == ExpenseStatus.Paid)
            throw new InvalidOperationException("Paid expenses cannot receive further payments.");
    }
}
