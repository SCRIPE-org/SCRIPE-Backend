using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.DataExchange;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// In-memory contact-point tracking, search variant generation, and primary flag promotion helpers for <see cref="PartyContactPointUpsertHelper"/>.
/// </summary>
internal static partial class PartyContactPointUpsertHelper
{
    public static ContactPoint? UpsertBatchContactPoint(
        PartyKernelDbContext dbContext,
        Guid partyId,
        Guid tenantId,
        ContactPointType type,
        string normalizedValue,
        bool isPrimary,
        Guid? actorId,
        DateTime utcNow,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByParty
    )
    {
        if (!trackedContactsByParty.TryGetValue(partyId, out var partyContacts))
        {
            partyContacts = [];
            trackedContactsByParty[partyId] = partyContacts;
        }

        var comparer =
            type == ContactPointType.Email
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        var ofType = partyContacts.Where(c => c.Type == type).ToList();
        var exactMatch = ofType.FirstOrDefault(c =>
            string.Equals(c.Value, normalizedValue, comparer)
        );

        if (exactMatch is not null)
        {
            PromotePrimaryFlagsIfNeeded(
                ofType,
                exactMatch,
                normalizedValue,
                isPrimary,
                actorId,
                utcNow
            );
            return null;
        }

        if (isPrimary)
        {
            var existingPrimary = ofType.FirstOrDefault(c => c.IsPrimary);
            if (existingPrimary is not null)
            {
                existingPrimary.Value = normalizedValue;
                existingPrimary.ModifiedAt = utcNow;
                existingPrimary.ModifiedBy = actorId;
                return null;
            }
        }

        var created = new ContactPoint
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PartyId = partyId,
            Type = type,
            Value = normalizedValue,
            IsPrimary = isPrimary,
            CreatedAt = utcNow,
            CreatedBy = actorId,
        };
        dbContext.ContactPoints.Add(created);
        partyContacts.Add(created);
        return created;
    }

    public static List<string> BuildContactPointSearchVariants(
        IReadOnlyList<BatchPartyEnsureRequestItem> items
    )
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (!string.IsNullOrWhiteSpace(item.PrimaryEmail))
            {
                var raw = item.PrimaryEmail.Trim();
                set.Add(raw);
                set.Add(raw.ToLowerInvariant());
                if (
                    PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, raw) is
                    { } normEmail
                )
                {
                    set.Add(normEmail);
                    set.Add(normEmail.ToLowerInvariant());
                }
            }

            if (!string.IsNullOrWhiteSpace(item.PrimaryPhone))
            {
                var raw = item.PrimaryPhone.Trim();
                set.Add(raw);
                if (
                    PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Phone, raw) is
                    { } normPhone
                )
                    set.Add(normPhone);
            }
        }

        return set.ToList();
    }

    private static ContactPointType ParseContactPointType(string kind, string value) =>
        Enum.TryParse<ContactPointType>(kind, true, out var parsedType)
            ? parsedType
            : (value.Contains('@') ? ContactPointType.Email : ContactPointType.Phone);

    private static bool PromotePrimaryFlagsIfNeeded(
        List<ContactPoint> candidates,
        ContactPoint target,
        string normalizedValue,
        bool isPrimary,
        Guid? actorId,
        DateTime utcNow
    )
    {
        var dirty = false;
        if (isPrimary)
        {
            foreach (var otherPrimary in candidates.Where(cp => cp.IsPrimary && cp.Id != target.Id))
            {
                otherPrimary.IsPrimary = false;
                otherPrimary.ModifiedAt = utcNow;
                otherPrimary.ModifiedBy = actorId;
                dirty = true;
            }
            if (!target.IsPrimary)
            {
                target.IsPrimary = true;
                dirty = true;
            }
        }
        if (!string.Equals(target.Value, normalizedValue, StringComparison.Ordinal))
        {
            target.Value = normalizedValue;
            dirty = true;
        }
        if (dirty)
        {
            target.ModifiedAt = utcNow;
            target.ModifiedBy = actorId;
        }
        return dirty;
    }

    private static async Task<HashSet<Guid>> LoadOwnedPartyIdsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        List<Guid> distinctPartyIds,
        CancellationToken cancellationToken
    )
    {
        var ownedPartyIds = new HashSet<Guid>();
        foreach (var chunk in distinctPartyIds.Chunk(200))
        {
            foreach (
                var pid in await dbContext
                    .Parties.AsNoTracking()
                    .Where(p => p.TenantId == tenantId && !p.IsDeleted && chunk.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken)
            )
                ownedPartyIds.Add(pid);
        }
        return ownedPartyIds;
    }

    private static async Task<Dictionary<Guid, List<ContactPoint>>> LoadTrackedContactsByPartyAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        HashSet<Guid> ownedPartyIds,
        CancellationToken cancellationToken
    )
    {
        var map = new Dictionary<Guid, List<ContactPoint>>();
        foreach (var chunk in ownedPartyIds.Chunk(200))
        {
            foreach (
                var cp in await dbContext
                    .ContactPoints.Where(cp =>
                        cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.PartyId)
                    )
                    .ToListAsync(cancellationToken)
            )
            {
                if (!map.TryGetValue(cp.PartyId, out var list))
                {
                    list = [];
                    map[cp.PartyId] = list;
                }
                list.Add(cp);
            }
        }
        return map;
    }
}
