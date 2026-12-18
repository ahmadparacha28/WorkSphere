using WorkSphere.Api.Models;

namespace WorkSphere.Api.Services;

public interface IExpenseWorkflowService
{
    void ValidateTransition(ExpenseStatus current, ExpenseStatus next);
    void ValidateEditable(Expense expense, bool allowMoreInformation = false);
    void ValidatePayment(Expense expense, decimal amountPaid);
    decimal GetRemainingBalance(Expense expense);
}
