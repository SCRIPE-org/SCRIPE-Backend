using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A calculated, expiring price quotation (Architecture Map §4.3: <c>QuoteNumber</c>, currency,
/// subtotal/discount/tax/total, <c>ExpiresAtUtc</c>, <c>Status</c>). Persisted counterpart of the
/// pure engine's <c>PricingRequest</c> (what was priced) plus its <c>PriceCalculation</c> result
/// (what it cost) — mapping between the two is future Application-layer work
/// (<c>CalculateQuoteCommand</c>, explicitly out of this work package's scope). Per Decision
/// Register D-22, a quote does not itself reserve resource capacity or a quota slot — the booking
/// hold is the entitlement boundary, not the quote.
/// </summary>
public class PriceQuote : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Operator/customer-facing human-readable identifier. Unique per tenant.</summary>
    public string QuoteNumber { get; set; } = null!;

    /// <summary>Client idempotency key for the persisted quote calculation. Nullable only for
    /// historic rows created before this operational path existed; new quotes always carry it.</summary>
    public string? CalculationIdempotencyKey { get; set; }

    /// <summary>Same-module reference to the offering priced.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Cross-module RSB resource id used when this quote was calculated. This remains
    /// an opaque identifier, never a foreign key, so a quote cannot later be bound to a different
    /// resource after rental-offering configuration changes.</summary>
    public Guid? SchedulableResourceId { get; set; }

    /// <summary>Cross-module id (Contacts <c>ContactId</c>) — who the quote was calculated for.
    /// Indexed, never FK'd.</summary>
    public Guid ContactId { get; set; }

    /// <summary>The billable unit count this quote was calculated for (matches
    /// <c>PricingRequest.Quantity</c>). Must be &gt;= 1.</summary>
    public int Quantity { get; set; } = 1;

    /// <summary>Half-open UTC interval start this quote was calculated for (matches
    /// <c>PricingRequest.Interval</c>).</summary>
    public DateTime RequestedStartUtc { get; set; }

    /// <summary>Half-open UTC interval end this quote was calculated for.</summary>
    public DateTime RequestedEndUtc { get; set; }

    /// <summary>ISO 4217 currency this quote is denominated in.</summary>
    public string CurrencyCode { get; set; } = null!;

    /// <summary>Resolved base amount before discounts, taxes, and rounding.</summary>
    public decimal SubtotalAmount { get; set; }

    /// <summary>Total reduction from applied discounts (a non-negative amount).</summary>
    public decimal DiscountAmount { get; set; }

    /// <summary>Total tax amount.</summary>
    public decimal TaxAmount { get; set; }

    /// <summary>Deterministic rounding adjustment applied to reach <see cref="GrandTotal"/> (may be
    /// negative). Architecture Map §8: "Currency minor-unit rules and deterministic rounding are
    /// mandatory."</summary>
    public decimal RoundingAdjustment { get; set; }

    /// <summary>SubtotalAmount − DiscountAmount + TaxAmount + RoundingAdjustment.</summary>
    public decimal GrandTotal { get; set; }

    public PriceQuoteStatus Status { get; set; } = PriceQuoteStatus.Active;

    public DateTime ExpiresAtUtc { get; set; }

    public Guid? BranchId { get; set; }

    public Guid? SiteId { get; set; }

    public Guid? DepartmentId { get; set; }

    public Guid? FacilityResourceProfileId { get; set; }

    /// <summary>Canonical entity-type key registered in <c>IEntityTypeRegistry</c> for polymorphic source provenance.</summary>
    public string? SourceEntityTypeKey { get; set; }

    public Guid? SourceEntityId { get; set; }
}
