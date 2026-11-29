using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Application.Abstractions;
using PartyKernel.Application.Services;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// Canonical Party selector adapter over the shared Party name-search index. It keeps the existing
/// Quick Contact wire contract (encrypted root Party IDs) while using the same tenant-scoped search
/// and matching semantics as the shared entity picker.
/// </summary>
public sealed class PartyContactLookupReader(
    PartyKernelDbContext context,
    IPartyEntityLookupReader entityLookupReader
) : IPartyContactLookupReader
{
    public async Task<PagedResult<PartyContactLookupRecord>> SearchAsync(
        Guid tenantId,
        PartyType type,
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default
    )
    {
        var entityTypeKey = type switch
        {
            PartyType.Person => PartyPersonLookupProvider.PartyPersonKey,
            PartyType.Organization => PartyOrganizationLookupProvider.PartyOrganizationKey,
            _ => null,
        };
        if (entityTypeKey is null)
            return PagedResult<PartyContactLookupRecord>.Empty(page, pageSize);

        // The query handler fails closed if any searchable/label name field is FLS-restricted.
        // Consequently every name below is permitted for this request. IsActive remains a query
        // predicate and is required by the shared lookup response contract.
        var visibility = new PartyLookupFieldVisibility(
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
            return new PagedResult<PartyContactLookupRecord>(
                [],
                matchedPage.TotalCount,
                page,
                pageSize,
                matchedPage.MayHaveMoreResults
            );
        }

        var profileIds = matchedPage.Items.Select(row => row.Item.Id).ToArray();
        var records =
            type == PartyType.Person
                ? await ReadPeopleAsync(tenantId, profileIds, ct)
                : await ReadOrganizationsAsync(tenantId, profileIds, ct);
        var byProfileId = records.ToDictionary(record => record.ProfileId, record => record.Record);
        var ordered = matchedPage
            .Items.Where(row => byProfileId.ContainsKey(row.Item.Id))
            .Select(row => byProfileId[row.Item.Id])
            .ToArray();

        return new PagedResult<PartyContactLookupRecord>(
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
            .PartyPeople.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(person =>
                profileIds.Contains(person.Id)
                && person.TenantId == tenantId
                && !person.IsDeleted
                && person.IsActive
            )
            .Join(
                context
                    .Parties.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(party =>
                        party.TenantId == tenantId
                        && !party.IsDeleted
                        && party.IsActive
                        && party.Type == PartyType.Person
                    ),
                person => person.PartyId,
                party => party.Id,
                (person, party) =>
                    new ContactMatch(
                        person.Id,
                        new PartyContactLookupRecord(
                            party.Id,
                            party.Type,
                            party.DisplayName,
                            person.FullName,
                            null,
                            party.CreatedAt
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
            .PartyOrganizations.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(organization =>
                profileIds.Contains(organization.Id)
                && organization.TenantId == tenantId
                && !organization.IsDeleted
                && organization.IsActive
            )
            .Join(
                context
                    .Parties.IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(party =>
                        party.TenantId == tenantId
                        && !party.IsDeleted
                        && party.IsActive
                        && party.Type == PartyType.Organization
                    ),
                organization => organization.PartyId,
                party => party.Id,
                (organization, party) =>
                    new ContactMatch(
                        organization.Id,
                        new PartyContactLookupRecord(
                            party.Id,
                            party.Type,
                            party.DisplayName,
                            null,
                            organization.LegalName,
                            party.CreatedAt
                        )
                    )
            )
            .ToListAsync(ct);

    private sealed record ContactMatch(Guid ProfileId, PartyContactLookupRecord Record);
}
