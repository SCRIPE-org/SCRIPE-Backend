using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

using Entity = TenantPlan;

/// <summary>
/// TenantPlan repository implementation (elevated — Tier 1 parity).
/// All queries exclude soft-deleted rows via the global query filter applied in BaseDbContext.
/// </summary>
public sealed class TenantPlanRepository : Repository<Entity, Guid>, ITenantPlanRepository
{
    public TenantPlanRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(p => p.TenantId == tenantId && !p.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // L-10: Use EF.Functions.Like for index-friendly, cross-DB case-insensitive search
            var pattern = $"%{search}%";
            query = query.Where(p =>
                EF.Functions.Like(p.Name, pattern)
                || (p.Description != null && EF.Functions.Like(p.Description, pattern))
                || (p.DisplayNameEn != null && EF.Functions.Like(p.DisplayNameEn, pattern))
                || (p.DisplayNameAr != null && EF.Functions.Like(p.DisplayNameAr, pattern))
            );
        }

        if (isActive.HasValue)
            query = query.Where(p => p.IsActive == isActive.Value);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(p => p.SortOrder)
            .ThenByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<Entity?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .Include(p => p.Features)
                .ThenInclude(f => f.TenantFeatureDefinition)
            .Include(p => p.Prices)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
    }

    public async Task<Entity?> GetWithFeaturesAndPricesAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .Include(p => p.Features)
                .ThenInclude(f => f.TenantFeatureDefinition)
            .Include(p => p.Prices)
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => p.Id == id && !p.IsDeleted, ct);
    }

    public async Task<IReadOnlyList<Entity>> GetPublicActivePlansAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        // Public storefront endpoint: anonymous callers have CurrentTenantId == null, so bypass
        // the ambient EF filter while enforcing strict tenant + published + public + active predicates.
        return await AsNoTrackingIgnoreFilters()
            .Include(p => p.Features)
                .ThenInclude(f => f.TenantFeatureDefinition)
            .Include(p => p.Prices)
            .Where(p =>
                p.TenantId == tenantId
                && p.IsActive
                && p.IsPublic
                && !p.IsDeleted
                && p.Status == PlanStatus.Published
            )
            .OrderBy(p => p.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<int> CountActiveSubscribersAsync(Guid planId, CancellationToken ct = default)
    {
        return await Context
            .Set<CustomerAccountSubscription>()
            .CountAsync(
                s =>
                    s.TenantPlanId == planId
                    && !s.IsDeleted
                    && (
                        s.Status == CustomerAccountSubscriptionStatus.Active
                        || s.Status == CustomerAccountSubscriptionStatus.Trial
                    ),
                ct
            );
    }

    public async Task<bool> NameExistsAsync(
        Guid tenantId,
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on (TenantId, Name) (TenantPlanConfiguration)
        // has no filter either, so it applies to soft-deleted rows too — matching here avoids
        // a DbUpdateException on insert when a name collides with a soft-deleted plan.
        return await AsNoTracking()
            .AnyAsync(
                p =>
                    p.TenantId == tenantId
                    && p.Name == name
                    && (!excludeId.HasValue || p.Id != excludeId.Value),
                ct
            );
    }

    /// <inheritdoc />
    public async Task SoftDeleteFeaturesAsync(Guid planId, CancellationToken ct = default)
    {
        var features = await Context
            .Set<TenantPlanFeature>()
            .Where(f => f.TenantPlanId == planId && !f.IsDeleted)
            .ToListAsync(ct);

        foreach (var feature in features)
        {
            feature.IsDeleted = true;
            feature.DeletedAt = DateTime.UtcNow;
        }
    }

    /// <inheritdoc />
    public async Task SoftDeletePricesAsync(Guid planId, CancellationToken ct = default)
    {
        var prices = await Context
            .Set<TenantPlanPrice>()
            .Where(p => p.TenantPlanId == planId && !p.IsDeleted)
            .ToListAsync(ct);

        foreach (var price in prices)
        {
            price.IsDeleted = true;
            price.DeletedAt = DateTime.UtcNow;
        }
    }

    /// <inheritdoc />
    public async Task AddFeatureAsync(TenantPlanFeature feature, CancellationToken ct = default)
    {
        await Context.Set<TenantPlanFeature>().AddAsync(feature, ct);
    }

    /// <inheritdoc />
    public async Task AddPriceAsync(TenantPlanPrice price, CancellationToken ct = default)
    {
        await Context.Set<TenantPlanPrice>().AddAsync(price, ct);
    }

    /// <inheritdoc />
    public async Task ArchivePublishedVersionsAsync(Guid planId, CancellationToken ct = default)
    {
        var publishedVersions = await Context
            .Set<TenantPlanVersion>()
            .Where(v =>
                v.TenantPlanId == planId && !v.IsDeleted && v.Status == PlanVersionStatus.Published
            )
            .ToListAsync(ct);

        foreach (var version in publishedVersions)
        {
            version.Status = PlanVersionStatus.Archived;
            version.ArchivedAt = DateTime.UtcNow;
        }
    }

    /// <inheritdoc />
    public async Task AddVersionAsync(TenantPlanVersion version, CancellationToken ct = default)
    {
        await Context.Set<TenantPlanVersion>().AddAsync(version, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantPlanFeature>> GetFeaturesForSnapshotAsync(
        Guid planId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<TenantPlanFeature>()
            .AsNoTracking()
            .Where(f => f.TenantPlanId == planId && !f.IsDeleted)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TenantPlanPrice>> GetPricesForSnapshotAsync(
        Guid planId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<TenantPlanPrice>()
            .AsNoTracking()
            .Where(p => p.TenantPlanId == planId && !p.IsDeleted)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<Entity?> GetByNameAndTenantAsync(
        string name,
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await DbSet.FirstOrDefaultAsync(
            p => p.TenantId == tenantId && p.Name == name && !p.IsDeleted,
            ct
        );
    }
}
