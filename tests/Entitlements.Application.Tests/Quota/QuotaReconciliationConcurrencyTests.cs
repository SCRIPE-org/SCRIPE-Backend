using System.Data.Common;
using AwesomeAssertions;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-11B.2. What happens when a live reserve lands while a reconciliation sweep is running.
///
/// Reconciliation writes ABSOLUTE counts, so it is not a delta and cannot be merged with concurrent
/// deltas the way <c>TryReserveSlotAsync</c> and <c>ReleaseReservationAsync</c> merge with each
/// other. This file pins what is actually guaranteed rather than pretending the two compose
/// perfectly — the honest boundary matters here, because the guarantee is weaker than "no
/// interleaving is ever lost" and the next reader deserves to know which.
///
/// Required guarantee: once reconciliation has observed a counter version, a live delta that lands
/// before its absolute write must win. Reconciliation may report contention and let the next sweep
/// retry, but it must never overwrite the delta with a stale source snapshot.
/// </summary>
public sealed class QuotaReconciliationConcurrencyTests
{
    private const string ResourceType = QuotaResourceTypes.Reservation;
    private static readonly DateTime April = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ReserveLandingAfterReconcileRead_IsNotLost()
    {
        // Deterministically pause reconciliation immediately before its UPDATE. At that point it
        // has already read Reserved=0. A reserve then lands and changes the row to Reserved=1.
        // Reconciliation must detect that stale observation and affect zero rows rather than
        // restoring Reserved=0.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 10,
            reserved: 0,
            max: 500,
            usagePeriodStartUtc: April
        );

        var gate = new ReconcileUpdateGateInterceptor();
        var reconcileTask = Task.Run(async () =>
        {
            await using var ctx = harness.CreateContext(tenantId, gate);
            return await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 10,
                    reserved: 0,
                    periodStartUtc: April
                );
        });

        await gate.UpdateReached.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await using var reserveContext = harness.CreateContext(tenantId);
            (
                await harness
                    .CreateRepository(reserveContext)
                    .TryReserveSlotAsync(tenantId, ResourceType)
            )
                .Should()
                .BeTrue();
        }
        finally
        {
            gate.Continue();
        }

        (await reconcileTask).Should().Be(0, "the source snapshot became stale before its write");
        (await harness.ReadAsync(tenantId, ResourceType))!
            .Reserved.Should()
            .Be(1, "the concurrent reserve delta must survive reconciliation");
    }

    [Fact]
    public async Task ConcurrentReserveAndReconcile_NeverProduceCorruptState()
    {
        // Twenty reserves racing one reconcile. Whatever order they land in, every observable value
        // must be one a caller actually wrote — never a torn combination, never negative.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 10,
            reserved: 0,
            max: 500,
            usagePeriodStartUtc: April
        );

        var start = new TaskCompletionSource();

        var reserves = Enumerable
            .Range(0, 20)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType);
            });

        var reconcile = Task.Run(async () =>
        {
            await start.Task;
            await using var ctx = harness.CreateContext(tenantId);
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 12,
                    reserved: 5,
                    periodStartUtc: April
                );
        });

        start.SetResult();
        await Task.WhenAll(reserves.Append(reconcile));

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!
            .Reserved.Should()
            .BeGreaterThanOrEqualTo(0, "the non-negative invariant is absolute");
        counter.Used.Should().BeGreaterThanOrEqualTo(0);
        counter
            .Used.Should()
            .BeOneOf([10, 12], "Used is only written by the reconcile in this scenario");
    }

    [Fact]
    public async Task ASweepFollowingTheActivity_ConvergesOnTheTruth()
    {
        // Activity that begins after one sweep's source snapshot is picked up by the next sweep.
        // The hold row remains the durable source; reconciliation never relies on the previous
        // counter value as truth.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 10,
            reserved: 0,
            max: 500,
            usagePeriodStartUtc: April
        );

        // A sweep whose counts were already stale when it wrote them.
        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 12,
                    reserved: 2,
                    periodStartUtc: April
                );
        }

        // Reserves landed after the count was taken and are now unrepresented.
        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType);
            await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType);
        }

        // The next sweep re-derives from source — four live holds — and the counter is correct again.
        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness
                .CreateRepository(ctx)
                .ReconcileAsync(
                    tenantId,
                    ResourceType,
                    used: 12,
                    reserved: 4,
                    periodStartUtc: April
                );
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Reserved.Should().Be(4);
        counter.Used.Should().Be(12);
    }

    [Fact]
    public async Task ConcurrentReconciles_ForTheSamePeriod_LeaveAConsistentCounter()
    {
        // Overlapping sweeps (a slow run still going when the next fires) must not corrupt anything.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(
            tenantId,
            ResourceType,
            used: 1,
            reserved: 1,
            max: 500,
            usagePeriodStartUtc: April
        );

        var start = new TaskCompletionSource();
        var sweeps = Enumerable
            .Range(0, 8)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                await harness
                    .CreateRepository(ctx)
                    .ReconcileAsync(
                        tenantId,
                        ResourceType,
                        used: 20,
                        reserved: 3,
                        periodStartUtc: April
                    );
            })
            .ToList();

        start.SetResult();
        await Task.WhenAll(sweeps);

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Used.Should().Be(20);
        counter.Reserved.Should().Be(3);
        counter.UsagePeriodStartUtc.Should().Be(April);
    }

    private sealed class ReconcileUpdateGateInterceptor : DbCommandInterceptor
    {
        private readonly TaskCompletionSource _updateReached = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private readonly TaskCompletionSource _continue = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        private int _intercepted;

        public Task UpdateReached => _updateReached.Task;

        public void Continue() => _continue.TrySetResult();

        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var isReconcileUpdate =
                command.CommandText.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                && (
                    command.CommandText.Contains(
                        "UsagePeriodStartUtc",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || command.CommandText.Contains(
                        "usage_period_start_utc",
                        StringComparison.OrdinalIgnoreCase
                    )
                );

            if (isReconcileUpdate && Interlocked.Exchange(ref _intercepted, 1) == 0)
            {
                _updateReached.TrySetResult();
                await _continue.Task.WaitAsync(cancellationToken);
            }

            return result;
        }
    }
}
