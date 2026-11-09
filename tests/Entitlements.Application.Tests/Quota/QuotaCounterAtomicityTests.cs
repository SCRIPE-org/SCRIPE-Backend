using AwesomeAssertions;
using Core.Application.Abstractions;

namespace Entitlements.Application.Tests.Quota;

/// <summary>
/// VEN-01A. The integrity properties of <c>QuotaCounter</c> mutations, per Decision Record D-Q2,
/// D-Q3 and D-Q5 (`reports/SCRIPE_Venue_VEN-01_VEN-11_Quota_Semantics_Decision_Record.md`).
///
/// These run against a real relational engine (see <see cref="QuotaCounterTestHarness"/>) because
/// the claim under test is about what happens when two callers land at once. A mocked repository
/// can only confirm that a method was called, which is precisely the assurance that was already
/// present — and wrong — before this work package: the repository's own class comment claimed
/// "atomic SQL updates ... to prevent race conditions" while every mutation was a read, an
/// in-memory edit, and a write of the resulting absolute value.
///
/// Semantics under test (D-Q1): Used = confirmed reservations in the current billing period,
/// Reserved = temporary active holds, Max = the monthly entitlement limit (-1 = unlimited).
/// </summary>
public sealed class QuotaCounterAtomicityTests
{
    private const string ResourceType = QuotaResourceTypes.Reservation;

    [Fact]
    public async Task Harness_CanCreateSchemaAndRoundTripACounter()
    {
        // Not a behaviour test — it isolates harness failure from implementation failure, so a red
        // run elsewhere in this file is never ambiguous about which of the two it is reporting.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();

        await harness.SeedCounterAsync(tenantId, ResourceType, used: 3, reserved: 2, max: 10);

        var counter = await harness.ReadAsync(tenantId, ResourceType);

        counter.Should().NotBeNull();
        counter!.Used.Should().Be(3);
        counter.Reserved.Should().Be(2);
        counter.Max.Should().Be(10);
    }

    // ─────────────────────────── exhaustion ───────────────────────────

    [Fact]
    public async Task Reserve_SucceedsUpToMax_ThenRefuses()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, max: 3);

        var outcomes = new List<bool>();
        for (var i = 0; i < 5; i++)
        {
            await using var ctx = harness.CreateContext(tenantId);
            outcomes.Add(
                await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType)
            );
        }

        outcomes.Should().Equal(true, true, true, false, false);
        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(3);
    }

    [Fact]
    public async Task Reserve_CountsUsedAndReservedTogether_AgainstMax()
    {
        // D-Q1: a confirmed reservation and an in-flight hold both consume the monthly entitlement.
        // Two already used + one held against a max of 3 leaves exactly no room.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 2, reserved: 1, max: 3);

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness
            .CreateRepository(ctx)
            .TryReserveSlotAsync(tenantId, ResourceType);

        reserved.Should().BeFalse();
        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Reserved.Should().Be(1, "a refused reserve must not mutate the row");
        counter.Used.Should().Be(2);
    }

    [Fact]
    public async Task Reserve_IsUnlimited_WhenMaxIsMinusOne()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, max: -1);

        for (var i = 0; i < 12; i++)
        {
            await using var ctx = harness.CreateContext(tenantId);
            (await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType))
                .Should()
                .BeTrue("Max = -1 means unlimited");
        }

        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(12);
    }

    [Fact]
    public async Task Reserve_WithNoCounterRow_IsAllowed()
    {
        // Preserved existing behaviour, stated as a test so it is a decision rather than an
        // accident: no counter row means no quota regime is provisioned for this pair, which is
        // distinct from the quota subsystem having failed (D-Q3). VEN-01B is what gives the booking
        // resource type a row; until then this path is why booking quota is unenforced (F1).
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid(); // deliberately never seeded

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness
            .CreateRepository(ctx)
            .TryReserveSlotAsync(tenantId, ResourceType);

        reserved.Should().BeTrue();
    }

    // ─────────────────────────── concurrency ───────────────────────────

    [Fact]
    public async Task ConcurrentReserves_NeverExceedMax()
    {
        // The core VEN-01A test (F4). Under read-modify-save, every one of these callers SELECTs
        // the same pre-update row, all observe room, and all write Reserved = 1 — the limit is
        // breached and the writes are lost. Only a guarded UPDATE, where the Used + Reserved < Max
        // predicate is evaluated by the engine inside the write, can hold this line.
        const int max = 5;
        const int callers = 20;

        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, max: max);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task; // release all callers together, to overlap the window
                await using var ctx = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(ctx)
                    .TryReserveSlotAsync(tenantId, ResourceType);
            })
            .ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        results.Count(granted => granted).Should().Be(max, "exactly Max callers may win");
        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(max);
    }

    [Fact]
    public async Task ConcurrentReserves_LoseNoIncrements_WhenQuotaIsAmple()
    {
        // The lost-update half of F4, isolated from the limit. With Max unlimited every caller must
        // win, so a final Reserved below the caller count can only mean increments overwrote each
        // other — the failure read-modify-save produces even when no limit is involved.
        const int callers = 20;

        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, max: -1);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(ctx)
                    .TryReserveSlotAsync(tenantId, ResourceType);
            })
            .ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        results.Should().AllSatisfy(granted => granted.Should().BeTrue());
        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(callers);
    }

    // ─────────────────────────── release safety ───────────────────────────

    [Fact]
    public async Task Release_AtZero_DoesNotGoNegative()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, reserved: 0, max: 5);

        await using var ctx = harness.CreateContext(tenantId);
        await harness.CreateRepository(ctx).ReleaseReservationAsync(tenantId, ResourceType);

        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentReleases_NeverDriveReservedNegative()
    {
        // Compensating releases genuinely do outnumber reservations in the wild: CreateHold releases
        // on four distinct failure paths plus a catch-all, and BookingHoldExpiryJob releases again
        // for the same hold if it later expires. An unguarded decrement would settle below zero, and
        // a negative Reserved silently grants free quota forever after.
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, reserved: 3, max: 10);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, 10)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                await harness.CreateRepository(ctx).ReleaseReservationAsync(tenantId, ResourceType);
            })
            .ToList();

        start.SetResult();
        await Task.WhenAll(tasks);

        (await harness.ReadAsync(tenantId, ResourceType))!.Reserved.Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentDecrements_NeverDriveUsedNegative()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 2, max: 10);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, 8)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                await harness.CreateRepository(ctx).DecrementUsedAsync(tenantId, ResourceType);
            })
            .ToList();

        start.SetResult();
        await Task.WhenAll(tasks);

        (await harness.ReadAsync(tenantId, ResourceType))!.Used.Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentIncrements_LoseNoCounts()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, max: -1);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, 15)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                await harness.CreateRepository(ctx).IncrementUsedAsync(tenantId, ResourceType);
            })
            .ToList();

        start.SetResult();
        await Task.WhenAll(tasks);

        (await harness.ReadAsync(tenantId, ResourceType))!.Used.Should().Be(15);
    }

    [Fact]
    public async Task ReserveThenRelease_ReturnsToStartingState()
    {
        await using var harness = new QuotaCounterTestHarness();
        var tenantId = Guid.NewGuid();
        await harness.SeedCounterAsync(tenantId, ResourceType, used: 4, reserved: 0, max: 10);

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).TryReserveSlotAsync(tenantId, ResourceType);
        }

        await using (var ctx = harness.CreateContext(tenantId))
        {
            await harness.CreateRepository(ctx).ReleaseReservationAsync(tenantId, ResourceType);
        }

        var counter = await harness.ReadAsync(tenantId, ResourceType);
        counter!.Reserved.Should().Be(0);
        counter.Used.Should().Be(4, "release cancels a hold; it never touches confirmed usage");
    }
}
