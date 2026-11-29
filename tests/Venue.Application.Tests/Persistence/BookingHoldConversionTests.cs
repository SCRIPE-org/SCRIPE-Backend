using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// VEN-11A.2. The hold-conversion CAS — <c>Active → Converted</c>, mirroring
/// <c>TryExpireAsync</c>'s D-24 pattern.
///
/// This is the linearization point for T06, and it carries more weight than "mark the hold done".
/// <c>BookingHoldExpiryJob</c> releases a hold's bucket capacity BEFORE it looks at the reservation,
/// and treats a reservation that is no longer <c>Held</c> as a logged warning rather than an abort.
/// The hold's own <c>WHERE Status = Active</c> guard is therefore the only thing standing between a
/// confirmed booking and having its capacity silently released out from under it — so conversion is
/// a correctness requirement, not bookkeeping.
/// </summary>
public sealed class BookingHoldConversionTests
{
    private static readonly DateTime SlotStart = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotEnd = new(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime ConversionNow = SlotStart.AddMinutes(10);

    [Fact]
    public async Task Convert_MovesAnActiveHoldToConverted()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active);

        await using var ctx = harness.CreateContext(tenantId);
        var rows = await harness
            .CreateHoldRepository(ctx)
            .TryConvertAsync(tenantId, holdId, ConversionNow);

        rows.Should().Be(1);
        (await harness.ReadHoldAsync(tenantId, holdId))!
            .Status.Should()
            .Be(BookingHoldStatus.Converted);
    }

    [Theory]
    [InlineData(BookingHoldStatus.Converted)]
    [InlineData(BookingHoldStatus.Released)]
    [InlineData(BookingHoldStatus.Expired)]
    public async Task Convert_RefusesAHoldThatAlreadyLeftActive(BookingHoldStatus status)
    {
        // Zero rows is the signal the caller must treat as "someone else got here first", exactly as
        // TryExpireAsync does. An expired hold in particular must never convert: its capacity has
        // already been released, so confirming against it would produce a booking with no allocation.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(tenantId, reservationId, status);

        await using var ctx = harness.CreateContext(tenantId);
        var rows = await harness
            .CreateHoldRepository(ctx)
            .TryConvertAsync(tenantId, holdId, ConversionNow);

        rows.Should().Be(0);
        (await harness.ReadHoldAsync(tenantId, holdId))!
            .Status.Should()
            .Be(status, "a refused CAS must not mutate");
    }

    [Fact]
    public async Task ConcurrentConversions_ExactlyOneWins()
    {
        // Two operators confirming the same booking at once. Without the status predicate inside the
        // UPDATE both would proceed, producing two confirmations against one allocation.
        const int callers = 12;

        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active);

        var start = new TaskCompletionSource();
        var tasks = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task;
                await using var ctx = harness.CreateContext(tenantId);
                return await harness
                    .CreateHoldRepository(ctx)
                    .TryConvertAsync(tenantId, holdId, ConversionNow);
            })
            .ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        results.Count(rows => rows == 1).Should().Be(1, "exactly one caller may convert the hold");
        results.Count(rows => rows == 0).Should().Be(callers - 1);
    }

    [Fact]
    public async Task Convert_IsScopedToTheTenant()
    {
        // Mirrors TryExpireAsync: this bypasses the ambient filter, so TenantId is re-asserted in the
        // predicate rather than assumed.
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenant = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(ownerTenant);
        var reservationId = await harness.SeedReservationAsync(
            ownerTenant,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(
            ownerTenant,
            reservationId,
            BookingHoldStatus.Active
        );

        await using var ctx = harness.CreateContext(Guid.NewGuid());
        var rows = await harness
            .CreateHoldRepository(ctx)
            .TryConvertAsync(Guid.NewGuid(), holdId, ConversionNow);

        rows.Should().Be(0);
        (await harness.ReadHoldAsync(ownerTenant, holdId))!
            .Status.Should()
            .Be(BookingHoldStatus.Active);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task Convert_RefusesAnActiveHoldThatIsNotLiveAtServerTime(int expiryOffsetSeconds)
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(
            tenantId,
            reservationId,
            BookingHoldStatus.Active,
            ConversionNow.AddSeconds(expiryOffsetSeconds)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var rows = await harness
            .CreateHoldRepository(ctx)
            .TryConvertAsync(tenantId, holdId, ConversionNow);

        rows.Should().Be(0);
        (await harness.ReadHoldAsync(tenantId, holdId))!
            .Status.Should()
            .Be(
                BookingHoldStatus.Active,
                "an expired-but-unswept hold belongs to the expiry path, not T06"
            );
    }

    [Fact]
    public async Task Convert_AllowsAnActiveHoldThatExpiresAfterServerTime()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(
            tenantId,
            reservationId,
            BookingHoldStatus.Active,
            ConversionNow.AddTicks(1)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var rows = await harness
            .CreateHoldRepository(ctx)
            .TryConvertAsync(tenantId, holdId, ConversionNow);

        rows.Should().Be(1);
        (await harness.ReadHoldAsync(tenantId, holdId))!
            .Status.Should()
            .Be(BookingHoldStatus.Converted);
    }

    // ─────────────── expiry must skip a converted hold ───────────────

    [Fact]
    public async Task ExpirySweep_DoesNotSeeAConvertedHold()
    {
        // The protection this whole slice exists for. GetExpiredActiveHoldsForTenantAsync is what the
        // expiry job iterates; a converted hold must not appear there even once it is past its expiry
        // instant, or the job would release the capacity of a live confirmed booking.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        await harness.SeedHoldAsync(
            tenantId,
            reservationId,
            BookingHoldStatus.Converted,
            expiresAtUtc: SlotStart.AddMinutes(-5)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var expired = await harness
            .CreateHoldRepository(ctx)
            .GetExpiredActiveHoldsForTenantAsync(tenantId, SlotStart.AddHours(1));

        expired.Should().BeEmpty("a converted hold is no longer the expiry job's business");
    }

    [Fact]
    public async Task ExpirySweep_StillSeesAnUnconvertedExpiredHold()
    {
        // The control: the sweep itself works, so the emptiness above is conversion doing its job
        // rather than the query being broken.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        await harness.SeedHoldAsync(
            tenantId,
            reservationId,
            BookingHoldStatus.Active,
            expiresAtUtc: SlotStart.AddMinutes(-5)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var expired = await harness
            .CreateHoldRepository(ctx)
            .GetExpiredActiveHoldsForTenantAsync(tenantId, SlotStart.AddHours(1));

        expired.Should().ContainSingle();
    }

    // ─────────────── locating the hold to convert ───────────────

    [Fact]
    public async Task GetActiveByReservationId_FindsTheLiveHold()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var holdId = await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active);

        await using var ctx = harness.CreateContext(tenantId);
        var hold = await harness
            .CreateHoldRepository(ctx)
            .GetActiveByReservationIdAsync(reservationId);

        hold.Should().NotBeNull();
        hold!.Id.Should().Be(holdId);
    }

    [Theory]
    [InlineData(BookingHoldStatus.Converted)]
    [InlineData(BookingHoldStatus.Released)]
    [InlineData(BookingHoldStatus.Expired)]
    public async Task GetActiveByReservationId_IgnoresNonActiveHolds(BookingHoldStatus status)
    {
        // A reservation accumulates holds over its life. Confirm must find the one still holding
        // capacity, not the most recent row.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        await harness.SeedHoldAsync(tenantId, reservationId, status);

        await using var ctx = harness.CreateContext(tenantId);
        var hold = await harness
            .CreateHoldRepository(ctx)
            .GetActiveByReservationIdAsync(reservationId);

        hold.Should().BeNull();
    }
}
