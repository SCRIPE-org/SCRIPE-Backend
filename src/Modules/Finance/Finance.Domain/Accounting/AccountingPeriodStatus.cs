namespace Finance.Domain.Accounting;

/// <summary>Lifecycle status controlling posting eligibility for an accounting period.</summary>
public enum AccountingPeriodStatus
{
    Open = 1,
    Closed = 2,
    Locked = 3,
}
