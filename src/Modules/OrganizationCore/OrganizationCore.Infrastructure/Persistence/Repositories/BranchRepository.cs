using System.Linq.Expressions;
using Core.Application.Common;
using Core.Application.Search;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using OrganizationCore.Domain.Entities;
using OrganizationCore.Domain.Interfaces;
using OrganizationCore.Domain.Specifications;
using OrganizationCore.Infrastructure.Persistence;
using OrganizationCore.Infrastructure.Persistence.Entities;

namespace OrganizationCore.Infrastructure.Persistence.Repositories;

/// <summary>
/// Branch repository implementation
/// </summary>
public class BranchRepository : Repository<Branch, Guid>, IBranchRepository
{
    private const int MaximumFuzzyCandidateCount = 500;
    private static readonly System.Reflection.MethodInfo StringContainsMethod =
        typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;

    public BranchRepository(OrganizationCoreDbContext context)
        : base(context) { }

    public Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy: null,
            sortDirection: null,
            tenantIds: null,
            includePlatformRows: true,
            ct
        );

    public Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedSortedAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy,
            sortDirection,
            tenantIds: null,
            includePlatformRows: true,
            ct
        );

    public Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    ) =>
        GetPagedCoreAsync(
            page,
            pageSize,
            search,
            sortBy: null,
            sortDirection: null,
            tenantIds,
            includePlatformRows,
            ct
        );

    public async Task<Branch?> GetLookupByIdAsync(
        Guid branchId,
        IReadOnlyList<Guid>? tenantIds,
        CancellationToken ct = default
    )
    {
        if (tenantIds is null)
        {
            // Platform scope remains bounded by the ambient platform filter (TenantId == null).
            return await GetByIdAsync(branchId, ct);
        }

        if (tenantIds.Count == 0)
        {
            return null;
        }

        // The lookup registry has already authorized this exact tenant set. Ignore the narrower
        // ambient home-tenant filter only for this scoped read, then reapply tenant and soft-delete
        // predicates in SQL so hierarchy lookups can see authorized child rows without widening scope.
        return await Context
            .Set<Branch>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(branch =>
                !branch.IsDeleted
                && branch.TenantId.HasValue
                && tenantIds.Contains(branch.TenantId.Value)
            )
            .FirstOrDefaultAsync(branch => branch.Id == branchId, ct);
    }

    public async Task<(
        IReadOnlyList<Branch> Items,
        int TotalCount,
        bool MayHaveMoreResults
    )> GetFuzzyLookupPagedAsync(
        int page,
        int pageSize,
        string? search,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct = default
    )
    {
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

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
                ct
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
                ct
            );
            return (unfiltered.Items, unfiltered.TotalCount, false);
        }

        var currentTerms = ExpandCandidateTerms(normalized.Tokens);
        var previousTerms = ExpandCandidateTerms(previousNormalized.Tokens);
        var legacyTerms = ExpandCandidateTerms(legacyNormalized.Tokens);
        var termQuery = Context.Set<BranchSearchTerm>().AsNoTracking();

        // Scope is deliberately pushed down before any fuzzy candidate matching, bounded take,
        // ranking, or count. An explicit registry-authorized tenant list replaces the narrower
        // ambient home-tenant filter for this query; platform scope keeps the ambient filter.
        if (tenantIds is not null)
        {
            // Registry-resolved tenant IDs are the authorization boundary for hierarchy scope.
            // The ambient EF filter only knows the home tenant, so bypass it and reapply this exact list.
            termQuery = Context.Set<BranchSearchTerm>().IgnoreQueryFilters().AsNoTracking();
            termQuery = termQuery.Where(term =>
                term.TenantId.HasValue && tenantIds.Contains(term.TenantId.Value)
            );
        }
        else if (!includePlatformRows)
        {
            termQuery = termQuery.Where(term => term.TenantId.HasValue);
        }

        var candidateIds = await termQuery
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

        // Fetch one sentinel candidate so callers know the bounded result window may omit
        // additional fuzzy matches. The sentinel is never scored or returned.
        var mayHaveMoreResults = candidateIds.Length > MaximumFuzzyCandidateCount;
        var boundedCandidateIds = candidateIds.Take(MaximumFuzzyCandidateCount).ToArray();

        var branchQuery = tenantIds is null ? AsNoTracking() : AsNoTrackingIgnoreFilters();
        var query = ApplyLookupScope(
            branchQuery.Where(new NotDeletedSpec<Branch>()),
            tenantIds,
            includePlatformRows
        );
        var candidates =
            boundedCandidateIds.Length == 0
                ? new List<Branch>()
                : await query
                    .Where(branch => boundedCandidateIds.Contains(branch.Id))
                    .ToListAsync(ct);

        // Rows awaiting the operator backfill retain the compatibility path during migration.
        // CandidateIndexVersion plus its tenant-leading index keeps completed rows out of this path;
        // the number of fallback candidates returned is still capped below.
        var remainingCandidateCapacity = MaximumFuzzyCandidateCount - candidates.Count;
        if (remainingCandidateCapacity > 0)
        {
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
                        normalized.Tokens,
                        previousNormalized.Tokens,
                        legacyNormalized.Tokens,
                        search.ToLowerInvariant()
                    )
                )
                .OrderByDescending(branch => branch.CreatedAt)
                .ThenBy(branch => branch.Id)
                .Take(remainingCandidateCapacity + 1)
                .ToListAsync(ct);
            if (pendingIndex.Count > remainingCandidateCapacity)
            {
                mayHaveMoreResults = true;
                pendingIndex.RemoveRange(
                    remainingCandidateCapacity,
                    pendingIndex.Count - remainingCandidateCapacity
                );
            }
            candidates.AddRange(pendingIndex);
        }

        var ranked = candidates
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
            .ToArray();

        var totalCount = ranked.Length;
        var offset = ((long)page - 1) * pageSize;
        var items =
            offset >= totalCount
                ? Array.Empty<Branch>()
                : ranked
                    .Skip((int)offset)
                    .Take(pageSize)
                    .Select(candidate => candidate.Branch)
                    .ToArray();

        return (items, totalCount, mayHaveMoreResults);
    }

    private static string[] ExpandCandidateTerms(IReadOnlyList<string> tokens) =>
        BranchSearchCandidateTerms.BuildQueryTerms(tokens);

    private static IQueryable<Branch> ApplyLookupScope(
        IQueryable<Branch> query,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows
    )
    {
        if (tenantIds is not null)
        {
            return query.Where(branch =>
                branch.TenantId.HasValue && tenantIds.Contains(branch.TenantId.Value)
            );
        }

        return includePlatformRows ? query : query.Where(branch => branch.TenantId.HasValue);
    }

    private static Expression<Func<Branch, bool>> BuildFuzzyCandidatePredicate(
        IReadOnlyList<string> currentTokens,
        IReadOnlyList<string> previousTokens,
        IReadOnlyList<string> legacyTokens,
        string rawSearch
    )
    {
        var branch = Expression.Parameter(typeof(Branch), "branch");
        var normalizedName = Expression.Property(branch, nameof(Branch.NormalizedSearchName));
        var profileVersion = Expression.Property(branch, nameof(Branch.SearchProfileVersion));
        var name = Expression.Property(branch, nameof(Branch.Name));

        Expression ProfileMatches(int version, IReadOnlyList<string> tokens)
        {
            if (tokens.Count == 0)
            {
                return Expression.Constant(false);
            }

            var maximumTermsPerToken = BranchSearchCandidateTerms.MaximumQueryTerms / tokens.Count;
            // A flat OR lets a common short n-gram from one token fill the bounded pending window.
            // Require every query token to contribute an n-gram before the shared scorer ranks rows.
            Expression containsEveryToken = Expression.Constant(true);
            foreach (var token in tokens)
            {
                Expression containsAnyTermForToken = Expression.Constant(false);
                foreach (var term in ExpandCandidateTerms([token]).Take(maximumTermsPerToken))
                {
                    var contains = Expression.Call(
                        normalizedName,
                        StringContainsMethod,
                        Expression.Constant(term)
                    );
                    containsAnyTermForToken = Expression.OrElse(containsAnyTermForToken, contains);
                }

                containsEveryToken = Expression.AndAlso(
                    containsEveryToken,
                    containsAnyTermForToken
                );
            }

            return Expression.AndAlso(
                Expression.Equal(profileVersion, Expression.Constant((int?)version, typeof(int?))),
                Expression.AndAlso(
                    Expression.NotEqual(normalizedName, Expression.Constant(null, typeof(string))),
                    containsEveryToken
                )
            );
        }

        var currentMatches = ProfileMatches(
            MultilingualSearchNormalizer.CurrentProfileVersion,
            currentTokens
        );
        var previousMatches = ProfileMatches(
            MultilingualSearchNormalizer.PreviousProfileVersion,
            previousTokens
        );
        var legacyMatches = ProfileMatches(
            MultilingualSearchNormalizer.LegacyProfileVersion,
            legacyTokens
        );
        var unsupportedProfile = Expression.AndAlso(
            Expression.NotEqual(
                profileVersion,
                Expression.Constant(
                    (int?)MultilingualSearchNormalizer.CurrentProfileVersion,
                    typeof(int?)
                )
            ),
            Expression.AndAlso(
                Expression.NotEqual(
                    profileVersion,
                    Expression.Constant(
                        (int?)MultilingualSearchNormalizer.PreviousProfileVersion,
                        typeof(int?)
                    )
                ),
                Expression.NotEqual(
                    profileVersion,
                    Expression.Constant(
                        (int?)MultilingualSearchNormalizer.LegacyProfileVersion,
                        typeof(int?)
                    )
                )
            )
        );
        var missingNormalizedName = Expression.Equal(
            normalizedName,
            Expression.Constant(null, typeof(string))
        );
        var legacyRawMatch = Expression.AndAlso(
            Expression.OrElse(unsupportedProfile, missingNormalizedName),
            Expression.Call(
                Expression.Call(
                    name,
                    typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!
                ),
                StringContainsMethod,
                Expression.Constant(rawSearch)
            )
        );

        return Expression.Lambda<Func<Branch, bool>>(
            Expression.OrElse(
                Expression.OrElse(
                    Expression.OrElse(currentMatches, previousMatches),
                    legacyMatches
                ),
                legacyRawMatch
            ),
            branch
        );
    }

    private async Task<(IReadOnlyList<Branch> Items, int TotalCount)> GetPagedCoreAsync(
        int page,
        int pageSize,
        string? search,
        string? sortBy,
        string? sortDirection,
        IReadOnlyList<Guid>? tenantIds,
        bool includePlatformRows,
        CancellationToken ct
    )
    {
        // Enforce the page-size contract here as well as at the API boundary. A
        // page<=0 or pageSize<=0 can produce invalid provider paging, while a caller
        // bypassing the API must not be able to request an unbounded result set.
        if (page < 1)
            page = 1;
        if (pageSize < 1)
            pageSize = 1;
        if (pageSize > 100)
            pageSize = 100;

        var branchQuery = tenantIds is null ? AsNoTracking() : AsNoTrackingIgnoreFilters();
        var query = branchQuery.Where(new NotDeletedSpec<Branch>());

        if (tenantIds is not null)
        {
            query = query.Where(branch =>
                branch.TenantId.HasValue && tenantIds.Contains(branch.TenantId.Value)
            );
        }
        else if (!includePlatformRows)
        {
            query = query.Where(branch => branch.TenantId.HasValue);
        }

        if (!string.IsNullOrEmpty(search))
        {
            if (!MultilingualSearchNormalizer.TryNormalize(search, out var normalized))
            {
                return (Array.Empty<Branch>(), 0);
            }

            if (!string.IsNullOrEmpty(normalized.Value))
            {
                if (
                    !MultilingualSearchNormalizer.TryNormalize(
                        search,
                        out var legacyNormalized,
                        MultilingualSearchNormalizer.LegacyProfileVersion
                    )
                )
                {
                    return (Array.Empty<Branch>(), 0);
                }

                if (
                    !MultilingualSearchNormalizer.TryNormalize(
                        search,
                        out var previousNormalized,
                        MultilingualSearchNormalizer.PreviousProfileVersion
                    )
                )
                {
                    return (Array.Empty<Branch>(), 0);
                }

                query = query.Where(
                    new BranchSearchSpec(
                        normalized.Value,
                        previousNormalized.Value,
                        legacyNormalized.Value,
                        normalized.ProfileVersion,
                        previousNormalized.ProfileVersion,
                        search.ToLowerInvariant()
                    )
                );
            }
            else
            {
                // Punctuation-only input has no normalized tokens. Match the complete raw name
                // literally rather than dropping the filter or introducing an unbounded contains scan.
                query = query.Where(branch => branch.Name == search);
            }
        }

        var totalCount = await query.CountAsync(ct);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalCount)
        {
            return (Array.Empty<Branch>(), totalCount);
        }

        var descending = SortCriteriaHelper.IsDescending(sortDirection);
        IOrderedQueryable<Branch> ordered = SortCriteriaHelper.NormalizeKey(sortBy) switch
        {
            "name" => descending
                ? query.OrderByDescending(e => e.Name)
                : query.OrderBy(e => e.Name),
            "timezone" => descending
                ? query.OrderByDescending(e => e.TimeZone)
                : query.OrderBy(e => e.TimeZone),
            "isactive" => descending
                ? query.OrderByDescending(e => e.IsActive)
                : query.OrderBy(e => e.IsActive),
            "createdat" => descending
                ? query.OrderByDescending(e => e.CreatedAt)
                : query.OrderBy(e => e.CreatedAt),
            _ => query.OrderByDescending(e => e.CreatedAt),
        };

        var items = await ordered
            .ThenBy(e => e.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<int> BackfillNormalizedSearchNamesAsync(
        int batchSize,
        CancellationToken ct = default
    )
    {
        if (batchSize is < 1 or > 500)
        {
            return 0;
        }

        var branches = await Context
            .Set<Branch>()
            .IgnoreQueryFilters()
            .Where(branch =>
                !branch.IsDeleted
                && (
                    EF.Property<int?>(branch, "CandidateIndexVersion")
                        != BranchSearchCandidateTerms.CurrentIndexVersion
                    || EF.Property<int?>(branch, "CandidateIndexVersion") == null
                    || branch.SearchProfileVersion
                        != MultilingualSearchNormalizer.CurrentProfileVersion
                    || branch.NormalizedSearchName == null
                    || (
                        branch.NormalizedSearchName != string.Empty
                        && !Context
                            .Set<BranchSearchTerm>()
                            .IgnoreQueryFilters()
                            .Any(term =>
                                term.BranchId == branch.Id
                                && term.ProfileVersion
                                    == MultilingualSearchNormalizer.CurrentProfileVersion
                                && term.Term == BranchSearchCandidateTerms.CurrentIndexMarker
                            )
                    )
                )
            )
            .OrderBy(branch => branch.Id)
            .Take(batchSize)
            .ToListAsync(ct);

        foreach (var branch in branches)
        {
            if (!MultilingualSearchNormalizer.TryNormalize(branch.Name, out var normalized))
            {
                // Legacy malformed UTF-16 cannot produce a search key. Stamp the supported profile
                // with an empty key so one corrupt row cannot block later batches indefinitely.
                branch.NormalizedSearchName = string.Empty;
                branch.SearchProfileVersion = MultilingualSearchNormalizer.CurrentProfileVersion;
                Context.Entry(branch).Property(entity => entity.NormalizedSearchName).IsModified =
                    true;
                Context.Entry(branch).Property(entity => entity.SearchProfileVersion).IsModified =
                    true;
                continue;
            }

            branch.NormalizedSearchName = normalized.Value;
            branch.SearchProfileVersion = normalized.ProfileVersion;
            Context.Entry(branch).Property(entity => entity.NormalizedSearchName).IsModified = true;
            Context.Entry(branch).Property(entity => entity.SearchProfileVersion).IsModified = true;
        }

        if (branches.Count > 0)
        {
            await Context.SaveChangesAsync(ct);
        }

        return branches.Count;
    }

    public async Task<bool> HasChildrenAsync(Guid branchId, CancellationToken ct = default)
    {
        var hasDepartments = await Context
            .Set<Department>()
            .AnyAsync(e => e.BranchId == branchId && !e.IsDeleted, ct);
        if (hasDepartments)
        {
            return true;
        }

        return await Context.Set<Site>().AnyAsync(e => e.BranchId == branchId && !e.IsDeleted, ct);
    }
}
