namespace CatalogPricing.Domain.Entities;

/// <summary>
/// Coarse category of a <see cref="PriceQuoteLine"/>, sufficient for rendering a customer-facing
/// breakdown panel. Deliberately coarser than the pure engine's per-candidate
/// <c>PricingTraceEntry</c> (which exists for audit/diagnostic purposes, not customer display) —
/// no journey in the required reading specifies the exact line-item taxonomy a quote breakdown
/// needs, so this is a work-package judgment call in the same spirit as the sibling engine's
/// disclosed <c>StackingPolicy</c>/rounding-mode calls. Explicit integer values per architecture
/// rule BE-026.
/// </summary>
public enum PriceQuoteLineType
{
    /// <summary>The resolved base charge (from an agreement rate, pricing rule, or price book
    /// entry) before adjustments.</summary>
    BaseCharge = 0,

    /// <summary>A reduction from an applied <see cref="DiscountRule"/> (negative amount).</summary>
    Discount = 1,

    /// <summary>A tax amount from an applied <see cref="TaxCategory"/>.</summary>
    Tax = 2,

    /// <summary>The deterministic rounding adjustment (Architecture Map §8).</summary>
    RoundingAdjustment = 3,

    /// <summary>An add-on or supplementary fee (Architecture Map §8's <c>AddOnAmounts</c>).</summary>
    Fee = 4,

    /// <summary>Explicit, auditable operator adjustment. It never replaces calculated lines.</summary>
    ManualAdjustment = 5,
}
