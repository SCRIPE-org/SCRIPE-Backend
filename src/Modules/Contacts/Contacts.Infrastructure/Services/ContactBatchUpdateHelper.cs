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
        var updatesByContactId = new Dictionary<Guid, BatchContactUpdateRequestItem>();
        foreach (var item in items)
        {
            if (item.ContactId == Guid.Empty || string.IsNullOrWhiteSpace(item.LegalNameEn))
                continue;
            updatesByContactId[item.ContactId] = item;
        }

        if (updatesByContactId.Count == 0)
            return;

        var distinctIds = updatesByContactId.Keys.ToList();
        var contactsById = new Dictionary<Guid, Contact>();
        var orgsByContactId = new Dictionary<Guid, OrganizationProfile>();
        var peopleByContactId = new Dictionary<Guid, PersonProfile>();

        foreach (var chunk in distinctIds.Chunk(200))
        {
            foreach (
                var p in await dbContext
                    .Contacts.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.Id)
                    )
                    .ToListAsync(cancellationToken)
            )
                contactsById[p.Id] = p;
            foreach (
                var o in await dbContext
                    .OrganizationProfiles.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.ContactId)
                    )
                    .ToListAsync(cancellationToken)
            )
                orgsByContactId[o.ContactId] = o;
            foreach (
                var person in await dbContext
                    .PersonProfiles.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.ContactId)
                    )
                    .ToListAsync(cancellationToken)
            )
                peopleByContactId[person.ContactId] = person;
        }

        var utcNow = DateTime.UtcNow;
        foreach (var (contactId, item) in updatesByContactId)
        {
            if (!contactsById.TryGetValue(contactId, out var contact))
                continue;

            var cleanName = item.LegalNameEn!.Trim();
            if (!string.Equals(contact.DisplayName, cleanName, StringComparison.Ordinal))
            {
                contact.DisplayName = cleanName;
                contact.ModifiedAt = utcNow;
                contact.ModifiedBy = actorId;
            }

            if (
                contact.Type == ContactType.Organization
                && orgsByContactId.TryGetValue(contactId, out var org)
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
                contact.Type == ContactType.Person
                && peopleByContactId.TryGetValue(contactId, out var person)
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
