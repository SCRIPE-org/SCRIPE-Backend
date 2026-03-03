using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// OverrideCostAdjustment repository — manages optional cost impacts on overrides.
/// </summary>
public class OverrideCostRepository : IOverrideCostRepository
{
    private readonly EntitlementsDbContext _context;

    public OverrideCostRepository(EntitlementsDbContext context)
    {
        _context = context;
    }

    public async Task<OverrideCostAdjustment?> GetByOverrideIdAsync(
        Guid overrideId,
        CancellationToken ct = default
    )
    {
        return await _context
            .OverrideCostAdjustments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.OverrideId == overrideId && !a.IsDeleted, ct);
    }

    public async Task<List<OverrideCostAdjustment>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await _context
            .OverrideCostAdjustments.AsNoTracking()
            .Where(a =>
                _context
                    .TenantFeatureOverrides.Where(o => o.TenantId == tenantId && !o.IsDeleted)
                    .Select(o => o.Id)
                    .Contains(a.OverrideId) && !a.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task UpsertAsync(OverrideCostAdjustment adjustment, CancellationToken ct = default)
    {
        var existing = await _context.OverrideCostAdjustments.FirstOrDefaultAsync(
            a => a.OverrideId == adjustment.OverrideId && !a.IsDeleted,
            ct
        );

        if (existing != null)
        {
            existing.AmountUsd = adjustment.AmountUsd;
            existing.Reason = adjustment.Reason;
        }
        else
        {
            await _context.OverrideCostAdjustments.AddAsync(adjustment, ct);
        }
    }

    public async Task DeleteAsync(Guid overrideId, CancellationToken ct = default)
    {
        var existing = await _context.OverrideCostAdjustments.FirstOrDefaultAsync(
            a => a.OverrideId == overrideId,
            ct
        );

        if (existing != null)
        {
            _context.OverrideCostAdjustments.Remove(existing);
        }
    }
}
