using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.DataExchange;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Chunked batch provisioning and quota lease reconciliation engine for <see cref="CrmPartyWriteFacade"/>.
/// </summary>
internal static class PartyBatchProvisioningEngine
{
    public static async Task<IReadOnlyDictionary<int, BatchPartyEnsureResultItem>> EnsurePartiesBatchInternalAsync(
        PartyKernelDbContext dbContext,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker,
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var results = new Dictionary<int, BatchPartyEnsureResultItem>();
        var personNames = ExtractDistinctNames(items, "Person");
        var orgNames = ExtractDistinctNames(items, "Organization");

        var existingPeopleByName = await PartyBatchDeduplicationMatcher.FindPartiesByNamesBatchAsync(
            dbContext, tenantId, PartyType.Person, personNames, cancellationToken
        );
        var existingOrgsByName = await PartyBatchDeduplicationMatcher.FindPartiesByNamesBatchAsync(
            dbContext, tenantId, PartyType.Organization, orgNames, cancellationToken
        );

        var existingPartyByContact = await LoadExistingPartiesByContactAsync(dbContext, tenantId, items, cancellationToken);
        var matchedIds = existingPeopleByName.Values
            .Concat(existingOrgsByName.Values)
            .Concat(existingPartyByContact.Values)
            .Distinct()
            .ToList();
        var trackedContactsByParty = await LoadTrackedContactsAsync(dbContext, tenantId, matchedIds, cancellationToken);

        var (usage, maxParties) = await PartyBatchDeduplicationMatcher.PreparePartyUsageAsync(
            dbContext, featureChecker, tenantId, cancellationToken
        );
        var utcNow = DateTime.UtcNow;
        var actorId = currentUser.Id;
        var stagedRows = new List<PartyBatchQuotaReservationHelper.StagedBatchParty>();

        foreach (var item in items)
        {
            StageOrResolveItem(
                dbContext, currentUser, tenantId, actorId, utcNow, item, usage, maxParties,
                existingPeopleByName, existingOrgsByName, existingPartyByContact, trackedContactsByParty,
                stagedRows, results
            );
        }

        var (quotaLeaseId, committedCreatedCount) = await PartyBatchQuotaReservationHelper.ReserveQuotaWithOverflowDetachAsync(
            dbContext, quotaCounterService, tenantId, usage, stagedRows, results, cancellationToken
        );

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (quotaLeaseId.HasValue && quotaCounterService is not null)
            {
                await quotaCounterService.ReconcileReservationLeaseAsync(
                    quotaLeaseId.Value, committedCreatedCount, cancellationToken
                );
            }
        }
        catch
        {
            if (quotaLeaseId.HasValue && quotaCounterService is not null)
            {
                await quotaCounterService.ReconcileReservationLeaseAsync(
                    quotaLeaseId.Value, 0, CancellationToken.None
                );
            }
            throw;
        }

        return results;
    }

    private static List<string> ExtractDistinctNames(IReadOnlyList<BatchPartyEnsureRequestItem> items, string kind) =>
        items.Where(i => i.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
            .Select(i => i.LegalNameEn.Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static async Task<Dictionary<string, Guid>> LoadExistingPartiesByContactAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var variants = PartyContactPointUpsertHelper.BuildContactPointSearchVariants(items);
        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in variants.Chunk(200))
        {
            var found = await dbContext.ContactPoints.AsNoTracking()
                .Where(cp => cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.Value))
                .Select(cp => new { cp.Value, cp.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found) map.TryAdd(f.Value.Trim(), f.PartyId);
        }
        return map;
    }

    private static async Task<Dictionary<Guid, List<ContactPoint>>> LoadTrackedContactsAsync(
        PartyKernelDbContext dbContext,
        Guid tenantId,
        List<Guid> matchedPartyIds,
        CancellationToken cancellationToken
    )
    {
        var map = new Dictionary<Guid, List<ContactPoint>>();
        foreach (var chunk in matchedPartyIds.Chunk(200))
        {
            var existingContacts = await dbContext.ContactPoints
                .Where(cp =>
                    cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.PartyId)
                    && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                )
                .ToListAsync(cancellationToken);

            foreach (var cp in existingContacts)
            {
                if (!map.TryGetValue(cp.PartyId, out var list))
                {
                    list = [];
                    map[cp.PartyId] = list;
                }
                list.Add(cp);
            }
        }
        return map;
    }

    private static void StageOrResolveItem(
        PartyKernelDbContext dbContext,
        ICurrentUser currentUser,
        Guid tenantId,
        Guid? actorId,
        DateTime utcNow,
        BatchPartyEnsureRequestItem item,
        PartyTenantUsage? usage,
        int maxParties,
        Dictionary<string, Guid> existingPeopleByName,
        Dictionary<string, Guid> existingOrgsByName,
        Dictionary<string, Guid> existingPartyByContact,
        Dictionary<Guid, List<ContactPoint>> trackedContactsByParty,
        List<PartyBatchQuotaReservationHelper.StagedBatchParty> stagedRows,
        Dictionary<int, BatchPartyEnsureResultItem> results
    )
    {
        var cleanName = item.LegalNameEn.Trim();
        var normEmail = PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Email, item.PrimaryEmail);
        var normPhone = PartyDataExchangeHelpers.NormalizeContactValue(ContactPointType.Phone, item.PrimaryPhone);
        var isPerson = item.Kind.Equals("Person", StringComparison.OrdinalIgnoreCase);

        Guid? matchedPartyId = null;
        if (normEmail is not null && existingPartyByContact.TryGetValue(normEmail, out var byEmail))
            matchedPartyId = byEmail;
        else if (normPhone is not null && existingPartyByContact.TryGetValue(normPhone, out var byPhone))
            matchedPartyId = byPhone;
        else if (isPerson && existingPeopleByName.TryGetValue(cleanName, out var byPersonName))
            matchedPartyId = byPersonName;
        else if (!isPerson && existingOrgsByName.TryGetValue(cleanName, out var byOrgName))
            matchedPartyId = byOrgName;

        var wasCreated = false;
        Guid partyId;
        Party? stagedParty = null;
        PartyPerson? stagedPerson = null;
        PartyOrganization? stagedOrg = null;
        var stagedContacts = new List<ContactPoint>();

        if (matchedPartyId.HasValue)
        {
            partyId = matchedPartyId.Value;
        }
        else
        {
            if (!PartyProvisioningPermissionPolicy.CanProvisionParty(currentUser, isPerson))
            {
                results[item.RowNumber] = new BatchPartyEnsureResultItem(
                    item.RowNumber, Guid.Empty, false, "PARTY_FORBIDDEN", "Caller is not authorized to create Party records."
                );
                return;
            }
            if (usage is not null && !usage.TryReserve(maxParties))
            {
                results[item.RowNumber] = new BatchPartyEnsureResultItem(
                    item.RowNumber, Guid.Empty, false, "PARTY_QUOTA_EXCEEDED", $"Maximum party profiles limit reached ({maxParties})."
                );
                return;
            }

            partyId = DeterministicGuid.CreateV5(
                DeterministicGuid.DataExchangeNamespace,
                $"{tenantId}:{item.Kind}:{item.ReceiptCorrelationKey}:{item.RowNumber}"
            );
            wasCreated = true;

            stagedParty = new Party
            {
                Id = partyId, TenantId = tenantId, Type = isPerson ? PartyType.Person : PartyType.Organization,
                DisplayName = cleanName, CreatedAt = utcNow, CreatedBy = actorId,
            };
            dbContext.Parties.Add(stagedParty);

            if (isPerson)
            {
                stagedPerson = new PartyPerson
                {
                    Id = Guid.NewGuid(), TenantId = tenantId, PartyId = partyId, FullName = cleanName, GivenName = cleanName,
                    CreatedAt = utcNow, CreatedBy = actorId,
                };
                dbContext.PartyPeople.Add(stagedPerson);
                existingPeopleByName.TryAdd(cleanName, partyId);
            }
            else
            {
                stagedOrg = new PartyOrganization
                {
                    Id = Guid.NewGuid(), TenantId = tenantId, PartyId = partyId, LegalName = cleanName,
                    CreatedAt = utcNow, CreatedBy = actorId,
                };
                dbContext.PartyOrganizations.Add(stagedOrg);
                existingOrgsByName.TryAdd(cleanName, partyId);
            }
        }

        if (normEmail is not null && (!existingPartyByContact.TryGetValue(normEmail, out var emailOwnerId) || emailOwnerId == partyId))
        {
            var addedCp = PartyContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext, partyId, tenantId, ContactPointType.Email, normEmail, true, actorId, utcNow, trackedContactsByParty
            );
            if (addedCp is not null) stagedContacts.Add(addedCp);
            existingPartyByContact[normEmail] = partyId;
        }

        if (normPhone is not null && (!existingPartyByContact.TryGetValue(normPhone, out var phoneOwnerId) || phoneOwnerId == partyId))
        {
            var addedCp = PartyContactPointUpsertHelper.UpsertBatchContactPoint(
                dbContext, partyId, tenantId, ContactPointType.Phone, normPhone, true, actorId, utcNow, trackedContactsByParty
            );
            if (addedCp is not null) stagedContacts.Add(addedCp);
            existingPartyByContact[normPhone] = partyId;
        }

        if (stagedParty is not null)
        {
            stagedRows.Add(new PartyBatchQuotaReservationHelper.StagedBatchParty(
                item.RowNumber, stagedParty, stagedPerson, stagedOrg, stagedContacts
            ));
        }

        results[item.RowNumber] = new BatchPartyEnsureResultItem(item.RowNumber, partyId, wasCreated);
    }
}
