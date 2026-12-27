using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Batch summary and contact-point hydration helpers for <see cref="CrmContactDirectoryReadService"/>.
/// </summary>
internal static class ContactSummaryBatchHydrator
{
    public static async Task<CrmContactMaskedSummaryDto?> GetContactSummaryAsync(
        ContactsDbContext dbContext,
        Guid? tenantId,
        Guid contactId,
        CancellationToken cancellationToken
    )
    {
        var contact = await dbContext
            .Contacts.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Id == contactId && p.TenantId == tenantId && !p.IsDeleted,
                cancellationToken
            );

        if (contact is null)
            return null;

        var legalNameEn = contact.DisplayName;
        if (contact.Type == ContactType.Organization)
        {
            var org = await dbContext
                .OrganizationProfiles.AsNoTracking()
                .FirstOrDefaultAsync(
                    o => o.ContactId == contactId && o.TenantId == tenantId && !o.IsDeleted,
                    cancellationToken
                );
            if (org is not null && !string.IsNullOrWhiteSpace(org.LegalName))
                legalNameEn = org.LegalName;
        }
        else
        {
            var person = await dbContext
                .PersonProfiles.AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.ContactId == contactId && p.TenantId == tenantId && !p.IsDeleted,
                    cancellationToken
                );
            if (person is not null)
                legalNameEn = person.FullName ?? person.GivenName ?? contact.DisplayName;
        }

        return new CrmContactMaskedSummaryDto(
            contact.Id,
            legalNameEn,
            null,
            contact.Type.ToString(),
            !contact.IsDeleted
        );
    }

    public static async Task<
        IReadOnlyDictionary<Guid, CrmContactMaskedSummaryDto>
    > GetContactSummariesBatchAsync(
        ContactsDbContext dbContext,
        Guid? tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken
    )
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty || contactIds.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var distinctIds = contactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, CrmContactMaskedSummaryDto>();

        var contacts = new List<Contact>(distinctIds.Count);
        foreach (var chunk in distinctIds.Chunk(200))
        {
            var found = await dbContext
                .Contacts.AsNoTracking()
                .Where(p => p.TenantId == tenantId.Value && !p.IsDeleted && chunk.Contains(p.Id))
                .ToListAsync(cancellationToken);
            contacts.AddRange(found);
        }

        var summaries = await HydrateSummariesAsync(
            dbContext,
            contacts,
            tenantId.Value,
            cancellationToken
        );
        return summaries.ToDictionary(s => s.ContactId);
    }

    public static async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmContactPointDto>>
    > GetContactPointsBatchAsync(
        ContactsDbContext dbContext,
        Guid? tenantId,
        IReadOnlyCollection<Guid> contactIds,
        CancellationToken cancellationToken
    )
    {
        var result = new Dictionary<Guid, IReadOnlyList<CrmContactPointDto>>();
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty || contactIds.Count == 0)
            return result;

        var distinctIds = contactIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return result;

        var grouped = new Dictionary<Guid, List<CrmContactPointDto>>(distinctIds.Count);
        foreach (var id in distinctIds)
            grouped[id] = [];

        foreach (var chunk in distinctIds.Chunk(200))
        {
            var cps = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId.Value && !cp.IsDeleted && chunk.Contains(cp.ContactId)
                )
                .ToListAsync(cancellationToken);

            foreach (var cp in cps)
            {
                grouped[cp.ContactId]
                    .Add(
                        new CrmContactPointDto(
                            cp.Id,
                            cp.ContactId,
                            cp.Type.ToString(),
                            cp.Value,
                            cp.IsPrimary,
                            true
                        )
                    );
            }
        }

        foreach (var (pid, list) in grouped)
            result[pid] = list;

        return result;
    }

    public static async Task<List<CrmContactMaskedSummaryDto>> HydrateSummariesAsync(
        ContactsDbContext dbContext,
        IReadOnlyList<Contact> contacts,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (contacts.Count == 0)
            return [];

        var orgIds = contacts
            .Where(p => p.Type == ContactType.Organization)
            .Select(p => p.Id)
            .ToList();
        var personIds = contacts
            .Where(p => p.Type != ContactType.Organization)
            .Select(p => p.Id)
            .ToList();

        var orgNames = new Dictionary<Guid, string>(orgIds.Count);
        foreach (var chunk in orgIds.Chunk(200))
        {
            var orgs = await dbContext
                .OrganizationProfiles.AsNoTracking()
                .Where(o => o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.ContactId))
                .Select(o => new { o.ContactId, o.LegalName })
                .ToListAsync(ct);
            foreach (var org in orgs)
                orgNames[org.ContactId] = org.LegalName;
        }

        var personNames = new Dictionary<Guid, string>(personIds.Count);
        foreach (var chunk in personIds.Chunk(200))
        {
            var people = await dbContext
                .PersonProfiles.AsNoTracking()
                .Where(p => p.TenantId == tenantId && !p.IsDeleted && chunk.Contains(p.ContactId))
                .Select(p => new { p.ContactId, Name = p.FullName ?? p.GivenName })
                .Where(p => p.Name != null)
                .ToListAsync(ct);
            foreach (var person in people)
                personNames[person.ContactId] = person.Name!;
        }

        var contactMap = await LoadPrimaryContactsMapAsync(
            dbContext,
            contacts.Select(p => p.Id).ToList(),
            tenantId,
            ct
        );
        var results = new List<CrmContactMaskedSummaryDto>(contacts.Count);
        foreach (var contact in contacts)
        {
            var legalNameEn = contact.DisplayName;
            if (
                contact.Type == ContactType.Organization
                && orgNames.TryGetValue(contact.Id, out var orgName)
                && !string.IsNullOrWhiteSpace(orgName)
            )
                legalNameEn = orgName;
            else if (
                contact.Type != ContactType.Organization
                && personNames.TryGetValue(contact.Id, out var personName)
                && !string.IsNullOrWhiteSpace(personName)
            )
                legalNameEn = personName;

            contactMap.TryGetValue(contact.Id, out var primaryChannels);
            results.Add(
                new CrmContactMaskedSummaryDto(
                    contact.Id,
                    legalNameEn,
                    null,
                    contact.Type.ToString(),
                    !contact.IsDeleted && contact.IsActive,
                    primaryChannels.Email,
                    primaryChannels.Phone
                )
            );
        }

        return results;
    }

    private static async Task<
        Dictionary<Guid, (string? Email, string? Phone)>
    > LoadPrimaryContactsMapAsync(
        ContactsDbContext dbContext,
        List<Guid> contactIds,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var contactMap = new Dictionary<Guid, (string? Email, string? Phone)>();
        foreach (var chunk in contactIds.Chunk(200))
        {
            var found = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && chunk.Contains(cp.ContactId)
                    && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                )
                .OrderByDescending(cp => cp.IsPrimary)
                .Select(cp => new
                {
                    cp.ContactId,
                    cp.Type,
                    cp.Value,
                })
                .ToListAsync(ct);

            foreach (var cp in found)
            {
                contactMap.TryGetValue(cp.ContactId, out var current);
                var email =
                    cp.Type == ContactPointType.Email && string.IsNullOrWhiteSpace(current.Email)
                        ? cp.Value
                        : current.Email;
                var phone =
                    cp.Type == ContactPointType.Phone && string.IsNullOrWhiteSpace(current.Phone)
                        ? cp.Value
                        : current.Phone;
                contactMap[cp.ContactId] = (email, phone);
            }
        }
        return contactMap;
    }
}
