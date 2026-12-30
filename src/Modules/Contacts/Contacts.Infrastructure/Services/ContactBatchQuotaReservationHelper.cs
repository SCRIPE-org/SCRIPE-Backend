using Contacts.Domain.Entities;
using Contacts.Infrastructure.Persistence;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.DataExchange;
using Microsoft.EntityFrameworkCore;

namespace Contacts.Infrastructure.Services;

/// <summary>
/// Quota reservation lease and overflow detachment helper for <see cref="ContactBatchProvisioningEngine"/>.
/// </summary>
internal static class ContactBatchQuotaReservationHelper
{
    internal sealed record StagedBatchContact(
        int RowNumber,
        Contact Contact,
        PersonProfile? Person,
        OrganizationProfile? Org,
        List<ContactPoint> Contacts
    );

    public static async Task<(
        Guid? LeaseId,
        int CommittedCount
    )> ReserveQuotaWithOverflowDetachAsync(
        ContactsDbContext dbContext,
        IQuotaCounterService? quotaCounterService,
        Guid tenantId,
        ContactTenantUsage? usage,
        List<StagedBatchContact> stagedRows,
        Dictionary<int, BatchContactEnsureResultItem> results,
        CancellationToken cancellationToken
    )
    {
        var committedCreatedCount = stagedRows.Count;
        if (quotaCounterService is null || committedCreatedCount <= 0)
            return (null, committedCreatedCount);

        var lease = await quotaCounterService.TryReserveSlotsAsync(
            tenantId,
            QuotaResourceTypes.Contact,
            committedCreatedCount,
            TimeSpan.FromMinutes(2),
            $"crm-contact-batch:{Guid.NewGuid():N}",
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
                QuotaResourceTypes.Contact,
                allowedCount,
                TimeSpan.FromMinutes(2),
                $"crm-contact-batch-partial:{Guid.NewGuid():N}",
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
            dbContext.Entry(excess.Contact).State = EntityState.Detached;
            if (excess.Person is not null)
                dbContext.Entry(excess.Person).State = EntityState.Detached;
            if (excess.Org is not null)
                dbContext.Entry(excess.Org).State = EntityState.Detached;
            foreach (var cp in excess.Contacts)
                dbContext.Entry(cp).State = EntityState.Detached;
            usage?.Release();
            results[excess.RowNumber] = new BatchContactEnsureResultItem(
                excess.RowNumber,
                Guid.Empty,
                false,
                "CONTACT_QUOTA_EXCEEDED",
                $"Maximum contact profiles limit reached ({lease.MaxLimit})."
            );
        }

        return (quotaLeaseId, allowedCount);
    }
}
