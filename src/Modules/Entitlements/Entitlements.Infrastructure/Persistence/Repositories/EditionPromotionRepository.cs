using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// EditionPromotion repository — manages promotional pricing for editions.
/// </summary>
public class EditionPromotionRepository : IEditionPromotionRepository
{
    private readonly EntitlementsDbContext _context;

    public EditionPromotionRepository(EntitlementsDbContext context)
    {
        _context = context;
    }

    public async Task<List<EditionPromotion>> GetByEditionAsync(
        Guid editionId,
        CancellationToken ct = default
    )
    {
        return await _context
            .EditionPromotions.AsNoTracking()
            .Where(p => p.EditionId == editionId && !p.IsDeleted)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<EditionPromotion?> GetByIdAsync(
        Guid promotionId,
        CancellationToken ct = default
    )
    {
        return await _context.EditionPromotions.FirstOrDefaultAsync(
            p => p.Id == promotionId && !p.IsDeleted,
            ct
        );
    }

    public async Task<EditionPromotion?> GetByPromoCodeAsync(
        Guid editionId,
        string promoCode,
        CancellationToken ct = default
    )
    {
        return await _context.EditionPromotions.FirstOrDefaultAsync(
            p =>
                p.EditionId == editionId
                && p.PromoCode != null
                && p.PromoCode.ToLower() == promoCode.ToLower()
                && !p.IsDeleted
                && p.IsActive,
            ct
        );
    }

    public async Task AddAsync(EditionPromotion promotion, CancellationToken ct = default)
    {
        await _context.EditionPromotions.AddAsync(promotion, ct);
    }

    public async Task DeleteAsync(Guid promotionId, CancellationToken ct = default)
    {
        var promo = await _context.EditionPromotions.FirstOrDefaultAsync(
            p => p.Id == promotionId && !p.IsDeleted,
            ct
        );

        if (promo != null)
        {
            promo.IsDeleted = true;
        }
    }

    public async Task<EditionPromotion?> GetByPromoCodeIncludingDeletedAsync(
        Guid editionId,
        string promoCode,
        CancellationToken ct = default
    )
    {
        return await _context.EditionPromotions.FirstOrDefaultAsync(
            p =>
                p.EditionId == editionId
                && p.PromoCode != null
                && p.PromoCode.ToLower() == promoCode.ToLower(),
            ct
        );
    }

    public async Task HardDeleteAsync(Guid promotionId, CancellationToken ct = default)
    {
        var promo = await _context.EditionPromotions.FirstOrDefaultAsync(
            p => p.Id == promotionId,
            ct
        );

        if (promo != null)
        {
            _context.EditionPromotions.Remove(promo);
        }
    }
}
