namespace Finance.Domain.Entities;

/// <summary>
/// Represents the InvoiceStatus type.
/// </summary>
public enum InvoiceStatus
{
    Draft = 0,
    Issued = 1,
    PartiallyPaid = 2,
    Paid = 3,
    Voided = 4,

    /// <summary>Collected amount exceeds the corrected receivable; refund remains explicit.</summary>
    CreditBalance = 5,
}
