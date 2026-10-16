using Microsoft.EntityFrameworkCore;
using PartyKernel.Application.Abstractions;
using PartyKernel.Domain.Enums;

namespace PartyKernel.Infrastructure.Persistence;

/// <summary>
/// Canonical Party selector reader. Every query explicitly matches root and profile ownership,
/// active state, and subtype coherence in addition to ambient EF tenant filters.
/// </summary>
public sealed class PartyContactLookupReader(PartyKernelDbContext context) : IPartyContactLookupReader
{
    public async Task<(IReadOnlyList<PartyContactLookupRecord> Items, int TotalCount)> SearchAsync(
        Guid tenantId,
        PartyType type,
        int page,
        int pageSize,
        string? search,
        CancellationToken ct = default)
    {
        var rawQuery = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var queryText = rawQuery?.ToLowerInvariant();
        IQueryable<PartyContactLookupRecord> query;

        if (type == PartyType.Person)
        {
            query = context.Parties.AsNoTracking()
                .Where(party => party.TenantId == tenantId && !party.IsDeleted && party.IsActive && party.Type == PartyType.Person)
                .Join(context.PartyPeople.AsNoTracking().Where(person =>
                        person.TenantId == tenantId && !person.IsDeleted && person.IsActive),
                    party => party.Id,
                    person => person.PartyId,
                    (party, person) => new { party, person })
                .Where(pair => rawQuery == null ||
                    pair.party.DisplayName.Contains(rawQuery) ||
                    pair.party.DisplayName.ToLower().Contains(queryText!) ||
                    (pair.person.FullName != null && (pair.person.FullName.Contains(rawQuery) || pair.person.FullName.ToLower().Contains(queryText!))) ||
                    (pair.person.FullName == null && pair.person.FirstName != null && (pair.person.FirstName.Contains(rawQuery) || pair.person.FirstName.ToLower().Contains(queryText!))) ||
                    (pair.person.FullName == null && pair.person.LastName != null && (pair.person.LastName.Contains(rawQuery) || pair.person.LastName.ToLower().Contains(queryText!))) ||
                    (pair.person.GivenName != null && (pair.person.GivenName.Contains(rawQuery) || pair.person.GivenName.ToLower().Contains(queryText!))) ||
                    (pair.person.MiddleNames != null && (pair.person.MiddleNames.Contains(rawQuery) || pair.person.MiddleNames.ToLower().Contains(queryText!))) ||
                    (pair.person.FamilyName != null && (pair.person.FamilyName.Contains(rawQuery) || pair.person.FamilyName.ToLower().Contains(queryText!))))
                .OrderByDescending(pair => pair.party.CreatedAt)
                .ThenBy(pair => pair.party.Id)
                .Select(pair => new PartyContactLookupRecord(
                    pair.party.Id, pair.party.Type, pair.party.DisplayName,
                    pair.person.FullName, null, pair.party.CreatedAt));
        }
        else if (type == PartyType.Organization)
        {
            query = context.Parties.AsNoTracking()
                .Where(party => party.TenantId == tenantId && !party.IsDeleted && party.IsActive && party.Type == PartyType.Organization)
                .Join(context.PartyOrganizations.AsNoTracking().Where(organization =>
                        organization.TenantId == tenantId && !organization.IsDeleted && organization.IsActive),
                    party => party.Id,
                    organization => organization.PartyId,
                    (party, organization) => new { party, organization })
                .Where(pair => rawQuery == null ||
                    pair.party.DisplayName.Contains(rawQuery) ||
                    pair.party.DisplayName.ToLower().Contains(queryText!) ||
                    pair.organization.LegalName.Contains(rawQuery) ||
                    pair.organization.LegalName.ToLower().Contains(queryText!))
                .OrderByDescending(pair => pair.party.CreatedAt)
                .ThenBy(pair => pair.party.Id)
                .Select(pair => new PartyContactLookupRecord(
                    pair.party.Id, pair.party.Type, pair.party.DisplayName,
                    null, pair.organization.LegalName, pair.party.CreatedAt));
        }
        else
        {
            return ([], 0);
        }

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
