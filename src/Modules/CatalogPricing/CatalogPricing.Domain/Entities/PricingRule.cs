using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Entities;

/// <summary>
/// A conditional, site/resource-scoped pricing rule (Architecture Map §4.3:
/// <c>Priority</c>, <c>ConditionJson</c>, <c>CalculationType</c>, <c>StackingPolicy</c>). Mirrors
/// <c>CandidatePricingRule</c> in <c>CatalogPricing.Domain.PricingEngine</c> — Tier 3 (Architecture
/// Map §8 precedence step 4, "Site/resource price book rule"), which wins over the plain
/// <see cref="PriceEntry"/> default but loses to an active <see cref="CustomerAgreementRate"/>.
/// </summary>
public class PricingRule : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Same-module reference to the offering this rule can price.</summary>
    public Guid OfferingId { get; set; }

    /// <summary>Evaluation order among applicable rules for the same offering — higher wins. Matches
    /// <c>CandidatePricingRule.Priority</c>'s exact semantics.</summary>
    public int Priority { get; set; }

    /// <summary>Arbitrary condition data (e.g. time band, day-of-week, resource scope) this rule
    /// requires to match. No schema exists yet in the required reading — evaluating this JSON
    /// against a request is future Application-layer work (mirrors <c>CandidatePricingRule</c>'s own
    /// doc comment: "arbitrary condition-data evaluation is out of this slice's scope").</summary>
    public string ConditionJson { get; set; } = null!;

    public CalculationType CalculationType { get; set; } = CalculationType.FixedPrice;

    public StackingPolicy StackingPolicy { get; set; } = StackingPolicy.Exclusive;

    /// <summary>The rule's own resolved price when it wins. Matches
    /// <c>CandidatePricingRule.UnitPrice</c>.</summary>
    public decimal UnitPrice { get; set; }

    /// <summary>ISO 4217 currency this price is denominated in.</summary>
    public string CurrencyCode { get; set; } = null!;

    public DateTime EffectiveFromUtc { get; set; }

    /// <summary>Null means open-ended (still effective).</summary>
    public DateTime? EffectiveToUtc { get; set; }
}
