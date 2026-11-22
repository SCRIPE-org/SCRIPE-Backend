using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Entitlements.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

using Entity = TenantFeatureDefinition;

/// <summary>
/// TenantFeatureDefinition repository implementation.
/// All queries exclude soft-deleted rows via the global query filter applied in BaseDbContext.
/// </summary>
public sealed class TenantFeatureDefinitionRepository
    : Repository<Entity, Guid>,
        ITenantFeatureDefinitionRepository
{
    public TenantFeatureDefinitionRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        Guid tenantId,
        int page,
        int pageSize,
        string? search = null,
        string? category = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(f => f.TenantId == tenantId && !f.IsDeleted);

        if (!string.IsNullOrWhiteSpace(search))
        {
            // L-10: Use EF.Functions.Like for index-friendly, cross-DB case-insensitive search
            var pattern = $"%{search}%";
            query = query.Where(f =>
                EF.Functions.Like(f.Key, pattern)
                || (f.DisplayNameEn != null && EF.Functions.Like(f.DisplayNameEn, pattern))
                || (f.DisplayNameAr != null && EF.Functions.Like(f.DisplayNameAr, pattern))
                || (f.Description != null && EF.Functions.Like(f.Description, pattern))
            );
        }

        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(f => f.Category == category);

        var total = await query.CountAsync(ct);

        var items = await query
            .OrderBy(f => f.Category)
            .ThenBy(f => f.SortOrder)
            .ThenBy(f => f.Key)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<Entity>> GetAllActiveAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(f => f.TenantId == tenantId && f.IsActive && !f.IsDeleted)
            .OrderBy(f => f.Category)
            .ThenBy(f => f.SortOrder)
            .ThenBy(f => f.Key)
            .ToListAsync(ct);
    }

    public async Task<bool> KeyExistsAsync(
        Guid tenantId,
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on (TenantId, Key)
        // (TenantFeatureDefinitionConfiguration) has no filter either, so it applies to
        // soft-deleted rows too — matching here avoids a DbUpdateException on insert when a
        // key collides with a soft-deleted definition.
        return await AsNoTracking()
            .AnyAsync(
                f =>
                    f.TenantId == tenantId
                    && f.Key == key
                    && (!excludeId.HasValue || f.Id != excludeId.Value),
                ct
            );
    }

    public async Task<bool> IsReferencedByPlansAsync(
        Guid definitionId,
        CancellationToken ct = default
    )
    {
        return await Context
            .Set<TenantPlanFeature>()
            .AnyAsync(pf => pf.TenantFeatureDefinitionId == definitionId, ct);
    }
}
