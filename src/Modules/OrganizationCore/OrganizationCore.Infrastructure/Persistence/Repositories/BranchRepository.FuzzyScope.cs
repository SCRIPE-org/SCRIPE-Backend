using Core.Application.Search;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Candidate-term query and operational scope predicate filters for <see cref="BranchRepository"/>.
/// </summary>
public partial class BranchRepository
{
    public async Task<IReadOnlyList<(Guid TenantId, Guid BranchId)>> GetLookupDistinctPairsAsync(
        IReadOnlyList<Guid> tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds.Count == 0)
        {
            return [];
        }

        var rows = await Context
            .Set<Branch>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => !b.IsDeleted && b.TenantId.HasValue && tenantIds.Contains(b.TenantId.Value))
            .Select(b => new { TenantId = b.TenantId!.Value, b.Id })
            .Distinct()
            .ToListAsync(ct);

        return rows.Select(r => (r.TenantId, r.Id)).ToList();
    }

    private async Task<Guid[]> QueryFuzzyCandidateIdsAsync(
        IReadOnlyList<string> currentTokens,
        IReadOnlyList<string> previousTokens,
        IReadOnlyList<string> legacyTokens,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        bool useOperationalScope,
        IReadOnlyCollection<Guid>? tenantWideIds,
        IReadOnlyCollection<Guid>? restrictedTenantIds,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        var currentTerms = ExpandCandidateTerms(currentTokens);
        var previousTerms = ExpandCandidateTerms(previousTokens);
        var legacyTerms = ExpandCandidateTerms(legacyTokens);
        var termQuery = Context.Set<BranchSearchTerm>().AsNoTracking();

        if (useOperationalScope)
        {
            var safeBranchIds = allowedBranchIds ?? Array.Empty<Guid>();
            termQuery = ApplyTermOperationalLookupScope(
                Context.Set<BranchSearchTerm>().IgnoreQueryFilters().AsNoTracking(),
                tenantWideIds!,
                restrictedTenantIds!,
                safeBranchIds,
                includePlatformRows
            );
        }
        else if (tenantIds is not null)
        {
            termQuery = Context
                .Set<BranchSearchTerm>()
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(term => term.TenantId.HasValue && tenantIds.Contains(term.TenantId.Value));
        }
        else if (!includePlatformRows)
        {
            termQuery = termQuery.Where(term => term.TenantId.HasValue);
        }

        return await termQuery
            .Where(term =>
                (
                    term.ProfileVersion == MultilingualSearchNormalizer.CurrentProfileVersion
                    && currentTerms.Contains(term.Term)
                )
                || (
                    term.ProfileVersion == MultilingualSearchNormalizer.PreviousProfileVersion
                    && previousTerms.Contains(term.Term)
                )
                || (
                    term.ProfileVersion == MultilingualSearchNormalizer.LegacyProfileVersion
                    && legacyTerms.Contains(term.Term)
                )
            )
            .GroupBy(term => term.BranchId)
            .Select(group => new { BranchId = group.Key, Overlap = group.Count() })
            .OrderByDescending(candidate => candidate.Overlap)
            .ThenBy(candidate => candidate.BranchId)
            .Take(MaximumFuzzyCandidateCount + 1)
            .Select(candidate => candidate.BranchId)
            .ToArrayAsync(ct);
    }

    private async Task<bool> AppendPendingBranchCandidatesAsync(
        IQueryable<Branch> query,
        List<Branch> candidates,
        Guid[] candidateIds,
        IReadOnlyList<string> currentTokens,
        IReadOnlyList<string> previousTokens,
        IReadOnlyList<string> legacyTokens,
        string lowerSearch,
        CancellationToken ct
    )
    {
        var remainingCandidateCapacity = MaximumFuzzyCandidateCount - candidates.Count;
        if (remainingCandidateCapacity <= 0)
        {
            return false;
        }

        var pendingIndex = await query
            .Where(branch =>
                branch.Name.Length > 0
                && (
                    EF.Property<int?>(branch, "CandidateIndexVersion")
                        < BranchSearchCandidateTerms.CurrentIndexVersion
                    || EF.Property<int?>(branch, "CandidateIndexVersion") == null
                )
                && !candidateIds.Contains(branch.Id)
            )
            .Where(
                BuildFuzzyCandidatePredicate(
                    currentTokens,
                    previousTokens,
                    legacyTokens,
                    lowerSearch
                )
            )
            .OrderByDescending(branch => branch.CreatedAt)
            .ThenBy(branch => branch.Id)
            .Take(remainingCandidateCapacity + 1)
            .ToListAsync(ct);

        var mayHaveMore = pendingIndex.Count > remainingCandidateCapacity;
        if (mayHaveMore)
        {
            pendingIndex.RemoveRange(
                remainingCandidateCapacity,
                pendingIndex.Count - remainingCandidateCapacity
            );
        }

        candidates.AddRange(pendingIndex);
        return mayHaveMore;
    }

    private static IQueryable<Branch> ApplyOperationalLookupScope(
        IQueryable<Branch> query,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows
    ) =>
        query.Where(b =>
            (includePlatformRows && b.TenantId == null)
            || (b.TenantId.HasValue && tenantWideIds.Contains(b.TenantId.Value))
            || (
                b.TenantId.HasValue
                && restrictedTenantIds.Contains(b.TenantId.Value)
                && allowedBranchIds.Contains(b.Id)
            )
        );

    private static IQueryable<BranchSearchTerm> ApplyTermOperationalLookupScope(
        IQueryable<BranchSearchTerm> query,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows
    ) =>
        query.Where(t =>
            (includePlatformRows && t.TenantId == null)
            || (t.TenantId.HasValue && tenantWideIds.Contains(t.TenantId.Value))
            || (
                t.TenantId.HasValue
                && restrictedTenantIds.Contains(t.TenantId.Value)
                && allowedBranchIds.Contains(t.BranchId)
            )
        );
}
