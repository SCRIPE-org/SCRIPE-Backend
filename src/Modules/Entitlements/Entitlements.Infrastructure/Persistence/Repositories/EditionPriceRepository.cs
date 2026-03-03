using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EditionPrice repository — manages multi-currency pricing for editions.
/// </summary>
public class EditionPriceRepository : IEditionPriceRepository
{
    private readonly EntitlementsDbContext _context;

    public EditionPriceRepository(EntitlementsDbContext context)
    {
        _context = context;
    }

    public async Task<List<EditionPrice>> GetByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    )
    {
        return await _context
            .EditionPrices.AsNoTracking()
            .Where(p => p.EditionId == editionId && !p.IsDeleted)
            .OrderBy(p => p.Currency)
            .ThenBy(p => p.BillingCycle)
            .ToListAsync(ct);
    }

    public async Task<EditionPrice?> GetAsync(
        Guid editionId,
        Currency currency,
        BillingCycle cycle,
        CancellationToken ct = default
    )
    {
        return await _context
            .EditionPrices.AsNoTracking()
            .FirstOrDefaultAsync(
                p =>
                    p.EditionId == editionId
                    && p.Currency == currency
                    && p.BillingCycle == cycle
                    && !p.IsDeleted,
                ct
            );
    }

    public async Task UpsertAsync(EditionPrice price, CancellationToken ct = default)
    {
        var existing = await _context.EditionPrices.FirstOrDefaultAsync(
            p =>
                p.EditionId == price.EditionId
                && p.Currency == price.Currency
                && p.BillingCycle == price.BillingCycle
                && !p.IsDeleted,
            ct
        );

        if (existing != null)
        {
            existing.Amount = price.Amount;
        }
        else
        {
            await _context.EditionPrices.AddAsync(price, ct);
        }
    }

    public async Task DeleteByEditionAsync(Guid editionId, CancellationToken ct = default)
    {
        var prices = await _context
            .EditionPrices.Where(p => p.EditionId == editionId && !p.IsDeleted)
            .ToListAsync(ct);

        _context.EditionPrices.RemoveRange(prices);
    }
}
