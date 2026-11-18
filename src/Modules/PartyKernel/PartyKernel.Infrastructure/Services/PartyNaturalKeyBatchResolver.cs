using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.DataExchange;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Batch natural-key (name and email) Party resolution helper for <see cref="CrmPartyReadService"/>.
/// </summary>
internal static class PartyNaturalKeyBatchResolver
{
    public static async Task<CrmPartyBatchMatchResult> ResolvePartyIdsBatchAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        string partyKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken
    )
    {
        var byName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var byEmail = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var isPerson = string.Equals(partyKind, "Person", StringComparison.OrdinalIgnoreCase);
        var targetType = isPerson ? PartyType.Person : PartyType.Organization;

        await ResolveByNamesAsync(dbContext, tenantId, isPerson, targetType, names, byName, cancellationToken);
        await ResolveByEmailsAsync(dbContext, tenantId, targetType, emails, byEmail, cancellationToken);

        return new CrmPartyBatchMatchResult(byName, byEmail);
    }

    private static async Task ResolveByNamesAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        PartyType targetType,
        IReadOnlyCollection<string> names,
        Dictionary<string, Guid> byName,
        CancellationToken cancellationToken
    )
    {
        var cleanNames = names
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => n.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (cleanNames.Count == 0)
            return;

        var variants = PartyDataExchangeHelpers.BuildCaseVariants(cleanNames);
        await QueryNamesByExactListAsync(dbContext, tenantId, isPerson, targetType, variants, useLower: false, byName, cancellationToken);

        var unresolved = cleanNames.Where(n => !byName.ContainsKey(n)).ToList();
        if (unresolved.Count > 0)
        {
            var candidatePartyIds = await PartyDataExchangeHelpers.FindCandidatePartyIdsBySearchTermsAsync(
                dbContext, tenantId, targetType, unresolved, cancellationToken
            );
            foreach (var chunk in candidatePartyIds.Chunk(200))
            {
                var chunkIds = chunk.ToList();
                await HydrateMatchedNamesByIdsAsync(dbContext, tenantId, isPerson, targetType, chunkIds, byName, cancellationToken);
            }
        }

        var stillUnresolved = cleanNames.Where(n => !byName.ContainsKey(n)).ToList();
        if (stillUnresolved.Count > 0)
        {
            var lowerNames = stillUnresolved.Select(n => n.ToLowerInvariant()).Distinct(StringComparer.Ordinal).ToList();
            await QueryNamesByExactListAsync(dbContext, tenantId, isPerson, targetType, lowerNames, useLower: true, byName, cancellationToken);
        }
    }

    private static async Task QueryNamesByExactListAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        PartyType targetType,
        IReadOnlyCollection<string> probes,
        bool useLower,
        Dictionary<string, Guid> byName,
        CancellationToken cancellationToken
    )
    {
        foreach (var chunk in probes.Chunk(200))
        {
            var chunkList = chunk.ToList();
            if (isPerson)
            {
                var found = await dbContext.PartyPeople
                    .AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId && !p.IsDeleted && p.FullName != null
                        && (useLower ? chunkList.Contains(p.FullName.ToLower()) : chunkList.Contains(p.FullName))
                    )
                    .Select(p => new { p.FullName, p.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found) byName.TryAdd(f.FullName!.Trim(), f.PartyId);
            }
            else
            {
                var found = await dbContext.PartyOrganizations
                    .AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId && !o.IsDeleted
                        && (useLower ? chunkList.Contains(o.LegalName.ToLower()) : chunkList.Contains(o.LegalName))
                    )
                    .Select(o => new { o.LegalName, o.PartyId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found) byName.TryAdd(f.LegalName.Trim(), f.PartyId);
            }

            var parties = await dbContext.Parties
                .AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId && !p.IsDeleted && p.Type == targetType
                    && (useLower ? chunkList.Contains(p.DisplayName.ToLower()) : chunkList.Contains(p.DisplayName))
                )
                .Select(p => new { p.DisplayName, p.Id })
                .ToListAsync(cancellationToken);
            foreach (var p in parties) byName.TryAdd(p.DisplayName.Trim(), p.Id);
        }
    }

    private static async Task HydrateMatchedNamesByIdsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        PartyType targetType,
        List<Guid> chunkIds,
        Dictionary<string, Guid> byName,
        CancellationToken cancellationToken
    )
    {
        if (isPerson)
        {
            var found = await dbContext.PartyPeople
                .AsNoTracking()
                .Where(p => p.TenantId == tenantId && !p.IsDeleted && chunkIds.Contains(p.PartyId) && p.FullName != null)
                .Select(p => new { p.FullName, p.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found) byName.TryAdd(f.FullName!.Trim(), f.PartyId);
        }
        else
        {
            var found = await dbContext.PartyOrganizations
                .AsNoTracking()
                .Where(o => o.TenantId == tenantId && !o.IsDeleted && chunkIds.Contains(o.PartyId))
                .Select(o => new { o.LegalName, o.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found) byName.TryAdd(f.LegalName.Trim(), f.PartyId);
        }

        var parties = await dbContext.Parties
            .AsNoTracking()
            .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.Type == targetType && chunkIds.Contains(p.Id))
            .Select(p => new { p.DisplayName, p.Id })
            .ToListAsync(cancellationToken);
        foreach (var p in parties) byName.TryAdd(p.DisplayName.Trim(), p.Id);
    }

    private static async Task ResolveByEmailsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType targetType,
        IReadOnlyCollection<string> emails,
        Dictionary<string, Guid> byEmail,
        CancellationToken cancellationToken
    )
    {
        var emailVariants = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rawEmail in emails)
        {
            if (string.IsNullOrWhiteSpace(rawEmail)) continue;
            var trimmed = rawEmail.Trim();
            emailVariants.Add(trimmed);
            emailVariants.Add(trimmed.ToLowerInvariant());
            if (PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, trimmed) is { } norm)
                emailVariants.Add(norm);
        }

        await QueryEmailChunksAsync(dbContext, tenantId, targetType, emailVariants, useLower: false, byEmail, cancellationToken);

        var remaining = emails
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e.Trim())
            .Where(e => !byEmail.ContainsKey(e))
            .Select(e => e.ToLowerInvariant())
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (remaining.Count > 0)
            await QueryEmailChunksAsync(dbContext, tenantId, targetType, remaining, useLower: true, byEmail, cancellationToken);
    }

    private static async Task QueryEmailChunksAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        PartyType targetType,
        IReadOnlyCollection<string> probes,
        bool useLower,
        Dictionary<string, Guid> byEmail,
        CancellationToken cancellationToken
    )
    {
        foreach (var chunk in probes.Chunk(200))
        {
            var chunkList = chunk.ToList();
            var foundCps = await dbContext.ContactPoints
                .AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId && !cp.IsDeleted && cp.Type == ContactPointType.Email
                    && (useLower ? chunkList.Contains(cp.Value.ToLower()) : chunkList.Contains(cp.Value))
                )
                .Select(cp => new { cp.Value, cp.PartyId })
                .ToListAsync(cancellationToken);
            if (foundCps.Count == 0)
                continue;

            var validPartyIds = new HashSet<Guid>();
            foreach (var pChunk in foundCps.Select(c => c.PartyId).Distinct().Chunk(200))
            {
                var pChunkIds = pChunk.ToList();
                var ids = await dbContext.Parties
                    .AsNoTracking()
                    .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.Type == targetType && pChunkIds.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken);
                foreach (var id in ids) validPartyIds.Add(id);
            }

            foreach (var cp in foundCps)
            {
                if (validPartyIds.Contains(cp.PartyId))
                    byEmail.TryAdd(cp.Value.Trim(), cp.PartyId);
            }
        }
    }
}
