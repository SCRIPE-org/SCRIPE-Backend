using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Infrastructure.Persistence.Repositories;

/// <summary>
/// Atomic lease settlement and CAS standing-usage synchronization for <see cref="QuotaCounterRepository"/>.
/// </summary>
public partial class QuotaCounterRepository
{
    /// <inheritdoc />
    public async Task<(bool Exists, DateTime? ModifiedAtUtc)> GetStandingVersionStampAsync(
        Guid tenantId,
        string resourceType,
        CancellationToken ct = default
    )
    {
        var row = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted)
            .Select(q => new { q.ModifiedAt })
            .FirstOrDefaultAsync(ct);

        return row is null ? (false, null) : (true, row.ModifiedAt);
    }

    /// <inheritdoc />
    public async Task<QuotaStandingSyncOutcome> TrySynchronizeStandingQuotaAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId = null,
        bool releaseLegacyReservation = false,
        bool enforceVersionStamp = false,
        DateTime? expectedModifiedAtUtc = null,
        CancellationToken ct = default
    )
    {
        if (_db.Database.IsRelational() && _db.Database.CurrentTransaction is null)
        {
            var strategy = _db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var outcome = await TrySynchronizeStandingQuotaCoreAsync(
                    tenantId,
                    resourceType,
                    authoritativeUsedCount,
                    leaseId,
                    releaseLegacyReservation,
                    enforceVersionStamp,
                    expectedModifiedAtUtc,
                    ct
                );

                if (outcome == QuotaStandingSyncOutcome.Applied)
                {
                    await tx.CommitAsync(ct);
                }
                else
                {
                    await tx.RollbackAsync(ct);
                }

                return outcome;
            });
        }

        return await TrySynchronizeStandingQuotaCoreAsync(
            tenantId,
            resourceType,
            authoritativeUsedCount,
            leaseId,
            releaseLegacyReservation,
            enforceVersionStamp,
            expectedModifiedAtUtc,
            ct
        );
    }

    private async Task<QuotaStandingSyncOutcome> TrySynchronizeStandingQuotaCoreAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId,
        bool releaseLegacyReservation,
        bool enforceVersionStamp,
        DateTime? expectedModifiedAtUtc,
        CancellationToken ct
    )
    {
        if (!_db.Database.IsRelational())
        {
            return await TrySynchronizeStandingInMemoryAsync(
                tenantId,
                resourceType,
                authoritativeUsedCount,
                leaseId,
                releaseLegacyReservation,
                enforceVersionStamp,
                expectedModifiedAtUtc,
                ct
            );
        }

        var now = DateTime.UtcNow;
        var counter = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q => q.TenantId == tenantId && q.ResourceType == resourceType && !q.IsDeleted,
                ct
            );

        if (leaseId.HasValue)
        {
            var lease = await _db
                .QuotaReservationLeases.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    l => l.Id == leaseId.Value && l.TenantId == tenantId && !l.IsDeleted,
                    ct
                );

            if (lease is not null && lease.Status == "Active")
            {
                var transitioned = await _db
                    .QuotaReservationLeases.IgnoreQueryFilters()
                    .Where(l => l.Id == lease.Id && l.Status == "Active" && !l.IsDeleted)
                    .ExecuteUpdateAsync(
                        s =>
                            s.SetProperty(l => l.Status, "Reconciled")
                                .SetProperty(l => l.ConfirmedCount, 0)
                                .SetProperty(l => l.ReconciledAtUtc, now),
                        ct
                    );

                if (transitioned > 0 && counter is not null)
                {
                    var delta = lease.ReservedCount;
                    await _db
                        .QuotaCounters.IgnoreQueryFilters()
                        .Where(q => q.Id == counter.Id && q.TenantId == tenantId && !q.IsDeleted)
                        .ExecuteUpdateAsync(
                            s =>
                                s.SetProperty(
                                    q => q.Reserved,
                                    q => q.Reserved >= delta ? q.Reserved - delta : 0
                                ),
                            ct
                        );
                }
            }
        }
        else if (releaseLegacyReservation && counter is not null)
        {
            await _db
                .QuotaCounters.IgnoreQueryFilters()
                .Where(q =>
                    q.Id == counter.Id && q.TenantId == tenantId && q.Reserved > 0 && !q.IsDeleted
                )
                .ExecuteUpdateAsync(s => s.SetProperty(q => q.Reserved, q => q.Reserved - 1), ct);
        }

        if (counter is null || !authoritativeUsedCount.HasValue)
        {
            return QuotaStandingSyncOutcome.Applied;
        }

        var normalizedUsed = Math.Max(0, authoritativeUsedCount.Value);
        var nextModifiedAt = NextVersionStamp(expectedModifiedAtUtc ?? counter.ModifiedAt);

        var rows = await _db
            .QuotaCounters.IgnoreQueryFilters()
            .Where(q =>
                q.Id == counter.Id
                && q.TenantId == tenantId
                && !q.IsDeleted
                && (
                    !enforceVersionStamp
                    || (
                        expectedModifiedAtUtc == null
                            ? q.ModifiedAt == null
                            : q.ModifiedAt == expectedModifiedAtUtc.Value
                    )
                )
            )
            .ExecuteUpdateAsync(
                s =>
                    s.SetProperty(q => q.Used, normalizedUsed)
                        .SetProperty(q => q.ModifiedAt, nextModifiedAt),
                ct
            );

        return rows > 0 ? QuotaStandingSyncOutcome.Applied : QuotaStandingSyncOutcome.StaleConflict;
    }

    private async Task<QuotaStandingSyncOutcome> TrySynchronizeStandingInMemoryAsync(
        Guid tenantId,
        string resourceType,
        int? authoritativeUsedCount,
        Guid? leaseId,
        bool releaseLegacyReservation,
        bool enforceVersionStamp,
        DateTime? expectedModifiedAtUtc,
        CancellationToken ct
    )
    {
        var counter = await GetAsync(tenantId, resourceType, ct);
        if (
            counter is not null
            && enforceVersionStamp
            && counter.ModifiedAt != expectedModifiedAtUtc
        )
        {
            return QuotaStandingSyncOutcome.StaleConflict;
        }

        var now = DateTime.UtcNow;
        var modified = false;

        if (leaseId.HasValue)
        {
            var lease = await _db
                .QuotaReservationLeases.IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    l => l.Id == leaseId.Value && l.TenantId == tenantId && !l.IsDeleted,
                    ct
                );
            if (lease is not null && lease.Status == "Active")
            {
                lease.Status = "Reconciled";
                lease.ConfirmedCount = 0;
                lease.ReconciledAtUtc = now;
                if (counter is not null)
                {
                    counter.Reserved = Math.Max(0, counter.Reserved - lease.ReservedCount);
                }
                modified = true;
            }
        }
        else if (releaseLegacyReservation && counter is not null && counter.Reserved > 0)
        {
            counter.Reserved -= 1;
            modified = true;
        }

        if (counter is not null && authoritativeUsedCount.HasValue)
        {
            counter.Used = Math.Max(0, authoritativeUsedCount.Value);
            modified = true;
        }

        if (modified)
        {
            await _db.SaveChangesAsync(ct);
        }

        return QuotaStandingSyncOutcome.Applied;
    }

    private static DateTime NextVersionStamp(DateTime? previous)
    {
        var now = DateTime.UtcNow;
        return previous.HasValue && now <= previous.Value ? previous.Value.AddMilliseconds(1) : now;
    }
}
