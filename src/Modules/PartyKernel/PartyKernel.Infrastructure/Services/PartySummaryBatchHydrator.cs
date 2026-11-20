using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Batch summary and contact-point hydration helpers for <see cref="CrmPartyReadService"/>.
/// </summary>
internal static class PartySummaryBatchHydrator
{
    public static async Task<CrmPartyMaskedSummaryDto?> GetPartySummaryAsync(
        PartyKernelDbContext dbContext,
        Guid? tenantId,
        Guid partyId,
        CancellationToken cancellationToken
    )
    {
        var party = await dbContext
            .Parties.AsNoTracking()
            .FirstOrDefaultAsync(
                p => p.Id == partyId && p.TenantId == tenantId && !p.IsDeleted,
                cancellationToken
            );

        if (party is null)
            return null;

        var legalNameEn = party.DisplayName;
        if (party.Type == PartyType.Organization)
        {
            var org = await dbContext
                .PartyOrganizations.AsNoTracking()
                .FirstOrDefaultAsync(
                    o => o.PartyId == partyId && o.TenantId == tenantId && !o.IsDeleted,
                    cancellationToken
                );
            if (org is not null && !string.IsNullOrWhiteSpace(org.LegalName))
                legalNameEn = org.LegalName;
        }
        else
        {
            var person = await dbContext
                .PartyPeople.AsNoTracking()
                .FirstOrDefaultAsync(
                    p => p.PartyId == partyId && p.TenantId == tenantId && !p.IsDeleted,
                    cancellationToken
                );
            if (person is not null)
                legalNameEn = person.FullName ?? person.GivenName ?? party.DisplayName;
        }

        return new CrmPartyMaskedSummaryDto(
            party.Id,
            legalNameEn,
            null,
            party.Type.ToString(),
            !party.IsDeleted
        );
    }

    public static async Task<
        IReadOnlyDictionary<Guid, CrmPartyMaskedSummaryDto>
    > GetPartySummariesBatchAsync(
        PartyKernelDbContext dbContext,
        Guid? tenantId,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken
    )
    {
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty || partyIds.Count == 0)
            return new Dictionary<Guid, CrmPartyMaskedSummaryDto>();

        var distinctIds = partyIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, CrmPartyMaskedSummaryDto>();

        var parties = new List<Party>(distinctIds.Count);
        foreach (var chunk in distinctIds.Chunk(200))
        {
            var found = await dbContext
                .Parties.AsNoTracking()
                .Where(p => p.TenantId == tenantId.Value && !p.IsDeleted && chunk.Contains(p.Id))
                .ToListAsync(cancellationToken);
            parties.AddRange(found);
        }

        var summaries = await HydrateSummariesAsync(
            dbContext,
            parties,
            tenantId.Value,
            cancellationToken
        );
        return summaries.ToDictionary(s => s.PartyId);
    }

    public static async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>
    > GetPartyContactPointsBatchAsync(
        PartyKernelDbContext dbContext,
        Guid? tenantId,
        IReadOnlyCollection<Guid> partyIds,
        CancellationToken cancellationToken
    )
    {
        var result = new Dictionary<Guid, IReadOnlyList<CrmPartyContactPointDto>>();
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty || partyIds.Count == 0)
            return result;

        var distinctIds = partyIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return result;

        var grouped = new Dictionary<Guid, List<CrmPartyContactPointDto>>(distinctIds.Count);
        foreach (var id in distinctIds)
            grouped[id] = [];

        foreach (var chunk in distinctIds.Chunk(200))
        {
            var cps = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId.Value && !cp.IsDeleted && chunk.Contains(cp.PartyId)
                )
                .ToListAsync(cancellationToken);

            foreach (var cp in cps)
            {
                grouped[cp.PartyId]
                    .Add(
                        new CrmPartyContactPointDto(
                            cp.Id,
                            cp.PartyId,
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

    public static async Task<List<CrmPartyMaskedSummaryDto>> HydrateSummariesAsync(
        PartyKernelDbContext dbContext,
        IReadOnlyList<Party> parties,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (parties.Count == 0)
            return [];

        var orgIds = parties
            .Where(p => p.Type == PartyType.Organization)
            .Select(p => p.Id)
            .ToList();
        var personIds = parties
            .Where(p => p.Type != PartyType.Organization)
            .Select(p => p.Id)
            .ToList();

        var orgNames = new Dictionary<Guid, string>(orgIds.Count);
        foreach (var chunk in orgIds.Chunk(200))
        {
            var orgs = await dbContext
                .PartyOrganizations.AsNoTracking()
                .Where(o => o.TenantId == tenantId && !o.IsDeleted && chunk.Contains(o.PartyId))
                .Select(o => new { o.PartyId, o.LegalName })
                .ToListAsync(ct);
            foreach (var org in orgs)
                orgNames[org.PartyId] = org.LegalName;
        }

        var personNames = new Dictionary<Guid, string>(personIds.Count);
        foreach (var chunk in personIds.Chunk(200))
        {
            var people = await dbContext
                .PartyPeople.AsNoTracking()
                .Where(p => p.TenantId == tenantId && !p.IsDeleted && chunk.Contains(p.PartyId))
                .Select(p => new { p.PartyId, Name = p.FullName ?? p.GivenName })
                .Where(p => p.Name != null)
                .ToListAsync(ct);
            foreach (var person in people)
                personNames[person.PartyId] = person.Name!;
        }

        var contactMap = await LoadPrimaryContactsMapAsync(
            dbContext,
            parties.Select(p => p.Id).ToList(),
            tenantId,
            ct
        );
        var results = new List<CrmPartyMaskedSummaryDto>(parties.Count);
        foreach (var party in parties)
        {
            var legalNameEn = party.DisplayName;
            if (
                party.Type == PartyType.Organization
                && orgNames.TryGetValue(party.Id, out var orgName)
                && !string.IsNullOrWhiteSpace(orgName)
            )
                legalNameEn = orgName;
            else if (
                party.Type != PartyType.Organization
                && personNames.TryGetValue(party.Id, out var personName)
                && !string.IsNullOrWhiteSpace(personName)
            )
                legalNameEn = personName;

            contactMap.TryGetValue(party.Id, out var contacts);
            results.Add(
                new CrmPartyMaskedSummaryDto(
                    party.Id,
                    legalNameEn,
                    null,
                    party.Type.ToString(),
                    !party.IsDeleted && party.IsActive,
                    contacts.Email,
                    contacts.Phone
                )
            );
        }

        return results;
    }

    private static async Task<
        Dictionary<Guid, (string? Email, string? Phone)>
    > LoadPrimaryContactsMapAsync(
        PartyKernelDbContext dbContext,
        List<Guid> partyIds,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var contactMap = new Dictionary<Guid, (string? Email, string? Phone)>();
        foreach (var chunk in partyIds.Chunk(200))
        {
            var found = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && chunk.Contains(cp.PartyId)
                    && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                )
                .OrderByDescending(cp => cp.IsPrimary)
                .Select(cp => new
                {
                    cp.PartyId,
                    cp.Type,
                    cp.Value,
                })
                .ToListAsync(ct);

            foreach (var cp in found)
            {
                contactMap.TryGetValue(cp.PartyId, out var current);
                var email =
                    cp.Type == ContactPointType.Email && string.IsNullOrWhiteSpace(current.Email)
                        ? cp.Value
                        : current.Email;
                var phone =
                    cp.Type == ContactPointType.Phone && string.IsNullOrWhiteSpace(current.Phone)
                        ? cp.Value
                        : current.Phone;
                contactMap[cp.PartyId] = (email, phone);
            }
        }
        return contactMap;
    }
}
