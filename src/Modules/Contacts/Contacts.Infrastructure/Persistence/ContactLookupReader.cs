using Contacts.Application.Abstractions;
using Contacts.Application.Services;
using Contacts.Domain.Enums;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Canonical Contact selector adapter over the shared Contact name-search index. It keeps the existing
/// Quick Contact wire contract (encrypted root Contact IDs) while using the same tenant-scoped search
/// and matching semantics as the shared entity picker.
/// </summary>
public sealed class ContactLookupReader(
    ContactsDbContext context,
    IContactEntityLookupReader entityLookupReader
) : IContactLookupReader
{
    public async Task<PagedResult<ContactLookupRecord>> SearchAsync(
        Guid tenantId,
        ContactType type,
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default
    )
    {
        var entityTypeKey = type switch
        {
            ContactType.Person => PersonProfileLookupProvider.ContactPersonKey,
            ContactType.Organization => OrganizationProfileLookupProvider.ContactOrganizationKey,
            _ => null,
        };
        if (entityTypeKey is null)
            return PagedResult<ContactLookupRecord>.Empty(page, pageSize);

        // The query handler fails closed if any searchable/label name field is FLS-restricted.
        // Consequently every name below is permitted for this request. IsActive remains a query
        // predicate and is required by the shared lookup response contract.
        var visibility = new ContactLookupFieldVisibility(
            DisplayName: true,
            FullName: true,
            FirstName: true,
            LastName: true,
            GivenName: true,
            MiddleNames: true,
            FamilyName: true,
            LegalName: true,
            IsActive: true
        );
        var scope = EntityLookupScope.ForTenants([tenantId]);
        var matchedPage = await entityLookupReader.SearchAsync(
            type,
            new EntityLookupRequest(entityTypeKey, search, page, pageSize),
            scope,
            visibility,
            ct
        );

        if (matchedPage.Items.Count == 0)
        {
            return new PagedResult<ContactLookupRecord>(
                [],
                matchedPage.TotalCount,
                page,
                pageSize,
                matchedPage.MayHaveMoreResults
            );
        }

        var profileIds = matchedPage.Items.Select(row => row.Item.Id).ToArray();
        var records =
            type == ContactType.Person
                ? await ReadPeopleAsync(tenantId, profileIds, ct)
                : await ReadOrganizationsAsync(tenantId, profileIds, ct);
        var byProfileId = records.ToDictionary(record => record.ProfileId, record => record.Record);
        var ordered = matchedPage
            .Items.Where(row => byProfileId.ContainsKey(row.Item.Id))
            .Select(row => byProfileId[row.Item.Id])
            .ToArray();

        return new PagedResult<ContactLookupRecord>(
            ordered,
            matchedPage.TotalCount,
            page,
            pageSize,
            matchedPage.MayHaveMoreResults
        );
    }

    private async Task<List<ContactMatch>> ReadPeopleAsync(
        Guid tenantId,
        Guid[] profileIds,
        CancellationToken ct
    ) =>
        await context
            .PersonProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person =>
                profileIds.Contains(person.Id)
                && person.TenantId == tenantId
                && !person.IsDeleted
                && person.IsActive
            )
            .Join(
                context
                    .Contacts.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(contact =>
                        contact.TenantId == tenantId
                        && !contact.IsDeleted
                        && contact.IsActive
                        && contact.Type == ContactType.Person
                    ),
                person => person.ContactId,
                contact => contact.Id,
                (person, contact) =>
                    new ContactMatch(
                        person.Id,
                        new ContactLookupRecord(
                            contact.Id,
                            contact.Type,
                            contact.DisplayName,
                            person.FullName,
                            null,
                            contact.CreatedAt
                        )
                    )
            )
            .ToListAsync(ct);

    private async Task<List<ContactMatch>> ReadOrganizationsAsync(
        Guid tenantId,
        Guid[] profileIds,
        CancellationToken ct
    ) =>
        await context
            .OrganizationProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization =>
                profileIds.Contains(organization.Id)
                && organization.TenantId == tenantId
                && !organization.IsDeleted
                && organization.IsActive
            )
            .Join(
                context
                    .Contacts.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(contact =>
                        contact.TenantId == tenantId
                        && !contact.IsDeleted
                        && contact.IsActive
                        && contact.Type == ContactType.Organization
                    ),
                organization => organization.ContactId,
                contact => contact.Id,
                (organization, contact) =>
                    new ContactMatch(
                        organization.Id,
                        new ContactLookupRecord(
                            contact.Id,
                            contact.Type,
                            contact.DisplayName,
                            null,
                            organization.LegalName,
                            contact.CreatedAt
                        )
                    )
            )
            .ToListAsync(ct);

    private sealed record ContactMatch(Guid ProfileId, ContactLookupRecord Record);
}
