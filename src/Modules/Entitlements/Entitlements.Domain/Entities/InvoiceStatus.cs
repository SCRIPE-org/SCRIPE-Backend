namespace Entitlements.Domain.Entities;

/// <summary>Lifecycle status of an invoice.</summary>
/// <summary>
/// Represents the InvoiceStatus type.
/// </summary>
public enum InvoiceStatus
{
    /// <summary>Invoice created but not yet finalized.</summary>
    Draft = 0,

    /// <summary>Invoice finalized and awaiting payment.</summary>
    Pending = 1,

    /// <summary>Payment received and confirmed.</summary>
    Paid = 2,

    /// <summary>Invoice voided (canceled before payment).</summary>
    Void = 3,

    /// <summary>Payment was refunded (partially or fully).</summary>
    Refunded = 4,

    /// <summary>Invoice is overdue (past due date, not yet paid).</summary>
    Overdue = 5,
}
