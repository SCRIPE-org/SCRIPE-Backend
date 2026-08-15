using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// One line of a <see cref="PriceQuote"/>'s customer-facing breakdown (Architecture Map §4.3).
/// Populating these from a calculated <c>PriceCalculation.Trace</c> is future Application-layer
/// work (<c>CalculateQuoteCommand</c>), explicitly out of this work package's scope.
/// </summary>
public class PriceQuoteLine : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the owning quote.</summary>
    public Guid PriceQuoteId { get; set; }

    /// <summary>Human-readable explanation, e.g. "Base rate: Court A, 2 hours" or "Weekend
    /// discount" — never a generic label (matches <c>PricingTraceEntry.Reason</c>'s own
    /// "never a generic 'rejected' string" discipline).</summary>
    public string Description { get; set; } = null!;

    public PriceQuoteLineType LineType { get; set; }

    /// <summary>Signed amount — positive for charges/fees, negative for discounts.</summary>
    public decimal Amount { get; set; }

    /// <summary>Display order within the quote.</summary>
    public int SortOrder { get; set; }
}
