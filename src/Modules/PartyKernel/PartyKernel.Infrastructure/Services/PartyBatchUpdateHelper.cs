using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Batch legal/display name synchronization helper for <see cref="CrmPartyWriteFacade"/>.
/// </summary>
internal static class PartyBatchUpdateHelper
{
    public static async Task UpdatePartiesBatchInternalAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        Guid? actorId,
        IReadOnlyList<BatchPartyUpdateRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var updatesByPartyId = new Dictionary<Guid, BatchPartyUpdateRequestItem>();
        foreach (var item in items)
        {
            if (item.PartyId == Guid.Empty || string.IsNullOrWhiteSpace(item.LegalNameEn))
                continue;
            updatesByPartyId[item.PartyId] = item;
        }

        if (updatesByPartyId.Count == 0)
            return;

        var distinctIds = updatesByPartyId.Keys.ToList();
        var partiesById = new Dictionary<Guid, Party>();
        var orgsByPartyId = new Dictionary<Guid, PartyOrganization>();
        var peopleByPartyId = new Dictionary<Guid, PartyPerson>();

        foreach (var chunk in distinctIds.Chunk(200))
        {
            foreach (
                var p in await dbContext
                    .Parties.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.Id)
                    )
                    .ToListAsync(cancellationToken)
            )
                partiesById[p.Id] = p;
            foreach (
                var o in await dbContext
                    .PartyOrganizations.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.PartyId)
                    )
                    .ToListAsync(cancellationToken)
            )
                orgsByPartyId[o.PartyId] = o;
            foreach (
                var person in await dbContext
                    .PartyPeople.Where(x =>
                        x.TenantId == tenantId && !x.IsDeleted && chunk.Contains(x.PartyId)
                    )
                    .ToListAsync(cancellationToken)
            )
                peopleByPartyId[person.PartyId] = person;
        }

        var utcNow = DateTime.UtcNow;
        foreach (var (partyId, item) in updatesByPartyId)
        {
            if (!partiesById.TryGetValue(partyId, out var party))
                continue;

            var cleanName = item.LegalNameEn!.Trim();
            if (!string.Equals(party.DisplayName, cleanName, StringComparison.Ordinal))
            {
                party.DisplayName = cleanName;
                party.ModifiedAt = utcNow;
                party.ModifiedBy = actorId;
            }

            if (
                party.Type == PartyType.Organization
                && orgsByPartyId.TryGetValue(partyId, out var org)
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
                party.Type == PartyType.Person
                && peopleByPartyId.TryGetValue(partyId, out var person)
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
