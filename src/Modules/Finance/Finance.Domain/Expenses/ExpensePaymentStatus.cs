namespace Finance.Domain.Expenses;

/// <summary>Financial settlement posture of an operating expense.</summary>
public enum ExpensePaymentStatus
{
    Pending = 0,
    Outstanding = 1,
    Paid = 2,
}
