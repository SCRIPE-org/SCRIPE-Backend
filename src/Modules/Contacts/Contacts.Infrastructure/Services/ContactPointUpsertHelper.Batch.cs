using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.DataExchange;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// In-memory contact-point tracking, search variant generation, and primary flag promotion helpers for <see cref="ContactPointUpsertHelper"/>.
/// </summary>
internal static partial class ContactPointUpsertHelper
{
    public static ContactPoint? UpsertBatchContactPoint(
        ContactsDbContext dbContext,
        Guid contactId,
        Guid tenantId,
        ContactPointType type,
        string normalizedValue,
        bool isPrimary,
        Guid? actorId,
        DateTime utcNow,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByContact
    )
    {
        if (!trackedContactsByContact.TryGetValue(contactId, out var contactContacts))
        {
            contactContacts = [];
            trackedContactsByContact[contactId] = contactContacts;
        }

        var comparer =
            type == ContactPointType.Email
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
        var ofType = contactContacts.Where(c => c.Type == type).ToList();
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
            ContactId = contactId,
            Type = type,
            Value = normalizedValue,
            IsPrimary = isPrimary,
            CreatedAt = utcNow,
            CreatedBy = actorId,
        };
        dbContext.ContactPoints.Add(created);
        contactContacts.Add(created);
        return created;
    }

    public static List<string> BuildContactPointSearchVariants(
        IReadOnlyList<BatchContactEnsureRequestItem> items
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
                    ContactDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, raw) is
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
                    ContactDataExchangeHelpers.NormalizeContactValue(ContactPointType.Phone, raw) is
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

    private static async Task<HashSet<Guid>> LoadOwnedContactIdsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        List<Guid> distinctContactIds,
        CancellationToken cancellationToken
    )
    {
        var ownedContactIds = new HashSet<Guid>();
        foreach (var chunk in distinctContactIds.Chunk(200))
        {
            foreach (
                var pid in await dbContext
                    .Contacts.AsNoTracking()
                    .Where(p => p.TenantId == tenantId && !p.IsDeleted && chunk.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync(cancellationToken)
            )
                ownedContactIds.Add(pid);
        }
        return ownedContactIds;
    }

    private static async Task<Dictionary<Guid, List<ContactPoint>>> LoadTrackedContactsByContactAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        HashSet<Guid> ownedContactIds,
        CancellationToken cancellationToken
    )
    {
        var map = new Dictionary<Guid, List<ContactPoint>>();
        foreach (var chunk in ownedContactIds.Chunk(200))
        {
            foreach (
                var cp in await dbContext
                    .ContactPoints.Where(cp =>
                        cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.ContactId)
                    )
                    .ToListAsync(cancellationToken)
            )
            {
                if (!map.TryGetValue(cp.ContactId, out var list))
                {
                    list = [];
                    map[cp.ContactId] = list;
                }
                list.Add(cp);
            }
        }
        return map;
    }
}
