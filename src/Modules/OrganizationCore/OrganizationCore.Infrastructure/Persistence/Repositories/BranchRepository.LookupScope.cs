using Core.Application.Abstractions;
using Core.Application.Search;
using Core.Domain.Specifications;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Infrastructure.Persistence.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Operational branch-scoped fuzzy lookup ranking and candidate queries for <see cref="BranchRepository"/>.
/// </summary>
public partial class BranchRepository
{
    public Task<(
        IReadOnlyList<Branch> Items,
        int TotalCount,
        bool MayHaveMoreResults
    )> GetFuzzyLookupPagedOperationalScopedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyCollection<Guid> tenantWideIds,
        IReadOnlyCollection<Guid> restrictedTenantIds,
        IReadOnlyCollection<Guid> allowedBranchIds,
        bool includePlatformRows,
        CancellationToken ct = default
    ) =>
        GetFuzzyLookupPagedCoreAsync(
            page,
            pageSize,
            search,
            tenantIds: null,
            includePlatformRows,
            tenantWideIds,
            restrictedTenantIds,
            allowedBranchIds,
            ct
        );

    private async Task<(
        IReadOnlyList<Branch> Items,
        int TotalCount,
        bool MayHaveMoreResults
    )> GetFuzzyLookupPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        IReadOnlyCollection<Guid>? tenantWideIds,
        IReadOnlyCollection<Guid>? restrictedTenantIds,
        IReadOnlyCollection<Guid>? allowedBranchIds,
        CancellationToken ct
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var useOperationalScope = tenantWideIds is not null && restrictedTenantIds is not null;
        if (
            useOperationalScope
            && tenantWideIds!.Count == 0
            && (allowedBranchIds?.Count ?? 0) == 0
            && !includePlatformRows
        )
        {
            return (Array.Empty<Branch>(), 0, false);
        }

        if (string.IsNullOrWhiteSpace(search))
        {
            var unfiltered = await GetPagedCoreAsync(
                page,
                pageSize,
                search,
                sortBy: null,
                sortDirection: null,
                tenantIds,
                includePlatformRows,
                ct,
                allowedBranchIds,
                tenantWideIds,
                restrictedTenantIds
            );
            return (unfiltered.Items, unfiltered.TotalCount, false);
        }

        if (
            !MultilingualSearchNormalizer.TryNormalize(search, out var normalized)
            || !MultilingualSearchNormalizer.TryNormalize(
                search,
                out var previousNormalized,
                MultilingualSearchNormalizer.PreviousProfileVersion
            )
            || !MultilingualSearchNormalizer.TryNormalize(
                search,
                out var legacyNormalized,
                MultilingualSearchNormalizer.LegacyProfileVersion
            )
        )
        {
            return (Array.Empty<Branch>(), 0, false);
        }

        if (normalized.Tokens.Count == 0)
        {
            var unfiltered = await GetPagedCoreAsync(
                page,
                pageSize,
                search,
                sortBy: null,
                sortDirection: null,
                tenantIds,
                includePlatformRows,
                ct,
                allowedBranchIds,
                tenantWideIds,
                restrictedTenantIds
            );
            return (unfiltered.Items, unfiltered.TotalCount, false);
        }

        var candidateIds = await QueryFuzzyCandidateIdsAsync(
            normalized.Tokens,
            previousNormalized.Tokens,
            legacyNormalized.Tokens,
            tenantIds,
            includePlatformRows,
            useOperationalScope,
            tenantWideIds,
            restrictedTenantIds,
            allowedBranchIds,
            ct
        );

        var mayHaveMoreResults = candidateIds.Length > MaximumFuzzyCandidateCount;
        var boundedCandidateIds = candidateIds.Take(MaximumFuzzyCandidateCount).ToArray();

        var branchQuery =
            (useOperationalScope || tenantIds is not null)
                ? AsNoTrackingIgnoreFilters()
                : AsNoTracking();
        var baseQuery = branchQuery.Where(new NotDeletedSpec<Branch>());
        var query = useOperationalScope
            ? ApplyOperationalLookupScope(
                baseQuery,
                tenantWideIds!,
                restrictedTenantIds!,
                allowedBranchIds ?? Array.Empty<Guid>(),
                includePlatformRows
            )
            : ApplyLookupScope(baseQuery, tenantIds, includePlatformRows);

        var candidates =
            boundedCandidateIds.Length == 0
                ? new List<Branch>()
                : await query
                    .Where(branch => boundedCandidateIds.Contains(branch.Id))
                    .ToListAsync(ct);

        mayHaveMoreResults |= await AppendPendingBranchCandidatesAsync(
            query,
            candidates,
            candidateIds,
            normalized.Tokens,
            previousNormalized.Tokens,
            legacyNormalized.Tokens,
            search.ToLowerInvariant(),
            ct
        );

        var ranked = RankBranchCandidates(candidates, normalized);
        var totalCount = ranked.Length;
        var offset = ((long)page - 1) * pageSize;
        var items =
            offset >= totalCount
                ? Array.Empty<Branch>()
                : ranked.Skip((int)offset).Take(pageSize).ToArray();

        return (items, totalCount, mayHaveMoreResults);
    }

    private static Branch[] RankBranchCandidates(
        List<Branch> candidates,
        NormalizedSearchText normalized
    ) =>
        candidates
            .Select(branch =>
            {
                if (
                    !MultilingualSearchNormalizer.TryNormalize(branch.Name, out var candidateName)
                    || !MultilingualSearchMatcher.TryMatch(normalized, candidateName, out var match)
                )
                {
                    return (Branch: branch, Match: (MultilingualSearchMatch?)null);
                }

                return (Branch: branch, Match: (MultilingualSearchMatch?)match);
            })
            .Where(candidate => candidate.Match is not null)
            .OrderBy(candidate => candidate.Match!.Value.Kind)
            .ThenByDescending(candidate => candidate.Match!.Value.Score)
            .ThenByDescending(candidate => candidate.Branch.CreatedAt)
            .ThenBy(candidate => candidate.Branch.Id)
            .Select(candidate => candidate.Branch)
            .ToArray();
}
