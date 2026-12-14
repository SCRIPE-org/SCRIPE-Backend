namespace Finance.Domain.Expenses;

/// <summary>Approval and accounting posting lifecycle stage of a company operating expense.</summary>
public enum ExpenseStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    Rejected = 4,
    Posted = 5,
    Cancelled = 6,
}
