using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// TenantFeatureOverride repository implementation.
/// </summary>
public class FeatureOverrideRepository
    : Repository<TenantFeatureOverride, Guid>,
        IFeatureOverrideRepository
{
    public FeatureOverrideRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<TenantFeatureOverride>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(o => o.Feature)
            .Include(o => o.CostAdjustment)
            .Where(o => o.TenantId == tenantId && !o.IsDeleted)
            .OrderBy(o => o.Feature.Name)
            .ToListAsync(ct);
    }

    public async Task<TenantFeatureOverride?> GetByTenantAndFeatureAsync(
        Guid tenantId,
        Guid featureId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Include(o => o.Feature)
            .FirstOrDefaultAsync(
                o => o.TenantId == tenantId && o.FeatureId == featureId && !o.IsDeleted,
                ct
            );
    }
}
