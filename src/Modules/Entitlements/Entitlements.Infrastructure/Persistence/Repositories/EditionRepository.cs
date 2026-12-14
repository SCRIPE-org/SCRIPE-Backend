using System.Linq.Expressions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Enums;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Edition repository implementation.
/// </summary>
public class EditionRepository : Repository<Edition, Guid>, IEditionRepository
{
    public EditionRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Edition> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        bool includeRetired = false,
        Guid? visibleToTenantId = null,
        bool excludeSystemEditions = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<Edition>());

        if (!includeRetired)
            query = query.Where(e => !e.IsRetired);

        // Tenant scoping
        if (visibleToTenantId.HasValue)
        {
            if (excludeSystemEditions)
            {
                // Tenant admin: own retail editions only (no system editions)
                query = query.Where(e => e.CreatedByTenantId == visibleToTenantId.Value);
            }
            else
            {
                // Super admin drill-down: system editions + that tenant's retail editions
                query = query.Where(e =>
                    e.CreatedByTenantId == null || e.CreatedByTenantId == visibleToTenantId.Value
                );
            }
        }
        else
        {
            // No context → super admin sees system editions only
            query = query.Where(e => e.CreatedByTenantId == null);
        }

        if (!string.IsNullOrEmpty(search))
        {
            // L-10: Use EF.Functions.Like instead of .ToLower().Contains() to allow SQL index usage.
            // LIKE is case-insensitive on SQL Server (CI collation) and PostgreSQL (EF translates to ILIKE).
            var pattern = $"%{search}%";
            query = query.Where(e =>
                EF.Functions.Like(e.Name, pattern)
                || (e.DisplayNameEn != null && EF.Functions.Like(e.DisplayNameEn, pattern))
                || (e.DisplayNameAr != null && EF.Functions.Like(e.DisplayNameAr, pattern))
            );
        }

        var totalCount = await query.CountAsync(ct);

        // L-09: Include only the navigation properties needed for the list mapper.
        // The mapper needs Features (for count) and Prices (for BaseMonthlyPriceUsd).
        // FallbackEdition is needed for the FallbackEditionName display field.
        var items = await query
            .Include(e => e.Features)
            .Include(e => e.FallbackEdition)
            .Include(e => e.Prices)
            .Include(e => e.EditionCategory)
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .AsSplitQuery() // L-09: Use split query to avoid cartesian explosion with 3 Includes
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on Name (EditionConfiguration) has no
        // filter either, so it applies to soft-deleted rows too — matching here avoids a
        // DbUpdateException on insert when a name collides with a soft-deleted Edition.
        return await AsNoTracking()
            .AnyAsync(e => e.Name == name && (!excludeId.HasValue || e.Id != excludeId.Value), ct);
    }

    public async Task<Edition?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .Include(e => e.FallbackEdition)
            .Include(e => e.Prices) // Needed for BaseMonthlyPriceUsd + full prices in EditionResponse
            .Include(e => e.Versions.Where(v => !v.IsDeleted))
            .AsSplitQuery() // Avoid cartesian explosion with multiple Includes
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
    }

    public async Task<Edition?> GetWithFeaturesTrackedAsync(Guid id, CancellationToken ct = default)
    {
        return await DbSet
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
    }

    public async Task<Edition?> GetWithFeaturesAndVersionsTrackedAsync(
        Guid id,
        CancellationToken ct = default
    )
    {
        return await DbSet
            .Include(e => e.Features)
                .ThenInclude(ef => ef.Feature)
            .Include(e => e.Versions.Where(v => !v.IsDeleted))
            .FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
    }

    public async Task UpsertFeatureValueAsync(
        Guid editionId,
        Guid featureId,
        string value,
        string? displayLabelEn = null,
        string? displayLabelAr = null,
        bool? isHighlight = null,
        int? highlightOrder = null,
        CancellationToken ct = default
    )
    {
        var editionFeatures = Context.Set<EditionFeature>();

        // EditionFeature enforces an unfiltered unique index on (EditionId, FeatureId)
        // (EditionFeatureConfiguration.cs:23), so soft-deleted rows must be restored in place
        // rather than re-inserted.
        var existing = await editionFeatures
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(ef => ef.EditionId == editionId && ef.FeatureId == featureId, ct);

        if (existing is not null)
        {
            existing.Value = value;
            existing.DisplayLabelEn = displayLabelEn;
            existing.DisplayLabelAr = displayLabelAr;
            if (isHighlight.HasValue)
                existing.IsHighlight = isHighlight.Value;
            if (highlightOrder.HasValue)
                existing.HighlightOrder = highlightOrder.Value;
            existing.IsActive = true;
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            existing.DeletedBy = null;
            return;
        }

        await editionFeatures.AddAsync(
            new EditionFeature
            {
                Id = Guid.NewGuid(),
                EditionId = editionId,
                FeatureId = featureId,
                Value = value,
                DisplayLabelEn = displayLabelEn,
                DisplayLabelAr = displayLabelAr,
                IsHighlight = isHighlight ?? false,
                HighlightOrder = highlightOrder ?? 0,
                IsActive = true,
            },
            ct
        );
    }

    public async Task<IReadOnlyList<Edition>> GetByCreatorTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(e => e.CreatedByTenantId == tenantId && !e.IsDeleted)
            .OrderByDescending(e => e.CreatedAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Edition>> GetEditionsWithPendingVersionsAsync(
        CancellationToken ct = default
    )
    {
        return await DbSet
            .Include(e => e.Features)
            .Include(e =>
                e.Versions.Where(v =>
                    !v.IsDeleted
                    && (v.Status == RolloutStatus.Pending || v.Status == RolloutStatus.Rolling)
                )
            )
            .Where(e =>
                !e.IsDeleted
                && e.Versions.Any(v =>
                    !v.IsDeleted
                    && (v.Status == RolloutStatus.Pending || v.Status == RolloutStatus.Rolling)
                )
            )
            .ToListAsync(ct);
    }

    public async Task AddVersionAsync(EditionVersion version, CancellationToken ct = default)
    {
        var context = (EntitlementsDbContext)Context;
        await context.EditionVersions.AddAsync(version, ct);
    }

    public async Task<int> CountFreeEditionsByCategoryAsync(
        Guid categoryId,
        Guid? excludeEditionId = null,
        CancellationToken ct = default
    )
    {
        // A "free" edition has all billing toggles disabled. Internal plans are not counted against commercial category free-plan limits.
        return await AsNoTracking()
            .Where(e =>
                e.EditionCategoryId == categoryId
                && !e.IsDeleted
                && !e.IsRetired
                && e.Scope != EditionScope.Internal
                && !e.AllowTrial
                && !e.AllowMonthly
                && !e.AllowYearly
                && !e.AllowLifetime
                && (!excludeEditionId.HasValue || e.Id != excludeEditionId.Value)
            )
            .CountAsync(ct);
    }

    public async Task<int?> GetMinPaidTierLevelByCategoryAsync(
        Guid categoryId,
        Guid? excludeEditionId = null,
        CancellationToken ct = default
    )
    {
        // Paid editions = any that have at least one billing type enabled.
        var query = AsNoTracking()
            .Where(e =>
                e.EditionCategoryId == categoryId
                && !e.IsDeleted
                && !e.IsRetired
                && (e.AllowTrial || e.AllowMonthly || e.AllowYearly || e.AllowLifetime)
                && (!excludeEditionId.HasValue || e.Id != excludeEditionId.Value)
            );

        return await query.AnyAsync(ct) ? await query.MinAsync(e => e.TierLevel, ct) : (int?)null;
    }

    public async Task<(
        IReadOnlyList<TResult> Items,
        int TotalCount
    )> GetProjectedPagedAsync<TResult>(
        int page,
        int pageSize,
        string? search,
        bool includeRetired,
        Guid? visibleToTenantId,
        bool excludeSystemEditions,
        Expression<Func<Edition, TResult>> selector,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking()
            .Where(e => !e.IsDeleted)
            .Where(e => includeRetired || !e.IsRetired)
            .Where(e => !excludeSystemEditions || !e.IsSystem)
            .Where(e => visibleToTenantId == null || e.Scope != EditionScope.Internal)
            .Where(e => visibleToTenantId == null || e.CreatedByTenantId == visibleToTenantId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(e =>
                EF.Functions.Like(e.Name, pattern)
                || EF.Functions.Like(e.DisplayNameEn, pattern)
                || (e.DisplayNameAr != null && EF.Functions.Like(e.DisplayNameAr, pattern))
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(e => e.TierLevel)
            .ThenBy(e => e.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(selector)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<bool> AnyByCategoryIdAsync(Guid categoryId, CancellationToken ct = default) =>
        AsNoTracking().AnyAsync(e => e.EditionCategoryId == categoryId && !e.IsDeleted, ct);
}
