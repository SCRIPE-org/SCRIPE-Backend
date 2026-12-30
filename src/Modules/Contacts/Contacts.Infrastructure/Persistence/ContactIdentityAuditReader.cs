using Contacts.Application.Abstractions;
using Contacts.Application.DTOs;
using Contacts.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Persistence;

/// <summary>
/// Executes provider-agnostic, read-only Contact/profile integrity counts. Query filters are
/// explicitly disabled so this reader can detect a tenant mismatch, then every query applies
/// the authenticated tenant boundary and excludes soft-deleted rows explicitly.
/// </summary>
public sealed class ContactIdentityAuditReader : IContactIdentityAuditReader
{
    private readonly ContactsDbContext _context;

    public ContactIdentityAuditReader(ContactsDbContext context)
    {
        _context = context;
    }

    public async Task<ContactIdentityAuditResponse> GetForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var contacts = _context
            .Contacts.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(contact => contact.TenantId == tenantId && !contact.IsDeleted);
        var people = _context
            .PersonProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person => !person.IsDeleted);
        var organizations = _context
            .OrganizationProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization => !organization.IsDeleted);

        var personRootsWithoutProfile = await contacts
            .Where(contact =>
                contact.Type == ContactType.Person
                && !people.Any(person =>
                    person.ContactId == contact.Id && person.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var organizationRootsWithoutProfile = await contacts
            .Where(contact =>
                contact.Type == ContactType.Organization
                && !organizations.Any(organization =>
                    organization.ContactId == contact.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var personProfilesWithoutContact = await people
            .Where(person =>
                person.TenantId == tenantId
                && !contacts.Any(contact =>
                    contact.Id == person.ContactId && contact.Type == ContactType.Person
                )
            )
            .CountAsync(ct);

        var organizationProfilesWithoutContact = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && !contacts.Any(contact =>
                    contact.Id == organization.ContactId && contact.Type == ContactType.Organization
                )
            )
            .CountAsync(ct);

        var mismatchedPersonProfiles = await people
            .Where(person =>
                person.TenantId == tenantId
                && contacts.Any(contact =>
                    contact.Id == person.ContactId && contact.Type != ContactType.Person
                )
            )
            .CountAsync(ct);

        var mismatchedOrganizationProfiles = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && contacts.Any(contact =>
                    contact.Id == organization.ContactId && contact.Type != ContactType.Organization
                )
            )
            .CountAsync(ct);

        var contactsWithBothProfiles = await contacts
            .Where(contact =>
                people.Any(person => person.ContactId == contact.Id && person.TenantId == tenantId)
                && organizations.Any(organization =>
                    organization.ContactId == contact.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantRoot = await contacts
            .Where(contact =>
                people.Any(person => person.ContactId == contact.Id && person.TenantId != tenantId)
                || organizations.Any(organization =>
                    organization.ContactId == contact.Id && organization.TenantId != tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantProfile =
            await people
                .Where(person =>
                    person.TenantId == tenantId
                    && _context
                        .Contacts.IgnoreQueryFilters()
                        .Any(contact =>
                            contact.Id == person.ContactId
                            && contact.TenantId != tenantId
                            && !contact.IsDeleted
                        )
                )
                .CountAsync(ct)
            + await organizations
                .Where(organization =>
                    organization.TenantId == tenantId
                    && _context
                        .Contacts.IgnoreQueryFilters()
                        .Any(contact =>
                            contact.Id == organization.ContactId
                            && contact.TenantId != tenantId
                            && !contact.IsDeleted
                        )
                )
                .CountAsync(ct);

        return new ContactIdentityAuditResponse(
            personRootsWithoutProfile,
            organizationRootsWithoutProfile,
            personProfilesWithoutContact,
            organizationProfilesWithoutContact,
            mismatchedPersonProfiles,
            mismatchedOrganizationProfiles,
            contactsWithBothProfiles,
            tenantMismatchFromTenantRoot + tenantMismatchFromTenantProfile
        );
    }
}
