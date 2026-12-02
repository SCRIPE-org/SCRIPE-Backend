using AstraFlow.Assertions;
using Core.Application.Abstractions;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-11B.1. Period-anchored reconciliation.
///
/// Replaces <c>ReconcileFromSourceAsync</c>, which took only a <c>Used</c> count and then set
/// <c>Reserved = 0</c> unconditionally. Calling it would have released the quota of every in-flight
/// hold for that tenant, so the counter would under-report and permit overbooking — a method whose
/// use was strictly worse than its disuse. <see cref="IQuotaCounterRepository.ReconcileAsync"/> takes
/// both counts because neither may be inferred.
///
/// Usage semantics (user decision, 2026-08-27): CONSUMPTIVE. <c>Used</c> is the number of T06
/// Held→Confirmed transitions in the current usage period; cancellation will not decrement it.
/// The period is a UTC calendar month, half-open <c>[month start, next month start)</c>.
///
/// <c>UsagePeriodStartUtc</c> is what makes the monthly reset a property of the data rather than of a
/// job firing on time. A missed reset would otherwise leave last month's <c>Used</c> in place and
/// silently lock a tenant out of booking for the whole of the next month.
/// </summary>
public sealed class QuotaReconciliationTests
{
    private const string ResourceType = QuotaResourceTypes.Reservation;

    private static readonly DateTime March = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime April = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime May = new(2026, 5, 1, 0, 0, 0, DateTimeKind.Utc);

    // ─────────────────── the defect being replaced ───────────────────

    [Fact]
    public async Task Reconcile_PreservesLiveHolds()
    {
        // The G2 regression test. The predecessor zeroed Reserved, freeing the quota of every
        // in-flight hold. Reserved is now supplied by the caller — which counts live BookingHold
        // rows — and is never inferred, so a sweep that runs while three holds are open leaves
        // three holds' worth of quota reserved.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 40,
            reserved: 3,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 42,
                    reserved: 3,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(42);
        counter.Reserved.Should().Be(3, "live holds must survive reconciliation");
    }

    [Fact]
    public async Task Reconcile_WritesTheSuppliedReserved_EvenWhenItIsZero()
    {
        // Zero must remain expressible: a tenant with no live holds genuinely reconciles to zero.
        // The defect was not "writes zero", it was "writes zero regardless of the truth".
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 10,
            reserved: 5,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 10,
                    reserved: 0,
                    periodStartUtc: April
                );
        }

        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(0);
    }

    // ─────────────────── period roll ───────────────────

    [Fact]
    public async Task Reconcile_StalePeriod_ResetsUsageToTheNewPeriodsCount()
    {
        // A counter still anchored to March, reconciled for April. Used must become April's count,
        // not March's plus April's — the monthly reset, performed as a consequence of re-anchoring
        // rather than by a separate zeroing step.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 480,
            reserved: 2,
            max: 500,
            usagePeriodStartUtc: March
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 7,
                    reserved: 2,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(7, "a rolled period starts from the new period's count");
        counter.UsagePeriodStartUtc.Should().Be(April);
        counter.Reserved.Should().Be(2, "holds span the period boundary and are not reset by it");
    }

    [Fact]
    public async Task Reconcile_CurrentPeriod_UpdatesInPlaceWithoutResetting()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 12,
            reserved: 1,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 19,
                    reserved: 1,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(19);
        counter.UsagePeriodStartUtc.Should().Be(April);
    }

    [Fact]
    public async Task Reconcile_AdoptsThePeriod_WhenTheCounterHasNoAnchorYet()
    {
        // Every row that exists before this migration has a null anchor. "Never reconciled" must be
        // repairable by the first sweep rather than being a permanent special case.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 3,
            reserved: 0,
            max: 500,
            usagePeriodStartUtc: null
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 5,
                    reserved: 1,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.UsagePeriodStartUtc.Should().Be(April);
        counter.Used.Should().Be(5);
        counter.Reserved.Should().Be(1);
    }

    // ─────────────────── out-of-order protection ───────────────────

    [Fact]
    public async Task Reconcile_RefusesAnOlderPeriod_ThanTheOneAlreadyAnchored()
    {
        // A delayed or re-queued sweep carrying last month's counts must not overwrite this month's.
        // Without this guard, a late job run would silently restore a stale Used and, if that value
        // were at Max, lock the tenant out for the rest of the current month.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 9,
            reserved: 1,
            max: 500,
            usagePeriodStartUtc: May
        );

        int applied;
        await using (var ctx = harness.CreateContext(tenantId))
        {
            applied = await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 480,
                    reserved: 4,
                    periodStartUtc: April
                );
        }

        applied.Should().Be(0, "an older period must not be applied over a newer one");
        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(9, "the newer period's data must survive");
        counter.Reserved.Should().Be(1);
        counter.UsagePeriodStartUtc.Should().Be(May);
    }

    [Fact]
    public async Task Reconcile_ReportsRowsAffected_WhenApplied()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 1,
            reserved: 0,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using var ctx = harness.CreateContext(tenantId);
        var applied = await harness
            .CreateRepository(ctx)
            .ReconcileAsync(tenantId, ResourceType, used: 2, reserved: 0, periodStartUtc: April);

        applied.Should().Be(1);
    }

    [Fact]
    public async Task Reconcile_IsANoOp_WhenNoCounterExists()
    {
        // No counter row means no quota regime is provisioned for this pair (VEN-01B). Reconciliation
        // must not invent one — provisioning is the only thing that may create a counter.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();

        await using var ctx = harness.CreateContext(tenantId);
        var applied = await harness
            .CreateRepository(ctx)
            .ReconcileAsync(tenantId, ResourceType, used: 5, reserved: 1, periodStartUtc: April);

        applied.Should().Be(0);
        (await harness.ReadAsync(tenantId, ResourceType)).Should().BeNull();
    }

    // ─────────────────── invariants preserved ───────────────────

    [Fact]
    public async Task Reconcile_DoesNotTouchLimitsOrPoolConfiguration()
    {
        // Reconciliation owns usage; provisioning owns limits (D-Q4). The separation runs both ways.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var poolRoot = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 5,
            reserved: 1,
            max: 500,
            poolRootTenantId: poolRoot,
            poolMax: 2000,
            usagePeriodStartUtc: April
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 6,
                    reserved: 2,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Max.Should().Be(500);
        counter.PoolRootTenantId.Should().Be(poolRoot);
        counter.PoolMax.Should().Be(2000);
    }

    [Fact]
    public async Task Reconcile_IsScopedToOneTenantAndResourceType()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 5,
            max: 500,
            usagePeriodStartUtc: April
        );
        await harness.SeedCounterAsync(
            tenantId,
            "admin",
            used: 2,
            max: 10,
            usagePeriodStartUtc: April
        );
        await harness.SeedCounterAsync(
            otherTenant,
            ResourceType,
            used: 9,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 6,
                    reserved: 0,
                    periodStartUtc: April
                );
        }

        (await harness.ReadAsync(tenantId, "admin"))!
            .Used.Should()
            .Be(2, "another resource type is untouched");
        (await harness.ReadAsync(otherTenant, ResourceType))!
            .Used.Should()
            .Be(9, "another tenant is untouched");
    }

    [Fact]
    public async Task Reconcile_RejectsNegativeCounts()
    {
        // A caller passing a negative count has a defect, and the CHECK constraints (D-Q5) would
        // reject the write anyway — as a raw DbException from deep inside EF. Refusing at the
        // boundary makes the cause legible instead.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 5,
            max: 500,
            usagePeriodStartUtc: April
        );

        await using var ctx = harness.CreateContext(tenantId);
        var repo = harness.CreateRepository(ctx);

        await repo.Invoking(r =>
                r.ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: -1,
                    reserved: 0,
                    periodStartUtc: April
                )
            )
            .Should()
            .ThrowAsync<ArgumentOutOfRangeException>();
        await repo.Invoking(r =>
                r.ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 0,
                    reserved: -1,
                    periodStartUtc: April
                )
            )
            .Should()
            .ThrowAsync<ArgumentOutOfRangeException>();
    }
}
