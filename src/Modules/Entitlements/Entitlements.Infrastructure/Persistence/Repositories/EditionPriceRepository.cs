
using Core.Domain.Enums;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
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
            .Where(new EditionPriceByEditionSpec(editionId))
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
            .Where(new EditionPriceByEditionSpec(editionId))
            .Where(p => p.Currency == currency && p.BillingCycle == cycle)
            .FirstOrDefaultAsync(ct);
    }

    public async Task UpsertAsync(EditionPrice price, CancellationToken ct = default)
    {
        var existing = await _context.EditionPrices.FirstOrDefaultAsync(
            p =>
                p.EditionId == price.EditionId
                && p.Currency == price.Currency
                && p.BillingCycle == price.BillingCycle,
            ct
        );

        if (existing != null)
        {
            if (existing.Amount != price.Amount)
                existing.StripePriceId = null;

            existing.Amount = price.Amount;
            existing.IsDeleted = false;
            existing.IsActive = true;
            existing.DeletedAt = null;
            existing.DeletedBy = null;
        }
        else
        {
            await _context.EditionPrices.AddAsync(price, ct);
        }
    }

    public async Task DeleteByEditionAsync(Guid editionId, CancellationToken ct = default)
    {
        // L-08 fix: Soft-delete instead of hard delete to maintain audit trail
        var prices = await _context
            .EditionPrices
            .Where(new EditionPriceByEditionSpec(editionId))
            .Where(p => !p.IsDeleted)
            .ToListAsync(ct);

        foreach (var price in prices)
        {
            price.IsDeleted = true;
            price.DeletedAt = DateTime.UtcNow;
        }
    }
}
