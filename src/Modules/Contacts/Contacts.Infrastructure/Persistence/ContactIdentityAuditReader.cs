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
        var parties = _context
            .Contacts.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(party => party.TenantId == tenantId && !party.IsDeleted);
        var people = _context
            .PersonProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person => !person.IsDeleted);
        var organizations = _context
            .OrganizationProfiles.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization => !organization.IsDeleted);

        var personRootsWithoutProfile = await parties
            .Where(party =>
                party.Type == ContactType.Person
                && !people.Any(person =>
                    person.ContactId == party.Id && person.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var organizationRootsWithoutProfile = await parties
            .Where(party =>
                party.Type == ContactType.Organization
                && !organizations.Any(organization =>
                    organization.ContactId == party.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var personProfilesWithoutParty = await people
            .Where(person =>
                person.TenantId == tenantId
                && !parties.Any(party =>
                    party.Id == person.ContactId && party.Type == ContactType.Person
                )
            )
            .CountAsync(ct);

        var organizationProfilesWithoutParty = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && !parties.Any(party =>
                    party.Id == organization.ContactId && party.Type == ContactType.Organization
                )
            )
            .CountAsync(ct);

        var mismatchedPersonProfiles = await people
            .Where(person =>
                person.TenantId == tenantId
                && parties.Any(party =>
                    party.Id == person.ContactId && party.Type != ContactType.Person
                )
            )
            .CountAsync(ct);

        var mismatchedOrganizationProfiles = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && parties.Any(party =>
                    party.Id == organization.ContactId && party.Type != ContactType.Organization
                )
            )
            .CountAsync(ct);

        var partiesWithBothProfiles = await parties
            .Where(party =>
                people.Any(person => person.ContactId == party.Id && person.TenantId == tenantId)
                && organizations.Any(organization =>
                    organization.ContactId == party.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantRoot = await parties
            .Where(party =>
                people.Any(person => person.ContactId == party.Id && person.TenantId != tenantId)
                || organizations.Any(organization =>
                    organization.ContactId == party.Id && organization.TenantId != tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantProfile =
            await people
                .Where(person =>
                    person.TenantId == tenantId
                    && _context
                        .Contacts.IgnoreQueryFilters()
                        .Any(party =>
                            party.Id == person.ContactId
                            && party.TenantId != tenantId
                            && !party.IsDeleted
                        )
                )
                .CountAsync(ct)
            + await organizations
                .Where(organization =>
                    organization.TenantId == tenantId
                    && _context
                        .Contacts.IgnoreQueryFilters()
                        .Any(party =>
                            party.Id == organization.ContactId
                            && party.TenantId != tenantId
                            && !party.IsDeleted
                        )
                )
                .CountAsync(ct);

        return new ContactIdentityAuditResponse(
            personRootsWithoutProfile,
            organizationRootsWithoutProfile,
            personProfilesWithoutParty,
            organizationProfilesWithoutParty,
            mismatchedPersonProfiles,
            mismatchedOrganizationProfiles,
            partiesWithBothProfiles,
            tenantMismatchFromTenantRoot + tenantMismatchFromTenantProfile
        );
    }
}
