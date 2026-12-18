using WorkSphere.Api.Models;
using WorkSphere.Api.Services;

namespace WorkSphere.Api.Tests;

public class ExpenseWorkflowServiceTests
{
    private readonly ExpenseWorkflowService _workflow = new();

    [Fact]
    public void DraftCanBeSubmitted()
    {
        _workflow.ValidateTransition(ExpenseStatus.Draft, ExpenseStatus.Submitted);
    }

    [Fact]
    public void PaidExpenseCannotBeSubmittedAgain()
    {
        Assert.Throws<InvalidOperationException>(() =>
            _workflow.ValidateTransition(ExpenseStatus.Paid, ExpenseStatus.Submitted));
    }

    [Fact]
    public void PaidExpenseCannotBeEdited()
    {
        var expense = new Expense { Status = ExpenseStatus.Paid };
        Assert.Throws<InvalidOperationException>(() =>
            _workflow.ValidateEditable(expense));
    }

    [Fact]
    public void PaymentCannotExceedRemainingBalance()
    {
        var expense = new Expense
        {
            Amount = 100m,
            Status = ExpenseStatus.PaymentPending,
            Payments =
            [
                new ExpensePayment { AmountPaid = 60m }
            ]
        };

        Assert.Throws<InvalidOperationException>(() =>
            _workflow.ValidatePayment(expense, 50m));
    }

    [Fact]
    public void PartialPaymentWithinBalanceIsAccepted()
    {
        var expense = new Expense
        {
            Amount = 100m,
            Status = ExpenseStatus.PaymentPending,
            Payments =
            [
                new ExpensePayment { AmountPaid = 40m }
            ]
        };

        _workflow.ValidatePayment(expense, 30m);
        Assert.Equal(60m, _workflow.GetRemainingBalance(expense));
    }
}
