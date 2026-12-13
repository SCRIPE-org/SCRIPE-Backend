namespace Finance.Domain.Accounting;

/// <summary>Reasons journal amounts fail the balancing rules.</summary>
public enum JournalBalanceError
{
    None,
    InsufficientLines,
    InvalidLine,
    AmountOverflow,
    Unbalanced,
}
