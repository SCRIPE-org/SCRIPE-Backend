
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
        // When includeDeleted we must bypass the base AsNoTracking() which pre-filters IsDeleted.
        // Go straight to DbSet so soft-deleted rows are visible for upsert/undelete logic.
        IQueryable<TenantFeatureOverride> query = includeDeleted
            ? DbSet.AsNoTracking()
            : DbSet.Where(e => !e.IsDeleted).AsNoTracking();

        return await query
            .Include(o => o.Feature)
            .Include(o => o.CostAdjustment)
            .Where(new OverrideByTenantAndFeatureSpec(tenantId, featureId))
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Get a tracked entity by ID, optionally including soft-deleted records.
    /// The base GetByIdAsync filters IsDeleted, so this bypasses that when needed.
    /// </summary>
    public async Task<TenantFeatureOverride?> GetTrackedByIdAsync(
        Guid id,
        bool includeDeleted = false,
        CancellationToken ct = default
    )
    {
        if (!includeDeleted)
            return await GetByIdAsync(id, ct);

        // Bypass the base IsDeleted filter — we need to update soft-deleted records
        return await DbSet
            .Include(o => o.CostAdjustment)
            .FirstOrDefaultAsync(o => o.Id == id, ct);
    }

    /// <inheritdoc />
    public async Task<int> SoftDeleteByTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        // IMPORTANT: Do NOT use AsNoTracking — we need EF to track the changes
        var overrides = await DbSet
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
        CancellationToken ct = default)
    {
        // GAP-M4: Selective cleanup — only remove overrides for the specified features.
        // This preserves custom sales deals for features shared between old and new edition.
        var overrides = await DbSet
            .Include(o => o.CostAdjustment)
            .Where(o => o.TenantId == tenantId
                     && featureIds.Contains(o.FeatureId)
                     && !o.IsDeleted)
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
            .Include(o => o.CostAdjustment)
            .Where(o => o.TenantId == tenantId && o.IsDeleted)
            .ToListAsync(ct);

        foreach (var ovr in deletedOverrides)
        {
            ovr.IsDeleted = false;
            ovr.DeletedAt = null;

            // Also restore the linked cost adjustment if it was soft-deleted
            if (ovr.CostAdjustment != null && ovr.CostAdjustment.IsDeleted)
            {
                ovr.CostAdjustment.IsDeleted = false;
                ovr.CostAdjustment.DeletedAt = null;
            }
        }

        return deletedOverrides.Count;
    }
}
