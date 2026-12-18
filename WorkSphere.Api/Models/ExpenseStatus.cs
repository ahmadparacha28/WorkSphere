namespace WorkSphere.Api.Models;

public enum ExpenseStatus
{
    Draft,
    Submitted,
    UnderReview,
    MoreInformationRequired,
    Approved,
    Rejected,
    PaymentPending,
    PartiallyPaid,
    Paid,
    Cancelled
}
