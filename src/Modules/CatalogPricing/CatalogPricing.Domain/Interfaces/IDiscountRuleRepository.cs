using CatalogPricing.Domain.Entities;
using Core.Domain.Abstractions;

namespace CatalogPricing.Domain.Interfaces;

using Entity = Entities.DiscountRule;

/// <summary>DiscountRule repository interface.</summary>
/// <summary>
/// Represents the IDiscountRuleRepository type.
/// </summary>
public interface IDiscountRuleRepository : IRepository<Entity, Guid>
{
    /// <summary>Discount rules configured for a given offering, priority descending.</summary>
    Task<IReadOnlyList<Entity>> GetByOfferingIdAsync(
        Guid offeringId,
        CancellationToken ct = default
    );
}
