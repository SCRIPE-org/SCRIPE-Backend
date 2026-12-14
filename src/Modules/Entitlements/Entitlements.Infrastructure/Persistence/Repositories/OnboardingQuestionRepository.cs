using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Onboarding Question Repository component within the identity, billing, or system layers.
/// </summary>
public class OnboardingQuestionRepository
    : Repository<OnboardingQuestion, Guid>,
        IOnboardingQuestionRepository
{
    public OnboardingQuestionRepository(EntitlementsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<OnboardingQuestion>> GetFlowAsync(
        Guid? categoryId,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<OnboardingQuestion>())
            .Where(q =>
                q.IsActive
                && (
                    categoryId == null
                        ? q.EditionCategoryId == null
                        : q.EditionCategoryId == categoryId
                )
            )
            .Include(q =>
                q.Options.Where(o => o.IsActive && !o.IsDeleted).OrderBy(o => o.SortOrder)
            )
                .ThenInclude(o => o.Conditions.Where(c => c.IsActive && !c.IsDeleted))
            .OrderBy(q => q.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<OnboardingQuestion>> GetFullFlowAsync(
        CancellationToken ct = default
    )
    {
        // Full-graph signup mode: every active question across ALL verticals (globals +
        // every category) in ONE round-trip. No category filter — only IsActive + not-deleted.
        // Same eager includes as GetFlowAsync so options + conditions load without an N+1.
        return await AsNoTracking()
            .Where(new NotDeletedSpec<OnboardingQuestion>())
            .Where(q => q.IsActive)
            .Include(q =>
                q.Options.Where(o => o.IsActive && !o.IsDeleted).OrderBy(o => o.SortOrder)
            )
                .ThenInclude(o => o.Conditions.Where(c => c.IsActive && !c.IsDeleted))
            .OrderBy(q => q.SortOrder)
            .ToListAsync(ct);
    }

    public async Task<OnboardingQuestion?> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(q => q.Key == key && !q.IsDeleted, ct);
    }

    public async Task<bool> KeyExistsAsync(
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        // No !IsDeleted filter: the DB unique index on Key (OnboardingQuestionConfiguration)
        // has no filter either, so it applies to soft-deleted rows too — matching here
        // avoids a DbUpdateException on insert when a key collides with a soft-deleted row.
        return await AsNoTracking()
            .AnyAsync(q => q.Key == key && (!excludeId.HasValue || q.Id != excludeId.Value), ct);
    }

    public async Task<(IReadOnlyList<OnboardingQuestion> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        Guid? categoryId = null,
        bool includeInactive = false,
        CancellationToken ct = default
    )
    {
        var query = AsNoTracking().Where(new NotDeletedSpec<OnboardingQuestion>());

        if (!includeInactive)
            query = query.Where(q => q.IsActive);

        if (categoryId.HasValue)
            query = query.Where(q => q.EditionCategoryId == categoryId.Value);

        if (!string.IsNullOrEmpty(search))
        {
            var pattern = $"%{search}%";
            query = query.Where(q =>
                EF.Functions.Like(q.Key, pattern)
                || EF.Functions.Like(q.LabelEn, pattern)
                || EF.Functions.Like(q.LabelAr, pattern)
            );
        }

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(q => q.SortOrder)
            .ThenBy(q => q.Key)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public Task<OnboardingQuestion?> GetWithOptionsAsync(Guid id, CancellationToken ct = default) =>
        AsNoTracking()
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted, ct);

    public Task<OnboardingQuestion?> GetWithOptionsTrackedAsync(
        Guid id,
        CancellationToken ct = default
    ) =>
        AsQueryable()
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id && !q.IsDeleted, ct);
}
