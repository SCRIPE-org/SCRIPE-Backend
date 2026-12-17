using Core.Application.Abstractions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// Real SQLite relational tests for standing <c>QuotaCounter</c> CAS synchronization and idempotent
/// <c>QuotaReservationLease</c> settlement (<c>CRM.MaxLeads</c>).
/// </summary>
public sealed class QuotaStandingSyncRelationalTests
{
    private const string ResourceType = QuotaResourceTypes.CrmLead;

    [Fact]
    public async Task TrySynchronizeStandingQuotaAsync_ReconcilesLeaseOnce_AndPreservesNullPeriodAnchor()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 0, reserved: 0, max: 1);

        Guid leaseId;
        await using (var reserveCtx = harness.CreateContext(tenantId))
        {
            var outcome = await harness
                .CreateRepository(reserveCtx)
                .TryReserveSlotsAsync(tenantId, ResourceType, 1, TimeSpan.FromMinutes(10), "r1");
            Assert.True(outcome.Allowed);
            Assert.NotNull(outcome.LeaseId);
            leaseId = outcome.LeaseId!.Value;
        }

        await using (var syncCtx = harness.CreateContext(tenantId))
        {
            var repo = harness.CreateRepository(syncCtx);
            var stamp = await repo.GetStandingVersionStampAsync(tenantId, ResourceType);
            Assert.True(stamp.Exists);

            var status = await repo.TrySynchronizeStandingQuotaAsync(
                tenantId,
                ResourceType,
                authoritativeUsedCount: 1,
                leaseId: leaseId,
                enforceVersionStamp: stamp.Exists,
                expectedModifiedAtUtc: stamp.ModifiedAtUtc
            );
            Assert.Equal(QuotaStandingSyncOutcome.Applied, status);
        }

        // Duplicate delivery with same leaseId must not underflow Reserved or alter Used.
        await using (var retryCtx = harness.CreateContext(tenantId))
        {
            var repo = harness.CreateRepository(retryCtx);
            var stamp = await repo.GetStandingVersionStampAsync(tenantId, ResourceType);
            var status = await repo.TrySynchronizeStandingQuotaAsync(
                tenantId,
                ResourceType,
                authoritativeUsedCount: 1,
                leaseId: leaseId,
                enforceVersionStamp: stamp.Exists,
                expectedModifiedAtUtc: stamp.ModifiedAtUtc
            );
            Assert.Equal(QuotaStandingSyncOutcome.Applied, status);
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        Assert.NotNull(counter);
        Assert.Equal(1, counter!.Used);
        Assert.Equal(0, counter.Reserved);
        Assert.Null(counter.UsagePeriodStartUtc);

        await using var verifyCtx = harness.CreateContext(tenantId);
        var lease = await verifyCtx.QuotaReservationLeases.FirstAsync(l => l.Id == leaseId);
        Assert.Equal("Reconciled", lease.Status);
    }

    [Fact]
    public async Task TrySynchronizeStandingQuotaAsync_WhenConcurrentWriterAdvancesStamp_ReturnsStaleConflictAndRollsBackLease()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 0, reserved: 0, max: 1);

        Guid leaseIdR;
        await using (var reserveCtx = harness.CreateContext(tenantId))
        {
            var outcome = await harness
                .CreateRepository(reserveCtx)
                .TryReserveSlotsAsync(tenantId, ResourceType, 1, TimeSpan.FromMinutes(10), "rev");
            Assert.True(outcome.Allowed);
            leaseIdR = outcome.LeaseId!.Value;
        }

        // Request R captures stamp BEFORE reconvert C commits and settles.
        (bool Exists, DateTime? ModifiedAtUtc) staleStamp;
        await using (var rReadCtx = harness.CreateContext(tenantId))
        {
            staleStamp = await harness
                .CreateRepository(rReadCtx)
                .GetStandingVersionStampAsync(tenantId, ResourceType);
        }

        // Request C commits conversion FIRST and writes Used = 0 with a newer ModifiedAt.
        await using (var cSyncCtx = harness.CreateContext(tenantId))
        {
            var repo = harness.CreateRepository(cSyncCtx);
            var cStamp = await repo.GetStandingVersionStampAsync(tenantId, ResourceType);
            var cOutcome = await repo.TrySynchronizeStandingQuotaAsync(
                tenantId,
                ResourceType,
                authoritativeUsedCount: 0,
                leaseId: null,
                enforceVersionStamp: cStamp.Exists,
                expectedModifiedAtUtc: cStamp.ModifiedAtUtc
            );
            Assert.Equal(QuotaStandingSyncOutcome.Applied, cOutcome);
        }

        // Stale R attempt with pre-C stamp and stale count=1 MUST fail CAS cleanly and leave leaseR Active.
        await using (var rStaleCtx = harness.CreateContext(tenantId))
        {
            var rOutcome = await harness
                .CreateRepository(rStaleCtx)
                .TrySynchronizeStandingQuotaAsync(
                    tenantId,
                    ResourceType,
                    authoritativeUsedCount: 1,
                    leaseId: leaseIdR,
                    enforceVersionStamp: staleStamp.Exists,
                    expectedModifiedAtUtc: staleStamp.ModifiedAtUtc
                );
            Assert.Equal(QuotaStandingSyncOutcome.StaleConflict, rOutcome);
        }

        var midCounter = await harness.ReadAsync(tenantId, ResourceType);
        Assert.Equal(0, midCounter!.Used);
        Assert.Equal(1, midCounter.Reserved);

        // Retry with fresh stamp + authoritative committed count (0) succeeds and frees leaseR.
        await using (var rRetryCtx = harness.CreateContext(tenantId))
        {
            var repo = harness.CreateRepository(rRetryCtx);
            var freshStamp = await repo.GetStandingVersionStampAsync(tenantId, ResourceType);
            var retryOutcome = await repo.TrySynchronizeStandingQuotaAsync(
                tenantId,
                ResourceType,
                authoritativeUsedCount: 0,
                leaseId: leaseIdR,
                enforceVersionStamp: freshStamp.Exists,
                expectedModifiedAtUtc: freshStamp.ModifiedAtUtc
            );
            Assert.Equal(QuotaStandingSyncOutcome.Applied, retryOutcome);
        }

        var finalCounter = await harness.ReadAsync(tenantId, ResourceType);
        Assert.Equal(0, finalCounter!.Used);
        Assert.Equal(0, finalCounter.Reserved);
    }

    [Fact]
    public async Task TrySynchronizeStandingQuotaAsync_WhenConfirmReservationAdvancesUsed_DetectsStaleConflictViaModifiedAt()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 0, reserved: 1, max: 2);

        (bool Exists, DateTime? ModifiedAtUtc) preStamp;
        await using (var preCtx = harness.CreateContext(tenantId))
        {
            preStamp = await harness
                .CreateRepository(preCtx)
                .GetStandingVersionStampAsync(tenantId, ResourceType);
        }

        // Concurrent caller commits via ConfirmReservationAsync, bumping Used and ModifiedAt.
        await using (var confirmCtx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(confirmCtx)
                .ConfirmReservationAsync(tenantId, ResourceType);
        }

        // Stale standing-quota sync captured BEFORE ConfirmReservationAsync MUST reject with StaleConflict.
        await using (var staleCtx = harness.CreateContext(tenantId))
        {
            var staleOutcome = await harness
                .CreateRepository(staleCtx)
                .TrySynchronizeStandingQuotaAsync(
                    tenantId,
                    ResourceType,
                    authoritativeUsedCount: 0,
                    enforceVersionStamp: preStamp.Exists,
                    expectedModifiedAtUtc: preStamp.ModifiedAtUtc
                );
            Assert.Equal(QuotaStandingSyncOutcome.StaleConflict, staleOutcome);
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        Assert.Equal(1, counter!.Used);
        Assert.Equal(0, counter.Reserved);
    }
}
