using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Batch natural-key (name and email) Contact resolution helper for <see cref="CrmContactDirectoryReadService"/>.
/// </summary>
internal static partial class ContactNaturalKeyBatchResolver
{
    public static async Task<CrmContactBatchMatchResult> ResolveContactIdsBatchAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        string contactKind,
        IReadOnlyCollection<string> names,
        IReadOnlyCollection<string> emails,
        CancellationToken cancellationToken
    )
    {
        var byName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var byEmail = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var isPerson = string.Equals(contactKind, "Person", StringComparison.OrdinalIgnoreCase);
        var targetType = isPerson ? ContactType.Person : ContactType.Organization;

        await ResolveByNamesAsync(
            dbContext,
            tenantId,
            isPerson,
            targetType,
            names,
            byName,
            cancellationToken
        );
        await ResolveByEmailsAsync(
            dbContext,
            tenantId,
            targetType,
            emails,
            byEmail,
            cancellationToken
        );

        return new CrmContactBatchMatchResult(byName, byEmail);
    }

    private static async Task ResolveByNamesAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        ContactType targetType,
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

        var variants = ContactDataExchangeHelpers.BuildCaseVariants(cleanNames);
        await QueryNamesByExactListAsync(
            dbContext,
            tenantId,
            isPerson,
            targetType,
            variants,
            useLower: false,
            byName,
            cancellationToken
        );

        var unresolved = cleanNames.Where(n => !byName.ContainsKey(n)).ToList();
        if (unresolved.Count > 0)
        {
            var candidateContactIds =
                await ContactDataExchangeHelpers.FindCandidateContactIdsBySearchTermsAsync(
                    dbContext,
                    tenantId,
                    targetType,
                    unresolved,
                    cancellationToken
                );
            foreach (var chunk in candidateContactIds.Chunk(200))
            {
                var chunkIds = chunk.ToList();
                await HydrateMatchedNamesByIdsAsync(
                    dbContext,
                    tenantId,
                    isPerson,
                    targetType,
                    chunkIds,
                    byName,
                    cancellationToken
                );
            }
        }

        var stillUnresolved = cleanNames.Where(n => !byName.ContainsKey(n)).ToList();
        if (stillUnresolved.Count > 0)
        {
            var lowerNames = stillUnresolved
                .Select(n => n.ToLowerInvariant())
                .Distinct(StringComparer.Ordinal)
                .ToList();
            await QueryNamesByExactListAsync(
                dbContext,
                tenantId,
                isPerson,
                targetType,
                lowerNames,
                useLower: true,
                byName,
                cancellationToken
            );
        }
    }

    private static async Task QueryNamesByExactListAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        ContactType targetType,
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
                var found = await dbContext
                    .PersonProfiles.AsNoTracking()
                    .Where(p =>
                        p.TenantId == tenantId
                        && !p.IsDeleted
                        && p.FullName != null
                        && (
                            useLower
                                ? chunkList.Contains(p.FullName.ToLower())
                                : chunkList.Contains(p.FullName)
                        )
                    )
                    .Select(p => new { p.FullName, p.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    byName.TryAdd(f.FullName!.Trim(), f.ContactId);
            }
            else
            {
                var found = await dbContext
                    .OrganizationProfiles.AsNoTracking()
                    .Where(o =>
                        o.TenantId == tenantId
                        && !o.IsDeleted
                        && (
                            useLower
                                ? chunkList.Contains(o.LegalName.ToLower())
                                : chunkList.Contains(o.LegalName)
                        )
                    )
                    .Select(o => new { o.LegalName, o.ContactId })
                    .ToListAsync(cancellationToken);
                foreach (var f in found)
                    byName.TryAdd(f.LegalName.Trim(), f.ContactId);
            }

            var contacts = await dbContext
                .Contacts.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && p.Type == targetType
                    && (
                        useLower
                            ? chunkList.Contains(p.DisplayName.ToLower())
                            : chunkList.Contains(p.DisplayName)
                    )
                )
                .Select(p => new { p.DisplayName, p.Id })
                .ToListAsync(cancellationToken);
            foreach (var p in contacts)
                byName.TryAdd(p.DisplayName.Trim(), p.Id);
        }
    }

    private static async Task HydrateMatchedNamesByIdsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        bool isPerson,
        ContactType targetType,
        List<Guid> chunkIds,
        Dictionary<string, Guid> byName,
        CancellationToken cancellationToken
    )
    {
        if (isPerson)
        {
            var found = await dbContext
                .PersonProfiles.AsNoTracking()
                .Where(p =>
                    p.TenantId == tenantId
                    && !p.IsDeleted
                    && chunkIds.Contains(p.ContactId)
                    && p.FullName != null
                )
                .Select(p => new { p.FullName, p.ContactId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                byName.TryAdd(f.FullName!.Trim(), f.ContactId);
        }
        else
        {
            var found = await dbContext
                .OrganizationProfiles.AsNoTracking()
                .Where(o =>
                    o.TenantId == tenantId && !o.IsDeleted && chunkIds.Contains(o.ContactId)
                )
                .Select(o => new { o.LegalName, o.ContactId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                byName.TryAdd(f.LegalName.Trim(), f.ContactId);
        }

        var contacts = await dbContext
            .Contacts.AsNoTracking()
            .Where(p =>
                p.TenantId == tenantId
                && !p.IsDeleted
                && p.Type == targetType
                && chunkIds.Contains(p.Id)
            )
            .Select(p => new { p.DisplayName, p.Id })
            .ToListAsync(cancellationToken);
        foreach (var p in contacts)
            byName.TryAdd(p.DisplayName.Trim(), p.Id);
    }
}
