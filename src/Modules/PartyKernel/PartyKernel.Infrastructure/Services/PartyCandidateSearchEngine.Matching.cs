using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// N-gram, SQL LIKE, and fuzzy slice name matching strategies for <see cref="PartyCandidateSearchEngine"/>.
/// </summary>
internal static partial class PartyCandidateSearchEngine
{
    private static async Task AppendNGramMatchesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        var versionedTokens = PartyLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(term);
        var nGramCandidates = new HashSet<Guid>();
        foreach (var (version, tokenTerms) in versionedTokens)
        {
            if (tokenTerms.Count == 0 || nGramCandidates.Count >= take)
                continue;

            var allTokenGrams = tokenTerms
                .SelectMany(x => x)
                .Where(g => !string.IsNullOrEmpty(g))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (allTokenGrams.Length == 0)
                continue;

            foreach (var termChunk in allTokenGrams.Chunk(200))
            {
                var gramQuery = dbContext
                    .PartyLookupSearchTerms.AsNoTracking()
                    .Where(t =>
                        t.TenantId == tenantId
                        && t.ProfileVersion == version
                        && termChunk.Contains(t.Term)
                    );
                if (kindFilter.HasValue)
                    gramQuery = gramQuery.Where(t => t.PartyType == kindFilter.Value);

                foreach (
                    var pid in await gramQuery
                        .Select(t => t.PartyId)
                        .Distinct()
                        .Take(take)
                        .ToListAsync(cancellationToken)
                )
                    nGramCandidates.Add(pid);
            }
        }

        if (nGramCandidates.Count == 0)
            return;

        var summaries = await PartySummaryBatchHydrator.GetPartySummariesBatchAsync(
            dbContext,
            tenantId,
            nGramCandidates,
            cancellationToken
        );
        foreach (var (pid, summary) in summaries)
        {
            if (PartyFuzzySearchMatcher.IsMatch(summary.LegalNameEn, summary.LegalNameAr, term))
                candidateIds.Add(pid);
        }
    }

    private static async Task AppendLikeMatchesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        if (candidateIds.Count >= take)
            return;

        var likePattern = $"%{term}%";
        var partyQuery = dbContext
            .Parties.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.IsActive
                && EF.Functions.Like(p.DisplayName, likePattern)
            );
        if (kindFilter.HasValue)
            partyQuery = partyQuery.Where(p => p.Type == kindFilter.Value);

        foreach (
            var pid in await partyQuery.Select(p => p.Id).Take(take).ToListAsync(cancellationToken)
        )
            candidateIds.Add(pid);
    }

    private static async Task AppendFuzzySliceMatchesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        if (candidateIds.Count >= take)
            return;

        var slices = PartyFuzzySearchMatcher.ExtractSqlProbeSlices(term);
        if (slices.Length == 0)
            return;

        var s0 = slices.ElementAtOrDefault(0);
        var s1 = slices.ElementAtOrDefault(1);
        var s2 = slices.ElementAtOrDefault(2);
        var s3 = slices.ElementAtOrDefault(3);
        var s4 = slices.ElementAtOrDefault(4);
        var s5 = slices.ElementAtOrDefault(5);
        var probeLimit = Math.Min(take * 6, 500);

        var fuzzyQuery = dbContext
            .Parties.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.IsActive
                && (
                    (s0 != null && p.DisplayName.ToLower().Contains(s0))
                    || (s1 != null && p.DisplayName.ToLower().Contains(s1))
                    || (s2 != null && p.DisplayName.ToLower().Contains(s2))
                    || (s3 != null && p.DisplayName.ToLower().Contains(s3))
                    || (s4 != null && p.DisplayName.ToLower().Contains(s4))
                    || (s5 != null && p.DisplayName.ToLower().Contains(s5))
                )
            );
        if (kindFilter.HasValue)
            fuzzyQuery = fuzzyQuery.Where(p => p.Type == kindFilter.Value);

        foreach (
            var row in await fuzzyQuery
                .Select(p => new { p.Id, p.DisplayName })
                .Take(probeLimit)
                .ToListAsync(cancellationToken)
        )
        {
            if (PartyFuzzySearchMatcher.IsMatch(row.DisplayName, null, term))
            {
                candidateIds.Add(row.Id);
                if (candidateIds.Count >= take)
                    return;
            }
        }

        if (candidateIds.Count < take && kindFilter != PartyType.Organization)
        {
            var peopleRows = await dbContext
                .PartyPeople.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.FullName != null
                    && (
                        (s0 != null && p.FullName.ToLower().Contains(s0))
                        || (s1 != null && p.FullName.ToLower().Contains(s1))
                        || (s2 != null && p.FullName.ToLower().Contains(s2))
                        || (s3 != null && p.FullName.ToLower().Contains(s3))
                        || (s4 != null && p.FullName.ToLower().Contains(s4))
                        || (s5 != null && p.FullName.ToLower().Contains(s5))
                    )
                )
                .Select(p => new { p.PartyId, p.FullName })
                .Take(probeLimit)
                .ToListAsync(cancellationToken);

            foreach (var row in peopleRows)
            {
                if (PartyFuzzySearchMatcher.IsMatch(row.FullName, null, term))
                {
                    candidateIds.Add(row.PartyId);
                    if (candidateIds.Count >= take)
                        return;
                }
            }
        }

        if (candidateIds.Count < take && kindFilter != PartyType.Person)
        {
            var orgRows = await dbContext
                .PartyOrganizations.AsNoTracking()
                .Where(o =>
                    o.TenantId == tenantId
                    && !o.IsDeleted
                    && (
                        (s0 != null && o.LegalName.ToLower().Contains(s0))
                        || (s1 != null && o.LegalName.ToLower().Contains(s1))
                        || (s2 != null && o.LegalName.ToLower().Contains(s2))
                        || (s3 != null && o.LegalName.ToLower().Contains(s3))
                        || (s4 != null && o.LegalName.ToLower().Contains(s4))
                        || (s5 != null && o.LegalName.ToLower().Contains(s5))
                    )
                )
                .Select(o => new { o.PartyId, o.LegalName })
                .Take(probeLimit)
                .ToListAsync(cancellationToken);

            foreach (var row in orgRows)
            {
                if (PartyFuzzySearchMatcher.IsMatch(row.LegalName, null, term))
                {
                    candidateIds.Add(row.PartyId);
                    if (candidateIds.Count >= take)
                        return;
                }
            }
        }
    }
}
