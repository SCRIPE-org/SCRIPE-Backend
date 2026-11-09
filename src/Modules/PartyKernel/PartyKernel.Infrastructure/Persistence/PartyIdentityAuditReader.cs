using Microsoft.EntityFrameworkCore;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// Executes provider-agnostic, read-only Party/profile integrity counts. Query filters are
/// explicitly disabled so this reader can detect a tenant mismatch, then every query applies
/// the authenticated tenant boundary and excludes soft-deleted rows explicitly.
/// </summary>
public sealed class PartyIdentityAuditReader : IPartyIdentityAuditReader
{
    private readonly PartyKernelDbContext _context;

    public PartyIdentityAuditReader(PartyKernelDbContext context)
    {
        _context = context;
    }

    public async Task<PartyIdentityAuditResponse> GetForTenantAsync(
        Guid tenantId,
        CancellationToken ct = default
    )
    {
        var parties = _context
            .Parties.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(party => party.TenantId == tenantId && !party.IsDeleted);
        var people = _context
            .PartyPeople.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person => !person.IsDeleted);
        var organizations = _context
            .PartyOrganizations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization => !organization.IsDeleted);

        var personRootsWithoutProfile = await parties
            .Where(party =>
                party.Type == PartyType.Person
                && !people.Any(person => person.PartyId == party.Id && person.TenantId == tenantId)
            )
            .CountAsync(ct);

        var organizationRootsWithoutProfile = await parties
            .Where(party =>
                party.Type == PartyType.Organization
                && !organizations.Any(organization =>
                    organization.PartyId == party.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var personProfilesWithoutParty = await people
            .Where(person =>
                person.TenantId == tenantId
                && !parties.Any(party =>
                    party.Id == person.PartyId && party.Type == PartyType.Person
                )
            )
            .CountAsync(ct);

        var organizationProfilesWithoutParty = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && !parties.Any(party =>
                    party.Id == organization.PartyId && party.Type == PartyType.Organization
                )
            )
            .CountAsync(ct);

        var mismatchedPersonProfiles = await people
            .Where(person =>
                person.TenantId == tenantId
                && parties.Any(party =>
                    party.Id == person.PartyId && party.Type != PartyType.Person
                )
            )
            .CountAsync(ct);

        var mismatchedOrganizationProfiles = await organizations
            .Where(organization =>
                organization.TenantId == tenantId
                && parties.Any(party =>
                    party.Id == organization.PartyId && party.Type != PartyType.Organization
                )
            )
            .CountAsync(ct);

        var partiesWithBothProfiles = await parties
            .Where(party =>
                people.Any(person => person.PartyId == party.Id && person.TenantId == tenantId)
                && organizations.Any(organization =>
                    organization.PartyId == party.Id && organization.TenantId == tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantRoot = await parties
            .Where(party =>
                people.Any(person => person.PartyId == party.Id && person.TenantId != tenantId)
                || organizations.Any(organization =>
                    organization.PartyId == party.Id && organization.TenantId != tenantId
                )
            )
            .CountAsync(ct);

        var tenantMismatchFromTenantProfile =
            await people
                .Where(person =>
                    person.TenantId == tenantId
                    && _context
                        .Parties.IgnoreQueryFilters()
                        .Any(party =>
                            party.Id == person.PartyId
                            && party.TenantId != tenantId
                            && !party.IsDeleted
                        )
                )
                .CountAsync(ct)
            + await organizations
                .Where(organization =>
                    organization.TenantId == tenantId
                    && _context
                        .Parties.IgnoreQueryFilters()
                        .Any(party =>
                            party.Id == organization.PartyId
                            && party.TenantId != tenantId
                            && !party.IsDeleted
                        )
                )
                .CountAsync(ct);

        return new PartyIdentityAuditResponse(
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
