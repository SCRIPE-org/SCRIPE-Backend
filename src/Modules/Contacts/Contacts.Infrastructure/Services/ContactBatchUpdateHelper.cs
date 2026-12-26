using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Batch legal/display name synchronization helper for <see cref="CrmContactDirectoryWriteFacade"/>.
/// </summary>
internal static class ContactBatchUpdateHelper
{
    public static async Task UpdateContactsBatchInternalAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        IReadOnlyList<BatchContactUpdateRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var updatesByPartyId = new Dictionary<Guid, BatchContactUpdateRequestItem>();
        foreach (var item in items)
        {
            if (item.ContactId == Guid.Empty || string.IsNullOrWhiteSpace(item.LegalNameEn))
                continue;
            updatesByPartyId[item.ContactId] = item;
        }

        if (updatesByPartyId.Count == 0)
            return;

        var distinctIds = updatesByPartyId.Keys.ToList();
        var partiesById = new Dictionary<Guid, Contact>();
        var orgsByPartyId = new Dictionary<Guid, OrganizationProfile>();
        var peopleByPartyId = new Dictionary<Guid, PersonProfile>();

        foreach (var chunk in distinctIds.Chunk(200))
        {
            foreach (
                var p in await dbContext
                    .Contacts.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.Id)
                    )
                    .ToListAsync(cancellationToken)
            )
                partiesById[p.Id] = p;
            foreach (
                var o in await dbContext
                    .OrganizationProfiles.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.ContactId)
                    )
                    .ToListAsync(cancellationToken)
            )
                orgsByPartyId[o.ContactId] = o;
            foreach (
                var person in await dbContext
                    .PersonProfiles.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.ContactId)
                    )
                    .ToListAsync(cancellationToken)
            )
                peopleByPartyId[person.ContactId] = person;
        }

        var utcNow = DateTime.UtcNow;
        foreach (var (contactId, item) in updatesByPartyId)
        {
            if (!partiesById.TryGetValue(contactId, out var party))
                continue;

            var cleanName = item.LegalNameEn!.Trim();
            if (!string.Equals(party.DisplayName, cleanName, StringComparison.Ordinal))
            {
                party.DisplayName = cleanName;
                party.ModifiedAt = utcNow;
                party.ModifiedBy = actorId;
            }

            if (
                party.Type == ContactType.Organization
                && orgsByPartyId.TryGetValue(contactId, out var org)
            )
            {
                if (!string.Equals(org.LegalName, cleanName, StringComparison.Ordinal))
                {
                    org.LegalName = cleanName;
                    org.ModifiedAt = utcNow;
                    org.ModifiedBy = actorId;
                }
            }
            else if (
                party.Type == ContactType.Person
                && peopleByPartyId.TryGetValue(contactId, out var person)
            )
            {
                if (!string.Equals(person.FullName, cleanName, StringComparison.Ordinal))
                {
                    person.FullName = cleanName;
                    person.GivenName = cleanName;
                    person.ModifiedAt = utcNow;
                    person.ModifiedBy = actorId;
                }
            }
        }

        if (dbContext.ChangeTracker.HasChanges())
            await dbContext.SaveChangesAsync(cancellationToken);
    }
}
