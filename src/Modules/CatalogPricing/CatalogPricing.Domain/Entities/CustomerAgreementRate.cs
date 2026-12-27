using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// An explicit, negotiated per-offering rate for a specific contact (Architecture Map §4.3). Mirrors
/// <c>CandidateAgreementRate</c> in <c>CatalogPricing.Domain.PricingEngine</c> — Tier 1 (highest
/// precedence, Architecture Map §8 precedence steps 1-2), wins over everything else including
/// discounts. <see cref="ContactId"/> is a cross-module <c>Contacts</c> reference (bare id, no FK).
/// <see cref="AgreementId"/> is a cross-module reference to <c>FacilityOperations.BookingAgreement</c>
/// (Architecture Map §3 aggregate layering: "FacilityOperations.BookingAgreement ├─ ... ├─
/// CatalogPricing.CustomerAgreementRate (reference)") — nullable because a negotiated rate does not
/// strictly require a formal agreement contract to exist.
/// </summary>
public class CustomerAgreementRate : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the offering this negotiated rate applies to.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Cross-module id (Contacts <c>ContactId</c>) — the contact this rate was negotiated
    /// with. Indexed, never FK'd.</summary>
    public Guid ContactId { get; set; }

    /// <summary>Cross-module id (<c>FacilityOperations.BookingAgreement</c>) — the commercial
    /// agreement this rate was negotiated under, when one exists. Indexed, never FK'd.</summary>
    public Guid? AgreementId { get; set; }

    /// <summary>The fully negotiated per-unit price. When this tier wins, it is used as-is — no
    /// discount is layered on top (matches <c>CandidateAgreementRate</c>'s own semantics).</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>ISO 4217 currency this rate is denominated in.</summary>
    public string CurrencyCode { get; set; } = null!;

    public DateTime EffectiveFromUtc { get; set; }

    /// <summary>Null means open-ended (still effective).</summary>
    public DateTime? EffectiveToUtc { get; set; }
}
