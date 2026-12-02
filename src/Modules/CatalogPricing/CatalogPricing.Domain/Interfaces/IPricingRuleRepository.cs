using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PricingRule;

/// <summary>PricingRule repository interface.</summary>
/// <summary>
/// Represents the IPricingRuleRepository type.
/// </summary>
public interface IPricingRuleRepository : IRepository<Entity, Guid>
{
    /// <summary>Pricing rules configured for a given offering, priority descending — the order a
    /// future Application handler evaluates candidates in.</summary>
    Task<IReadOnlyList<Entity>> GetByOfferingIdAsync(
        Guid offeringId,
        CancellationToken ct = default
    );
}
