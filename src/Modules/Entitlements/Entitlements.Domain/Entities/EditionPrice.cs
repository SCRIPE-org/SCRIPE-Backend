using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Core.Domain.Enums;

namespace Entitlements.Domain.Entities;

/// <summary>
/// Multi-currency pricing for editions.
/// One edition can have different prices for different currencies and billing cycles.
/// Composite uniqueness: (EditionId, Currency, BillingCycle).
///
/// Example rows for "Enterprise" edition:
///   (Enterprise, USD, Monthly,  1000.00)
///   (Enterprise, USD, Yearly,  10000.00)  ← 2 months free vs monthly
///   (Enterprise, EUR, Monthly,   950.00)
///   (Enterprise, EGP, Monthly, 50000.00)
///
/// Free editions have NO EditionPrice records (absence = free).
/// Currencies without explicit records are auto-converted from USD at live rates.
/// </summary>
public class EditionPrice : AuditableEntity<Guid>
{
    /// <summary>The edition this price belongs to.</summary>
    public Guid EditionId { get; set; }

    /// <summary>Currency for this price.</summary>
    public Currency Currency { get; set; }

    /// <summary>Billing cycle this price applies to.</summary>
    public BillingCycle BillingCycle { get; set; }

    /// <summary>Price amount in the specified currency.</summary>
    [Column(TypeName = "decimal(18,2)")]
    [Range(0, 999_999_999)]
    public decimal Amount { get; set; }

    // ── Stripe Catalog Sync ──

    /// <summary>
    /// Stripe Price ID after catalog sync (e.g. "price_Xxx").
    /// Null until synced. One Stripe Price per (EditionId, Currency, BillingCycle).
    /// Price changes archive-and-create: old StripePriceId set to inactive, new one stored here.
    /// Lifetime prices are never synced and keep this null.
    /// </summary>
    [MaxLength(255)]
    public string? StripePriceId { get; set; }

    // ── Navigation ──
    public virtual Edition Edition { get; set; } = null!;
}
