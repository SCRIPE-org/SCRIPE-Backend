using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// N-gram, SQL LIKE, and fuzzy slice name matching strategies for <see cref="ContactCandidateSearchEngine"/>.
/// </summary>
internal static partial class ContactCandidateSearchEngine
{
    private static async Task AppendNGramMatchesAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        var versionedTokens = ContactLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(term);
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
                    .ContactLookupSearchTerms.AsNoTracking()
                    .Where(t =>
                        t.TenantId == tenantId
                        && t.ProfileVersion == version
                        && termChunk.Contains(t.Term)
                    );
                if (kindFilter.HasValue)
                    gramQuery = gramQuery.Where(t => t.ContactType == kindFilter.Value);

                foreach (
                    var pid in await gramQuery
                        .Select(t => t.ContactId)
                        .Distinct()
                        .Take(take)
                        .ToListAsync(cancellationToken)
                )
                    nGramCandidates.Add(pid);
            }
        }

        if (nGramCandidates.Count == 0)
            return;

        var summaries = await ContactSummaryBatchHydrator.GetContactSummariesBatchAsync(
            dbContext,
            tenantId,
            nGramCandidates,
            cancellationToken
        );
        foreach (var (pid, summary) in summaries)
        {
            if (ContactFuzzySearchMatcher.IsMatch(summary.LegalNameEn, summary.LegalNameAr, term))
                candidateIds.Add(pid);
        }
    }

    private static async Task AppendLikeMatchesAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        if (candidateIds.Count >= take)
            return;

        var likePattern = $"%{term}%";
        var contactQuery = dbContext
            .Contacts.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.IsActive
                && EF.Functions.Like(p.DisplayName, likePattern)
            );
        if (kindFilter.HasValue)
            contactQuery = contactQuery.Where(p => p.Type == kindFilter.Value);

        foreach (
            var pid in await contactQuery.Select(p => p.Id).Take(take).ToListAsync(cancellationToken)
        )
            candidateIds.Add(pid);
    }

    private static async Task AppendFuzzySliceMatchesAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType? kindFilter,
        string term,
        int take,
        HashSet<Guid> candidateIds,
        CancellationToken cancellationToken
    )
    {
        if (candidateIds.Count >= take)
            return;

        var slices = ContactFuzzySearchMatcher.ExtractSqlProbeSlices(term);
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
            .Contacts.AsNoTracking()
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
            if (ContactFuzzySearchMatcher.IsMatch(row.DisplayName, null, term))
            {
                candidateIds.Add(row.Id);
                if (candidateIds.Count >= take)
                    return;
            }
        }

        if (candidateIds.Count < take && kindFilter != ContactType.Organization)
        {
            var peopleRows = await dbContext
                .PersonProfiles.AsNoTracking()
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
                .Select(p => new { p.ContactId, p.FullName })
                .Take(probeLimit)
                .ToListAsync(cancellationToken);

            foreach (var row in peopleRows)
            {
                if (ContactFuzzySearchMatcher.IsMatch(row.FullName, null, term))
                {
                    candidateIds.Add(row.ContactId);
                    if (candidateIds.Count >= take)
                        return;
                }
            }
        }

        if (candidateIds.Count < take && kindFilter != ContactType.Person)
        {
            var orgRows = await dbContext
                .OrganizationProfiles.AsNoTracking()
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
                .Select(o => new { o.ContactId, o.LegalName })
                .Take(probeLimit)
                .ToListAsync(cancellationToken);

            foreach (var row in orgRows)
            {
                if (ContactFuzzySearchMatcher.IsMatch(row.LegalName, null, term))
                {
                    candidateIds.Add(row.ContactId);
                    if (candidateIds.Count >= take)
                        return;
                }
            }
        }
    }
}
