using Core.Domain.Abstractions;
using CatalogPricing.Domain.Entities;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.PricingRule;

/// <summary>PricingRule repository interface.</summary>
/// <summary>
/// Represents the IPricingRuleRepository type.
/// </summary>
public interface IPricingRuleRepository : IRepository<Entity, Guid>
{
    /// <summary>Pricing rules configured for a given offering, priority descending â€” the order a
    /// future Application handler evaluates candidates in.</summary>
    Task<IReadOnlyList<Entity>> GetByOfferingIdAsync(Guid offeringId, CancellationToken ct = default);
}
