using System.Globalization;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Sargable name deduplication and quota-usage lookup helpers for <see cref="CrmPartyWriteFacade"/>.
/// </summary>
internal static class PartyBatchDeduplicationMatcher
{
    public static async Task<(PartyTenantUsage? Usage, int MaxParties)> PreparePartyUsageAsync(
        PartyKernelDbContext dbContext,
        IFeatureChecker? featureChecker,
        Guid tenantId,
        CancellationToken cancellationToken
    )
    {
        if (featureChecker is null)
            return (null, -1);

        var maxParties = await featureChecker.GetLimitAsync(
            tenantId,
            "PartyKernel.Parties.MaxPerTenant",
            cancellationToken
        );
        if (maxParties < 0)
            return (null, maxParties);

        var usage = await dbContext.PartyTenantUsages.FirstOrDefaultAsync(
            x => x.TenantId == tenantId,
            cancellationToken
        );
        if (usage is null)
        {
            var activeCount = await dbContext.Parties.CountAsync(
                x => x.TenantId == tenantId && !x.IsDeleted,
                cancellationToken
            );
            usage = PartyTenantUsage.Initialize(tenantId, activeCount);
            dbContext.PartyTenantUsages.Add(usage);
        }

        return (usage, maxParties);
    }

    public static async Task<Guid?> FindExistingPartyByNameAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType partyType,
        string cleanName,
        CancellationToken cancellationToken
    )
    {
        var map = await FindPartiesByNamesBatchAsync(
            dbContext,
            tenantId,
            partyType,
            [cleanName],
            cancellationToken
        );
        return map.TryGetValue(cleanName, out var partyId) ? partyId : null;
    }

    public static async Task<Dictionary<string, Guid>> FindPartiesByNamesBatchAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType partyType,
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
            partyType,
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
            partyType,
            unresolved,
            cancellationToken
        );
        if (candidatePartyIds.Count == 0)
            return result;

        await HydrateNamesByCandidateIdsAsync(
            dbContext,
            tenantId,
            partyType,
            candidatePartyIds,
            result,
            cancellationToken
        );

        return result;
    }

    private static async Task QueryByExactVariantsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType partyType,
        List<string> variants,
        Dictionary<string, Guid> result,
        CancellationToken cancellationToken
    )
    {
        if (partyType == PartyType.Person)
        {
            foreach (var chunk in variants.Chunk(200))
            {
                var found = await dbContext
                    .PartyPeople.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && p.FullName != null
                        && chunk.Contains(p.FullName)
                    )
                    .Select(p => new { p.FullName, p.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                {
                    if (f.FullName is not null)
                        result.TryAdd(f.FullName, f.PartyId);
                }
            }
        }
        else
        {
            foreach (var chunk in variants.Chunk(200))
            {
                var found = await dbContext
                    .PartyOrganizations.AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.LegalName)
                    )
                    .Select(o => new { o.LegalName, o.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.LegalName, f.PartyId);
            }
        }

        foreach (var chunk in variants.Chunk(200))
        {
            var foundParties = await dbContext
                .Parties.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.Type == partyType
                    && chunk.Contains(p.DisplayName)
                )
                .Select(p => new { p.DisplayName, p.Id })
                .ToListAsync(cancellationToken);
            foreach (var p in foundParties)
                result.TryAdd(p.DisplayName, p.Id);
        }
    }

    private static async Task<HashSet<Guid>> QueryCandidatePartyIdsBySearchTermsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType partyType,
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
                ) in PartyLookupSearchCandidateTerms.BuildVersionedQueryTokenTerms(name)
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
                .PartyLookupSearchTerms.AsNoTracking()
                .Where(t =>
                    t.TenantId == tenantId && t.PartyType == partyType && termChunk.Contains(t.Term)
                )
                .Select(t => t.PartyId)
                .Distinct()
                .ToListAsync(cancellationToken);
            foreach (var id in ids)
                candidatePartyIds.Add(id);
        }

        return candidatePartyIds;
    }

    private static async Task HydrateNamesByCandidateIdsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType partyType,
        HashSet<Guid> candidatePartyIds,
        Dictionary<string, Guid> result,
        CancellationToken cancellationToken
    )
    {
        foreach (var idChunk in candidatePartyIds.Chunk(200))
        {
            if (partyType == PartyType.Person)
            {
                var found = await dbContext
                    .PartyPeople.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && idChunk.Contains(p.PartyId)
                        && p.FullName != null
                    )
                    .Select(p => new { p.FullName, p.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.FullName!, f.PartyId);
            }
            else
            {
                var found = await dbContext
                    .PartyOrganizations.AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId && !o.IsDeleted && idChunk.Contains(o.PartyId)
                    )
                    .Select(o => new { o.LegalName, o.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    result.TryAdd(f.LegalName, f.PartyId);
            }

            var parties = await dbContext
                .Parties.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.Type == partyType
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
