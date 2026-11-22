using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.DiscountRule;

/// <summary>DiscountRule repository implementation.</summary>
/// <summary>
/// Represents the DiscountRuleRepository type.
/// </summary>
public class DiscountRuleRepository : Repository<Entity, Guid>, IDiscountRuleRepository
{
    public DiscountRuleRepository(CatalogPricingDbContext context)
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
