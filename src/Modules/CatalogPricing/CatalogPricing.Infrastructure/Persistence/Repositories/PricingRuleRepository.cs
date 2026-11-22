using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PricingRule;

/// <summary>PricingRule repository implementation.</summary>
/// <summary>
/// Represents the PricingRuleRepository type.
/// </summary>
public class PricingRuleRepository : Repository<Entity, Guid>, IPricingRuleRepository
{
    public PricingRuleRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByOfferingIdAsync(
        Guid offeringId,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.OfferingId == offeringId)
            .OrderByDescending(e => e.Priority)
            .ToListAsync(ct);
}
