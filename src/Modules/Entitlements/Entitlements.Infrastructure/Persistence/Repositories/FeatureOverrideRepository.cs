using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Domain.Specifications;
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
    private readonly IRlsElevationScope? _rlsElevation;

    public FeatureOverrideRepository(
        EntitlementsDbContext context,
        IRlsElevationScope? rlsElevation = null
    )
        : base(context)
    {
        _rlsElevation = rlsElevation;
    }

    public override async Task<TenantFeatureOverride?> GetByIdAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        var isElevated =
            _rlsElevation?.CurrentReason
            is RlsElevationReason.PlatformCrossTenant
                or RlsElevationReason.WebhookIngress
                or RlsElevationReason.BackgroundJob;

        var query = isElevated ? DbSet.IgnoreQueryFilters() : DbSet;
        return await query.Where(o => !o.IsDeleted).FirstOrDefaultAsync(o => o.Id == id, ct);
    }

    public async Task<IReadOnlyList<TenantFeatureOverride>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(o => o.Feature)
            .Include(o => o.CostAdjustment)
            .Where(new OverrideByTenantSpec(tenantId))
            .OrderBy(o => o.Feature.Name)
            .ToListAsync(ct);
    }

    public async Task<TenantFeatureOverride?> GetByTenantAndFeatureAsync(
        Guid tenantId,
        Guid featureId,
        bool includeDeleted = false,
        CancellationToken ct = default
    )
    {
        // Bypass BaseDbContext tenant query filter for explicit tenantId-parameterized cross-tenant
        // platform admin / Hangfire callers, while preserving !IsDeleted unless includeDeleted is true.
        IQueryable<TenantFeatureOverride> query = DbSet.IgnoreQueryFilters().AsNoTracking();
        if (!includeDeleted)
            query = query.Where(e => !e.IsDeleted);

        return await query
            .Include(o => o.Feature)
            .Include(o => o.CostAdjustment)
            .Where(new OverrideByTenantAndFeatureSpec(tenantId, featureId))
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Get a tracked entity by ID, optionally including soft-deleted records.
    /// Bypasses global tenant and soft-delete filters so platform callers can inspect/mutate any tenant's override.
    /// </summary>
    public async Task<TenantFeatureOverride?> GetTrackedByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken ct = default
    )
    {
        IQueryable<TenantFeatureOverride> query = DbSet
            .IgnoreQueryFilters()
            .Include(o => o.CostAdjustment);

        if (!includeDeleted)
            query = query.Where(o => !o.IsDeleted);

        return await query.FirstOrDefaultAsync(o => o.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteByTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        // IMPORTANT: Do NOT use AsNoTracking — we need EF to track the changes.
        var overrides = await DbSet
            .IgnoreQueryFilters()
            .Include(o => o.CostAdjustment)
            .Where(new OverrideByTenantSpec(tenantId))
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var ovr in overrides)
        {
            ovr.IsDeleted = true;
            ovr.DeletedAt = now;

            // Also soft-delete the linked cost adjustment if it exists
            if (ovr.CostAdjustment != null && !ovr.CostAdjustment.IsDeleted)
            {
                ovr.CostAdjustment.IsDeleted = true;
                ovr.CostAdjustment.DeletedAt = now;
            }
        }

        return overrides.Count;
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteByTenantAndFeaturesAsync(
        Guid tenantId,
        ISet<Guid> featureIds,
        CancellationToken ct = default
    )
    {
        // GAP-M4: Selective cleanup — only remove overrides for the specified features.
        // This preserves custom sales deals for features shared between old and new edition.
        var overrides = await DbSet
            .IgnoreQueryFilters()
            .Include(o => o.CostAdjustment)
            .Where(o => o.TenantId == tenantId && featureIds.Contains(o.FeatureId) && !o.IsDeleted)
            .ToListAsync(ct);

        var now = DateTime.UtcNow;
        foreach (var ovr in overrides)
        {
            ovr.IsDeleted = true;
            ovr.DeletedAt = now;

            if (ovr.CostAdjustment != null && !ovr.CostAdjustment.IsDeleted)
            {
                ovr.CostAdjustment.IsDeleted = true;
                ovr.CostAdjustment.DeletedAt = now;
            }
        }

        return overrides.Count;
    }

    /// <inheritdoc />
    public async Task<int> UndeleteByTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        // Find all SOFT-DELETED overrides for this tenant (IsDeleted == true)
        var deletedOverrides = await DbSet
            .IgnoreQueryFilters()
            .Include(o => o.CostAdjustment)
            .Where(o => o.TenantId == tenantId && o.IsDeleted)
            .ToListAsync(ct);

        foreach (var ovr in deletedOverrides)
        {
            if (!ovr.IsDeleted)
            {
                await Context.Entry(ovr).ReloadAsync(ct);
            }

            ovr.IsDeleted = false;
            ovr.DeletedAt = null;
            var ovrEntry = Context.Entry(ovr);
            ovrEntry.Property(o => o.IsDeleted).IsModified = true;
            ovrEntry.Property(o => o.DeletedAt).IsModified = true;

            // Also restore the linked cost adjustment if it was soft-deleted
            if (ovr.CostAdjustment != null)
            {
                if (!ovr.CostAdjustment.IsDeleted)
                {
                    await Context.Entry(ovr.CostAdjustment).ReloadAsync(ct);
                }

                if (ovr.CostAdjustment.IsDeleted)
                {
                    ovr.CostAdjustment.IsDeleted = false;
                    ovr.CostAdjustment.DeletedAt = null;
                    var adjEntry = Context.Entry(ovr.CostAdjustment);
                    adjEntry.Property(a => a.IsDeleted).IsModified = true;
                    adjEntry.Property(a => a.DeletedAt).IsModified = true;
                }
            }
        }

        return deletedOverrides.Count;
    }
}
