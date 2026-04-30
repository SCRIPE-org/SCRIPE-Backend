namespace Entitlements.Domain.Entities;

/// <summary>
/// Lifecycle status of a CommissionLedgerEntry.
/// </summary>
public enum CommissionLedgerStatus
{
    /// <summary>Recorded but not yet included in a commission invoice. Awaiting monthly/threshold rollup.</summary>
    Unbilled = 0,

    /// <summary>Included in a CommissionInvoice. Awaiting payment of the invoice.</summary>
    Invoiced = 1,

    /// <summary>Commission successfully collected. The CommissionInvoice was paid.</summary>
    Paid = 2,

    /// <summary>Admin explicitly waived this commission (e.g. refunded payment, goodwill gesture).</summary>
    Waived = 3,

    /// <summary>Bad debt — invoice was not paid after all retries and grace period. Tenant suspended.</summary>
    WriteOff = 4,
}

/// <summary>
/// Lifecycle status of a CommissionInvoice (the monthly rollup invoice sent to a tenant).
/// </summary>
public enum CommissionInvoiceStatus
{
    /// <summary>Being assembled during the rollup job. Not yet visible to tenant.</summary>
    Draft = 0,

    /// <summary>Finalized. Auto-charge attempted or scheduled. Tenant is notified.</summary>
    Pending = 1,

    /// <summary>Successfully charged. All ledger entries marked as Paid.</summary>
    Paid = 2,

    /// <summary>Auto-charge failed all retry attempts. Past due date. Tenant access at risk.</summary>
    Overdue = 3,

    /// <summary>Super admin manually waived this invoice. All entries marked as Waived.</summary>
    Waived = 4,
}
