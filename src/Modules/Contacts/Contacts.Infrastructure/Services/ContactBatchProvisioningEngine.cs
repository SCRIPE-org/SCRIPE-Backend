using Contacts.Domain.Entities;
using Contacts.Domain.Enums;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Chunked batch provisioning and quota lease reconciliation engine for <see cref="CrmContactDirectoryWriteFacade"/>.
/// </summary>
internal static partial class ContactBatchProvisioningEngine
{
    public static async Task<
        IReadOnlyDictionary<int, BatchContactEnsureResultItem>
    > EnsureContactsBatchInternalAsync(
        ContactsDbContext dbContext,
        ICurrentUser currentUser,
        IFeatureChecker? featureChecker,
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var results = new Dictionary<int, BatchContactEnsureResultItem>();
        var personNames = ExtractDistinctNames(items, "Person");
        var orgNames = ExtractDistinctNames(items, "Organization");

        var existingPeopleByName =
            await ContactBatchDeduplicationMatcher.FindContactsByNamesBatchAsync(
                dbContext,
                tenantId,
                ContactType.Person,
                personNames,
                cancellationToken
            );
        var existingOrgsByName =
            await ContactBatchDeduplicationMatcher.FindContactsByNamesBatchAsync(
                dbContext,
                tenantId,
                ContactType.Organization,
                orgNames,
                cancellationToken
            );

        var existingContactByContact = await LoadExistingContactsByContactAsync(
            dbContext,
            tenantId,
            items,
            cancellationToken
        );
        var matchedIds = existingPeopleByName
            .Values.Concat(existingOrgsByName.Values)
            .Concat(existingContactByContact.Values)
            .Distinct()
            .ToList();
        var trackedContactsByContact = await LoadTrackedContactsAsync(
            dbContext,
            tenantId,
            matchedIds,
            cancellationToken
        );

        var (usage, maxContacts) = await ContactBatchDeduplicationMatcher.PrepareContactUsageAsync(
            dbContext,
            featureChecker,
            tenantId,
            cancellationToken
        );
        var utcNow = DateTime.UtcNow;
        var actorId = currentUser.Id;
        var stagedRows = new List<ContactBatchQuotaReservationHelper.StagedBatchContact>();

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
                maxContacts,
                existingPeopleByName,
                existingOrgsByName,
                existingContactByContact,
                trackedContactsByContact,
                stagedRows,
                results
            );
        }

        var (quotaLeaseId, committedCreatedCount) =
            await ContactBatchQuotaReservationHelper.ReserveQuotaWithOverflowDetachAsync(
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
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        string kind
    ) =>
        items
            .Where(i => i.Kind.Equals(kind, StringComparison.OrdinalIgnoreCase))
            .Select(i => i.LegalNameEn.Trim())
            .Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static async Task<Dictionary<string, Guid>> LoadExistingContactsByContactAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        IReadOnlyList<BatchContactEnsureRequestItem> items,
        CancellationToken cancellationToken
    )
    {
        var variants = ContactPointUpsertHelper.BuildContactPointSearchVariants(items);
        var map = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in variants.Chunk(200))
        {
            var found = await dbContext
                .ContactPoints.AsNoTracking()
                .Where(cp => cp.TenantId == tenantId && !cp.IsDeleted && chunk.Contains(cp.Value))
                .Select(cp => new { cp.Value, cp.ContactId })
                .ToListAsync(cancellationToken);
            foreach (var f in found)
                map.TryAdd(f.Value.Trim(), f.ContactId);
        }
        return map;
    }

    private static async Task<Dictionary<Guid, List<ContactPoint>>> LoadTrackedContactsAsync(
        ContactsDbContext dbContext,
        Guid tenantId,
        List<Guid> matchedContactIds,
        CancellationToken cancellationToken
    )
    {
        var map = new Dictionary<Guid, List<ContactPoint>>();
        foreach (var chunk in matchedContactIds.Chunk(200))
        {
            var existingContacts = await dbContext
                .ContactPoints.Where(cp =>
                    cp.TenantId == tenantId
                    && !cp.IsDeleted
                    && chunk.Contains(cp.ContactId)
                    && (cp.Type == ContactPointType.Email || cp.Type == ContactPointType.Phone)
                )
                .ToListAsync(cancellationToken);

            foreach (var cp in existingContacts)
            {
                if (!map.TryGetValue(cp.ContactId, out var list))
                {
                    list = [];
                    map[cp.ContactId] = list;
                }
                list.Add(cp);
            }
        }
        return map;
    }
}
