using System.Globalization;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Sargable name deduplication and quota-usage lookup helpers for <see cref="CrmContactDirectoryWriteFacade"/>.
/// </summary>
internal static class ContactBatchDeduplicationMatcher
{
    public static async Task<(ContactTenantUsage? Usage, int MaxParties)> PreparePartyUsageAsync(
        ContactsDbContext dbContext,
        IFeatureChecker? featureChecker,
        Guid tenantId,
        CancellationToken cancellationToken
    )
    {
        if (featureChecker is null)
            return (null, -1);

        var maxParties = await featureChecker.GetLimitAsync(
            tenantId,
            "Contacts.Contacts.MaxPerTenant",
            cancellationToken
        );
        if (maxParties < 0)
            return (null, maxParties);

        var usage = await dbContext.ContactTenantUsages.FirstOrDefaultAsync(
            x => x.TenantId == tenantId,
            cancellationToken
        );
        if (usage is null)
        {
            var activeCount = await dbContext.Contacts.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                cancellationToken
            );
            usage = ContactTenantUsage.Initialize(tenantId, activeCount);
            dbContext.ContactTenantUsages.Add(usage);
        }

        return (usage, maxParties);
    }

    public static async Task<Guid?> FindExistingContactByNameAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType contactType,
        string cleanName,
        CancellationToken cancellationToken
    )
    {
        var map = await FindPartiesByNamesBatchAsync(
            dbContext,
            tenantId,
            contactType,
            [cleanName],
            cancellationToken
        );
        return map.TryGetValue(cleanName, out var contactId) ? contactId : null;
    }

    public static async Task<Dictionary<string, Guid>> FindPartiesByNamesBatchAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType contactType,
        IReadOnlyCollection<string> names,
        CancellationToken cancellationToken
    )
    {
        var result = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        if (names.Count == 0)
            return result;

        var variants = BuildCaseVariants(names);
        await QueryByExactVariantsAsync(
            dbContext,
            tenantId,
            contactType,
            variants,
            result,
            cancellationToken
        );

        var unresolved = names.Where(n => !result.ContainsKey(n)).ToList();
        if (unresolved.Count == 0)
            return result;

        var candidatePartyIds = await QueryCandidatePartyIdsBySearchTermsAsync(
            dbContext,
            tenantId,
            contactType,
            unresolved,
            cancellationToken
        );
        if (candidatePartyIds.Count == 0)
            return result;

        await HydrateNamesByCandidateIdsAsync(
            dbContext,
            tenantId,
            contactType,
            candidatePartyIds,
            result,
            cancellationToken
        );

        return result;
    }

    private static async Task QueryByExactVariantsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType contactType,
        List<string> variants,
        Dictionary<string, Guid> result,
        CancellationToken cancellationToken
    )
    {
        if (contactType == ContactType.Person)
        {
            foreach (var chunk in variants.Chunk(200))
            {
                var found = await dbContext
                    .PersonProfiles.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && p.FullName != null
                        && chunk.Contains(p.FullName)
                    )
                    .Select(p => new { p.FullName, p.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                {
                    if (f.FullName is not null)
                        result.TryAdd(f.FullName, f.ContactId);
                }
            }
        }
        else
        {
            foreach (var chunk in variants.Chunk(200))
            {
                var found = await dbContext
                    .OrganizationProfiles.AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.LegalName)
                    )
                    .Select(o => new { o.LegalName, o.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.LegalName, f.ContactId);
            }
        }

        foreach (var chunk in variants.Chunk(200))
        {
            var foundParties = await dbContext
                .Contacts.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.Type == contactType
                    && chunk.Contains(p.DisplayName)
                )
                .Select(p => new { p.DisplayName, p.Id })
                .ToListAsync(cancellationToken);
            foreach (var p in foundParties)
                result.TryAdd(p.DisplayName, p.Id);
        }
    }

    private static async Task<HashSet<Guid>> QueryCandidatePartyIdsBySearchTermsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType contactType,
        List<string> unresolved,
        CancellationToken cancellationToken
    )
    {
        var searchTerms = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in unresolved)
        {
            foreach (
                var (
                    _,
                    tokenTerms
                ) in ContactLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(name)
            )
            {
                if (tokenTerms.Count == 0)
                    continue;
                foreach (var t in tokenTerms[0])
                    searchTerms.Add(t);
            }
        }

        var candidatePartyIds = new HashSet<Guid>();
        if (searchTerms.Count == 0)
            return candidatePartyIds;

        foreach (var termChunk in searchTerms.Chunk(200))
        {
            var ids = await dbContext
                .ContactLookupSearchTerms.AsNoTracking()
                .Where(t =>
                    t.TenantId == tenantId
                    && t.ContactType == contactType
                    && termChunk.Contains(t.Term)
                )
                .Select(t => t.ContactId)
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var id in ids)
                candidatePartyIds.Add(id);
        }

        return candidatePartyIds;
    }

    private static async Task HydrateNamesByCandidateIdsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        ContactType contactType,
        HashSet<Guid> candidatePartyIds,
        Dictionary<string, Guid> result,
        CancellationToken cancellationToken
    )
    {
        foreach (var idChunk in candidatePartyIds.Chunk(200))
        {
            if (contactType == ContactType.Person)
            {
                var found = await dbContext
                    .PersonProfiles.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && idChunk.Contains(p.ContactId)
                        && p.FullName != null
                    )
                    .Select(p => new { p.FullName, p.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.FullName!, f.ContactId);
            }
            else
            {
                var found = await dbContext
                    .OrganizationProfiles.AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId && !o.IsDeleted && idChunk.Contains(o.ContactId)
                    )
                    .Select(o => new { o.LegalName, o.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.LegalName, f.ContactId);
            }

            var parties = await dbContext
                .Contacts.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.Type == contactType
                    && idChunk.Contains(p.Id)
                )
                .Select(p => new { p.DisplayName, p.Id })
                .ToListAsync(cancellationToken);
            foreach (var p in parties)
                result.TryAdd(p.DisplayName, p.Id);
        }
    }

    private static List<string> BuildCaseVariants(IReadOnlyCollection<string> inputs)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var textInfo = CultureInfo.InvariantCulture.TextInfo;
        foreach (var raw in inputs)
        {
            var s = raw.Trim();
            if (s.Length == 0)
                continue;
            set.Add(s);
            var lower = s.ToLowerInvariant();
            set.Add(lower);
            set.Add(s.ToUpperInvariant());
            set.Add(textInfo.ToTitleCase(lower));
        }

        return set.ToList();
    }
}
