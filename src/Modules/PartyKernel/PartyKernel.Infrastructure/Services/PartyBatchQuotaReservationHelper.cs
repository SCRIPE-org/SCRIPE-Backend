using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;
using PartyKernel.Domain.Entities;
using PartyKernel.Infrastructure.Persistence;

namespace PartyKernel.Infrastructure.Services;

/// <summary>
/// Quota reservation lease and overflow detachment helper for <see cref="PartyBatchProvisioningEngine"/>.
/// </summary>
internal static class PartyBatchQuotaReservationHelper
{
    internal sealed record StagedBatchParty(
        int RowNumber,
        Party Party,
        PartyPerson? Person,
        PartyOrganization? Org,
        List<ContactPoint> Contacts
    );

    public static async Task<(
        Guid? LeaseId,
        int CommittedCount
    )> ReserveQuotaWithOverflowDetachAsync(
        PartyKernelDbContext dbContext,
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        PartyTenantUsage? usage,
        List<StagedBatchParty> stagedRows,
        Dictionary<int, BatchPartyEnsureResultItem> results,
        CancellationToken cancellationToken
    )
    {
        var committedCreatedCount = stagedRows.Count;
        if (quotaCounterService is null || committedCreatedCount <= 0)
            return (null, committedCreatedCount);

        var lease = await quotaCounterService.TryReserveSlotsAsync(
            tenantId,
            QuotaResourceTypes.Party,
            committedCreatedCount,
            TimeSpan.FromMinutes(2),
            $"crm-party-batch:{Guid.NewGuid():N}",
            cancellationToken
        );
        if (lease.Allowed)
            return (lease.LeaseId, committedCreatedCount);

        Guid? quotaLeaseId = null;
        var allowedCount = Math.Max(0, lease.RemainingSlots);
        if (allowedCount > 0)
        {
            var partialLease = await quotaCounterService.TryReserveSlotsAsync(
                tenantId,
                QuotaResourceTypes.Party,
                allowedCount,
                TimeSpan.FromMinutes(2),
                $"crm-party-batch-partial:{Guid.NewGuid():N}",
                cancellationToken
            );
            if (partialLease.Allowed)
                quotaLeaseId = partialLease.LeaseId;
            else
                allowedCount = 0;
        }

        for (var i = allowedCount; i < stagedRows.Count; i++)
        {
            var excess = stagedRows[i];
            dbContext.Entry(excess.Party).State = EntityState.Detached;
            if (excess.Person is not null)
                dbContext.Entry(excess.Person).State = EntityState.Detached;
            if (excess.Org is not null)
                dbContext.Entry(excess.Org).State = EntityState.Detached;
            foreach (var cp in excess.Contacts)
                dbContext.Entry(cp).State = EntityState.Detached;
            usage?.Release();
            results[excess.RowNumber] = new BatchPartyEnsureResultItem(
                excess.RowNumber,
                Guid.Empty,
                false,
                "PARTY_QUOTA_EXCEEDED",
                $"Maximum party profiles limit reached ({lease.MaxLimit})."
            );
        }

        return (quotaLeaseId, allowedCount);
    }
}
