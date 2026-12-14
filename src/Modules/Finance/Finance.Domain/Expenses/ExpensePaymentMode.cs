namespace Finance.Domain.Expenses;

/// <summary>Determines whether posting settles directly through Cash/Bank or accrues via Accounts Payable.</summary>
public enum ExpensePaymentMode
{
    PaidImmediately = 1,
    DeferredPayable = 2,
}
