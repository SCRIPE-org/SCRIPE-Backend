using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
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
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<Edition>());

        if (!includeRetired)
            query = query.Where(e => !e.IsRetired);

        // Tenant scoping: show system editions + editions created by this tenant
        if (visibleToTenantId.HasValue)
        {
            query = query.Where(e =>
                e.CreatedByTenantId == null || e.CreatedByTenantId == visibleToTenantId.Value
            );
        }

        if (!string.IsNullOrEmpty(search))
            query = query.Where(e =>
                e.Name.Contains(search)
                || (e.DisplayNameEn != null && e.DisplayNameEn.Contains(search))
                || (e.DisplayNameAr != null && e.DisplayNameAr.Contains(search))
            );

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .Include(e => e.Features)
            .Include(e => e.FallbackEdition)
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<bool> NameExistsAsync(
        string name,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                e =>
                    e.Name == name
                    && !e.IsDeleted
                    && (!excludeId.HasValue || e.Id != excludeId.Value),
                ct
            );
    }

    public async Task<Edition?> GetWithFeaturesAsync(Guid id, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Include(e => e.Features)
            .ThenInclude(ef => ef.Feature)
            .Include(e => e.FallbackEdition)
            .Include(e => e.Versions.Where(v => !v.IsDeleted))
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
        CancellationToken ct = default
    )
    {
        var editionFeatures = Context.Set<EditionFeature>();

        var rowsAffected = await editionFeatures
            .Where(ef => ef.EditionId == editionId && ef.FeatureId == featureId && !ef.IsDeleted)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.Value, value), ct);

        if (rowsAffected == 0)
        {
            await editionFeatures.AddAsync(
                new EditionFeature
                {
                    Id = Guid.NewGuid(),
                    EditionId = editionId,
                    FeatureId = featureId,
                    Value = value,
                    IsActive = true,
                },
                ct
            );
        }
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
}
