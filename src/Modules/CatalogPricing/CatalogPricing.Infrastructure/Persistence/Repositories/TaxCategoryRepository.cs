using CatalogPricing.Domain.Interfaces;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.TaxCategory;

/// <summary>TaxCategory repository implementation.</summary>
/// <summary>
/// Represents the TaxCategoryRepository type.
/// </summary>
public class TaxCategoryRepository : Repository<Entity, Guid>, ITaxCategoryRepository
{
    public TaxCategoryRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<bool> CodeExistsAsync(string code, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.Code == code, ct);
}
