using Core.Infrastructure.Persistence;
using CatalogPricing.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CatalogPricing.Infrastructure.Persistence.Repositories;

using Entity = CatalogPricing.Domain.Entities.PriceBook;

/// <summary>PriceBook repository implementation.</summary>
/// <summary>
/// Represents the PriceBookRepository type.
/// </summary>
public class PriceBookRepository : Repository<Entity, Guid>, IPriceBookRepository
{
    public PriceBookRepository(CatalogPricingDbContext context)
        : base(context) { }

    public async Task<bool> CodeExistsAsync(string code, CancellationToken ct = default) =>
        await AsNoTracking().AnyAsync(e => e.Code == code, ct);
}
