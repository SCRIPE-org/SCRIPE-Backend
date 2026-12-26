using Marketplace.Domain.Enums;

namespace Marketplace.Domain.Entities;

/// <summary>
/// Records a revenue-sharing payout to a developer for a specific period.
/// Payouts are calculated from purchase commissions and transferred to the
/// developer's Stripe Connect account.
/// </summary>
public class DeveloperPayout : AuditableEntity<Guid>
{
    /// <summary>Foreign key to the developer receiving this payout.</summary>
    public Guid DeveloperProfileId { get; set; }

    /// <summary>Total revenue collected from purchases for this period, before commission.</summary>
    public decimal GrossAmount { get; set; }

    /// <summary>Commission rate applied at creation time (0.00-1.00, e.g. 0.20 for 20%).</summary>
    public decimal CommissionRate { get; set; }

    /// <summary>Platform's commission cut (GrossAmount * CommissionRate).</summary>
    public decimal CommissionAmount { get; set; }

    /// <summary>Net payout amount after platform commission deduction (GrossAmount - CommissionAmount).</summary>
    public decimal Amount { get; set; }

    /// <summary>ISO 4217 currency code (e.g., "USD").</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Start date of the payout period (inclusive).</summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>End date of the payout period (inclusive).</summary>
    public DateTime PeriodEnd { get; set; }

    /// <summary>Current payout status (Pending, Processing, Paid, Failed).</summary>
    public PayoutStatus Status { get; set; }

    /// <summary>Stripe Transfer ID for reconciliation (empty until transfer is initiated).</summary>
    [Core.Domain.Abstractions.AuditRedacted]
    public string StripeTransferId { get; set; } = string.Empty;

    /// <summary>
    /// Optimistic-concurrency token. Regenerated on every status transition so that
    /// concurrent Pending → Processing claims race on the database write itself: only
    /// the first writer's UPDATE (which still matches the row's current stamp) succeeds;
    /// the second is rejected by the ORM with a concurrency-conflict exception instead of
    /// both callers driving the same payout through to Paid.
    /// </summary>
    public Guid ConcurrencyStamp { get; set; }

    // ── Navigation Properties ──

    /// <summary>The developer profile receiving this payout.</summary>
    public virtual DeveloperProfile DeveloperProfile { get; set; } = default!;
}
