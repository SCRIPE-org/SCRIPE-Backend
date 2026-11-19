using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Domain.Enums;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Chunked batch provisioning and quota lease reconciliation engine for <see cref="CrmPartyWriteFacade"/>.
/// </summary>
internal static partial class PartyBatchProvisioningEngine
{
    public static async Task<
        IReadOnlyDictionary<int, BatchPartyEnsureResultItem>
    > EnsurePartiesBatchInternalAsync(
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

        var existingPeopleByName =
            await PartyBatchDeduplicationMatcher.FindPartiesByNamesBatchAsync(
                dbContext,
                tenantId,
                PartyType.Person,
                personNames,
                cancellationToken
            );
        var existingOrgsByName = await PartyBatchDeduplicationMatcher.FindPartiesByNamesBatchAsync(
            dbContext,
            tenantId,
            PartyType.Organization,
            orgNames,
            cancellationToken
        );

        var existingPartyByContact = await LoadExistingPartiesByContactAsync(
            dbContext,
            tenantId,
            items,
            cancellationToken
        );
        var matchedIds = existingPeopleByName
            .Values.Concat(existingOrgsByName.Values)
            .Concat(existingPartyByContact.Values)
            .Distinct()
            .ToList();
        var trackedContactsByParty = await LoadTrackedContactsAsync(
            dbContext,
            tenantId,
            matchedIds,
            cancellationToken
        );

        var (usage, maxParties) = await PartyBatchDeduplicationMatcher.PreparePartyUsageAsync(
            dbContext,
            featureChecker,
            tenantId,
            cancellationToken
        );
        var utcNow = DateTime.UtcNow;
        var actorId = currentUser.Id;
        var stagedRows = new List<PartyBatchQuotaReservationHelper.StagedBatchParty>();

        foreach (var item in items)
        {
            StageOrResolveItem(
                dbContext,
                currentUser,
                tenantId,
                actorId,
                utcNow,
                item,
                usage,
                maxParties,
                existingPeopleByName,
                existingOrgsByName,
                existingPartyByContact,
                trackedContactsByParty,
                stagedRows,
                results
            );
        }

        var (quotaLeaseId, committedCreatedCount) =
            await PartyBatchQuotaReservationHelper.ReserveQuotaWithOverflowDetachAsync(
                dbContext,
                quotaCounterService,
                tenantId,
                usage,
                stagedRows,
                results,
                cancellationToken
            );

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            if (quotaLeaseId.HasValue && quotaCounterService is not null)
            {
                await quotaCounterService.ReconcileReservationLeaseAsync(
                    quotaLeaseId.Value,
                    committedCreatedCount,
                    cancellationToken
                );
            }
        }
        catch
        {
            if (quotaLeaseId.HasValue && quotaCounterService is not null)
            {
                await quotaCounterService.ReconcileReservationLeaseAsync(
                    quotaLeaseId.Value,
                    0,
                    CancellationToken.None
                );
            }
            throw;
        }

        return results;
    }

    private static List<string> ExtractDistinctNames(
        IReadOnlyList<BatchPartyEnsureRequestItem> items,
        string kind
    ) =>
        items
            .Where(i => i.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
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
            var found = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp => cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.Value))
                .Select(cp => new { cp.Value, cp.PartyId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                map.TryAdd(f.Value.Trim(), f.PartyId);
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
            var existingContacts = await dbContext
                .ContactPoints.Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && chunk.Contains(cp.PartyId)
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
}
