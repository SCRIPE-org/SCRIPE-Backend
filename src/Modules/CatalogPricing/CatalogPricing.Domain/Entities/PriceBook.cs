using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A named collection of prices (Architecture Map §4.3), e.g. "Standard 2026" or "Weekend Rates".
/// A <see cref="PriceBook"/> itself carries no prices — every price lives on a <see cref="PriceEntry"/>
/// within one of its immutable, effective-dated <see cref="PriceBookVersion"/> rows.
/// </summary>
public class PriceBook : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    public string Name { get; set; } = null!;

    /// <summary>Short code. Unique per tenant.</summary>
    public string Code { get; set; } = null!;

    public string? Description { get; set; }

    /// <summary>ISO 4217 default currency for entries in this book's versions.</summary>
    public string DefaultCurrencyCode { get; set; } = null!;

    public PriceBookStatus Status { get; set; } = PriceBookStatus.Active;
}
