using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.CatalogItem;

/// <summary>CatalogItem repository implementation.</summary>
/// <summary>
/// Represents the CatalogItemRepository type.
/// </summary>
public class CatalogItemRepository : Repository<Entity, Guid>, ICatalogItemRepository
{
    public CatalogItemRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<bool> CodeExistsAsync(string code, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.Code == code, ct);
}
