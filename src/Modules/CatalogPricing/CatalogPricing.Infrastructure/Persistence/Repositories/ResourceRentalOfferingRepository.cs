using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.ResourceRentalOffering;

/// <summary>ResourceRentalOffering repository implementation.</summary>
/// <summary>
/// Represents the ResourceRentalOfferingRepository type.
/// </summary>
public class ResourceRentalOfferingRepository
    : Repository<Entity, Guid>,
        IResourceRentalOfferingRepository
{
    public ResourceRentalOfferingRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<Entity?> GetByOfferingIdAsync(
        Guid offeringId,
        CancellationToken ct = default
    ) => await AsNoTracking().FirstOrDefaultAsync(e => e.OfferingId == offeringId, ct);

    public async Task<IReadOnlyList<Entity>> GetByResourceIdAsync(
        Guid resourceId,
        CancellationToken ct = default
    ) => await AsNoTracking().Where(e => e.ResourceId == resourceId).ToListAsync(ct);

    public async Task<IReadOnlyList<Entity>> GetByResourceIdForUpdateAsync(
        Guid resourceId,
        CancellationToken ct = default
    ) => await AsQueryable().Where(e => e.ResourceId == resourceId).ToListAsync(ct);

    public async Task<IReadOnlyList<Entity>> GetByOfferingIdsAsync(
        IReadOnlyCollection<Guid> offeringIds,
        CancellationToken ct = default
    )
    {
        var distinct = offeringIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinct.Length == 0)
            return [];

        return await AsNoTracking()
            .Where(e => !e.IsDeleted && distinct.Contains(e.OfferingId))
            .ToListAsync(ct);
    }
}
