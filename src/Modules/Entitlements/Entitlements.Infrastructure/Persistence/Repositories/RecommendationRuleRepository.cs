using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Recommendation Rule Repository component within the identity, billing, or system layers.
/// </summary>
public class RecommendationRuleRepository
    : Repository<RecommendationRule, Guid>,
        IRecommendationRuleRepository
{
    public RecommendationRuleRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<RecommendationRule>> GetRulesForScoringAsync(
        Guid? categoryId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<RecommendationRule>())
            .Where(r => r.IsActive && (categoryId == null || r.EditionCategoryId == categoryId))
            .Include(r => r.RecommendedEdition)
            .OrderByDescending(r => r.Priority)
            .ToListAsync(ct);
    }

    public async Task<(IReadOnlyList<RecommendationRule> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool includeInactive = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<RecommendationRule>());

        if (!includeInactive)
            query = query.Where(r => r.IsActive);

        if (categoryId.HasValue)
            query = query.Where(r => r.EditionCategoryId == categoryId.Value);

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(r =>
                EF.Functions.Like(r.Name, pattern)
                || EF.Functions.Like(r.ReasonEn, pattern)
                || EF.Functions.Like(r.ReasonAr, pattern)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(r => r.Priority)
            .ThenBy(r => r.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<RecommendationRule> Items, int TotalCount)> GetAdminPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool? isSystem = null,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(r => !r.IsDeleted);

        if (categoryId.HasValue)
            query = query.Where(r => r.EditionCategoryId == categoryId.Value);

        if (isSystem.HasValue)
            query = query.Where(r => r.IsSystem == isSystem.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(r =>
                EF.Functions.Like(r.Name, pattern)
                || EF.Functions.Like(r.ReasonEn, pattern)
                || EF.Functions.Like(r.ReasonAr, pattern)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.Name)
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
                r =>
                    r.Name == name
                    && !r.IsDeleted
                    && (!excludeId.HasValue || r.Id != excludeId.Value),
                ct
            );
    }
}
