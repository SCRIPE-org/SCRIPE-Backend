using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// VEN-11B.2. The two counting queries that are the source of truth for booking quota, and the
/// tenant enumeration that drives the sweep.
///
/// Semantics fixed by the 2026-08-27 decision: CONSUMPTIVE usage over a UTC calendar month.
/// <c>Used</c> counts T06 <c>Held→Confirmed</c> transitions inside <c>[month start, next month
/// start)</c>; <c>Reserved</c> counts live holds. Cancellation does not decrement <c>Used</c>, which
/// is why the history row rather than the reservation's current status is the thing being counted —
/// a booking confirmed and later cancelled keeps its T06 row and keeps consuming the allowance.
///
/// All three run with <c>IgnoreQueryFilters</c> and an explicit <c>TenantId</c> predicate: the sweep
/// is a background job with no ambient tenant, so the ordinary filtered accessors would collapse to
/// <c>TenantId == null</c> and silently count nothing for every real tenant (R-04 / the
/// <c>WebhookRetryJob</c> precedent that <c>BookingHoldExpiryJob</c> already follows).
/// </summary>
public sealed class QuotaUsageCountingTests
{
    private static readonly DateTime PeriodStart = new(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime PeriodEnd = new(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotStart = new(2026, 3, 10, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotEnd = new(2026, 3, 10, 10, 0, 0, DateTimeKind.Utc);

    // ─────────────────── Used: T06 rows inside the period ───────────────────

    [Fact]
    public async Task ConfirmationsInPeriod_AreCounted()
    {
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

        await harness.SeedHistoryAsync(
            tenantId,
            reservationId,
            "T06",
            createdAtUtc: new DateTime(2026, 3, 5, 12, 0, 0, DateTimeKind.Utc)
        );
        await harness.SeedHistoryAsync(
            tenantId,
            reservationId,
            "T06",
            createdAtUtc: new DateTime(2026, 3, 20, 8, 0, 0, DateTimeKind.Utc)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var used = await harness
            .CreateHistoryRepository(ctx)
            .CountTransitionsForTenantAsync(tenantId, "T06", PeriodStart, PeriodEnd);

        used.Should().Be(2);
    }

    [Fact]
    public async Task ConfirmationsOutsidePeriod_AreNotCounted()
    {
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

        await harness.SeedHistoryAsync(
            tenantId,
            reservationId,
            "T06",
            createdAtUtc: new DateTime(2026, 2, 28, 23, 59, 59, DateTimeKind.Utc)
        );
        await harness.SeedHistoryAsync(
            tenantId,
            reservationId,
            "T06",
            createdAtUtc: new DateTime(2026, 4, 1, 0, 0, 1, DateTimeKind.Utc)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var used = await harness
            .CreateHistoryRepository(ctx)
            .CountTransitionsForTenantAsync(tenantId, "T06", PeriodStart, PeriodEnd);

        used.Should().Be(0);
    }

    [Fact]
    public async Task PeriodBoundaries_AreStartInclusiveAndEndExclusive()
    {
        // Half-open [start, end). A confirmation at exactly 00:00:00 on the 1st belongs to the month
        // beginning; one at exactly the next month's 00:00:00 belongs to the NEXT period. Getting
        // this wrong double-counts or drops one confirmation every month, silently.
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

        await harness.SeedHistoryAsync(tenantId, reservationId, "T06", createdAtUtc: PeriodStart);
        await harness.SeedHistoryAsync(tenantId, reservationId, "T06", createdAtUtc: PeriodEnd);

        await using var ctx = harness.CreateContext(tenantId);
        var used = await harness
            .CreateHistoryRepository(ctx)
            .CountTransitionsForTenantAsync(tenantId, "T06", PeriodStart, PeriodEnd);

        used.Should().Be(1, "start is inclusive, end is exclusive");
    }

    [Fact]
    public async Task OnlyT06Counts_NotOtherTransitions()
    {
        // T02/T03/T08 are lifecycle noise here. Only a confirmation consumes the monthly allowance.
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

        foreach (var code in new[] { "T01", "T02", "T03", "T04", "T08" })
        {
            await harness.SeedHistoryAsync(tenantId, reservationId, code, createdAtUtc: SlotStart);
        }
        await harness.SeedHistoryAsync(tenantId, reservationId, "T06", createdAtUtc: SlotStart);

        await using var ctx = harness.CreateContext(tenantId);
        var used = await harness
            .CreateHistoryRepository(ctx)
            .CountTransitionsForTenantAsync(tenantId, "T06", PeriodStart, PeriodEnd);

        used.Should().Be(1);
    }

    [Fact]
    public async Task ConfirmationCount_IsScopedToTheTenant()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();

        var r1 = await harness.SeedReservationAsync(
            tenantId,
            await harness.SeedResourceAsync(tenantId),
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        var r2 = await harness.SeedReservationAsync(
            otherTenant,
            await harness.SeedResourceAsync(otherTenant),
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await harness.SeedHistoryAsync(tenantId, r1, "T06", createdAtUtc: SlotStart);
        await harness.SeedHistoryAsync(otherTenant, r2, "T06", createdAtUtc: SlotStart);
        await harness.SeedHistoryAsync(otherTenant, r2, "T06", createdAtUtc: SlotStart);

        await using var ctx = harness.CreateContext(tenantId);
        var used = await harness
            .CreateHistoryRepository(ctx)
            .CountTransitionsForTenantAsync(tenantId, "T06", PeriodStart, PeriodEnd);

        used.Should().Be(1, "another tenant's confirmations are not this tenant's usage");
    }

    // ─────────────────── Reserved: live holds ───────────────────

    [Fact]
    public async Task ActiveHolds_AreCounted()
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

        await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active);
        await harness.SeedHoldAsync(tenantId, reservationId, BookingHoldStatus.Active);

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness.CreateHoldRepository(ctx).CountActiveForTenantAsync(tenantId);

        reserved.Should().Be(2);
    }

    [Fact]
    public async Task ExpiredButUnsweptHold_StillCountsAsReserved()
    {
        // The subtle one. A hold past ExpiresAtUtc that the expiry job has not yet processed is
        // still Status = Active, and its capacity is still consumed in the bucket. Excluding it here
        // would free the quota slot before the capacity was released, so a reserve could be granted
        // against capacity that is not actually available.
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
            expiresAtUtc: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        );

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness.CreateHoldRepository(ctx).CountActiveForTenantAsync(tenantId);

        reserved
            .Should()
            .Be(1, "still Active means still holding capacity, expiry instant notwithstanding");
    }

    [Theory]
    [InlineData(BookingHoldStatus.Converted)]
    [InlineData(BookingHoldStatus.Released)]
    [InlineData(BookingHoldStatus.Expired)]
    public async Task NonActiveHolds_AreNotCounted(BookingHoldStatus status)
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

        await harness.SeedHoldAsync(tenantId, reservationId, status);

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness.CreateHoldRepository(ctx).CountActiveForTenantAsync(tenantId);

        reserved.Should().Be(0, $"{status} no longer holds capacity");
    }

    [Fact]
    public async Task ActiveHoldCount_IsScopedToTheTenant()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();

        var r1 = await harness.SeedReservationAsync(
            tenantId,
            await harness.SeedResourceAsync(tenantId),
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        var r2 = await harness.SeedReservationAsync(
            otherTenant,
            await harness.SeedResourceAsync(otherTenant),
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );

        await harness.SeedHoldAsync(tenantId, r1, BookingHoldStatus.Active);
        await harness.SeedHoldAsync(otherTenant, r2, BookingHoldStatus.Active);
        await harness.SeedHoldAsync(otherTenant, r2, BookingHoldStatus.Active);

        await using var ctx = harness.CreateContext(tenantId);
        var reserved = await harness.CreateHoldRepository(ctx).CountActiveForTenantAsync(tenantId);

        reserved.Should().Be(1);
    }

    // ─────────────────── tenant enumeration ───────────────────

    [Fact]
    public async Task Enumeration_FindsTenantsWithBookingHistory()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var withConfirmation = Guid.NewGuid();
        var r = await harness.SeedReservationAsync(
            withConfirmation,
            await harness.SeedResourceAsync(withConfirmation),
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        await harness.SeedHistoryAsync(withConfirmation, r, "T06", createdAtUtc: SlotStart);

        await using var ctx = harness.CreateContext(Guid.Empty);
        var tenants = await harness
            .CreateHistoryRepository(ctx)
            .GetDistinctTenantIdsWithActivityAsync();

        tenants.Should().Contain(withConfirmation);
    }

    [Fact]
    public async Task Enumeration_IncludesPriorPeriodActivity_SoUsageCanResetToZero()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var r = await harness.SeedReservationAsync(
            tenantId,
            await harness.SeedResourceAsync(tenantId),
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        await harness.SeedHistoryAsync(
            tenantId,
            r,
            "T06",
            createdAtUtc: new DateTime(2026, 1, 5, 0, 0, 0, DateTimeKind.Utc)
        );

        await using var ctx = harness.CreateContext(Guid.Empty);
        var tenants = await harness
            .CreateHistoryRepository(ctx)
            .GetDistinctTenantIdsWithActivityAsync();

        tenants
            .Should()
            .Contain(
                tenantId,
                "a tenant with only prior-period activity still needs the current month's Used=0 applied"
            );
    }

    [Fact]
    public async Task Enumeration_FindsTenantsWithActiveHolds_EvenWithNoConfirmations()
    {
        // A tenant whose only activity is an open hold still has a Reserved count worth correcting.
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var r = await harness.SeedReservationAsync(
            tenantId,
            await harness.SeedResourceAsync(tenantId),
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );
        await harness.SeedHoldAsync(tenantId, r, BookingHoldStatus.Active);

        await using var ctx = harness.CreateContext(Guid.Empty);
        var tenants = await harness
            .CreateHoldRepository(ctx)
            .GetDistinctTenantIdsWithActivityAsync();

        tenants.Should().Contain(tenantId);
    }

    [Fact]
    public async Task Enumeration_IncludesResolvedHolds_SoFailedQuotaReleaseCanBeRepaired()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var r = await harness.SeedReservationAsync(
            tenantId,
            await harness.SeedResourceAsync(tenantId),
            SlotStart,
            SlotEnd,
            ReservationStatus.Expired
        );
        await harness.SeedHoldAsync(tenantId, r, BookingHoldStatus.Expired);

        await using var ctx = harness.CreateContext(Guid.Empty);
        var tenants = await harness
            .CreateHoldRepository(ctx)
            .GetDistinctTenantIdsWithActivityAsync();

        tenants
            .Should()
            .Contain(
                tenantId,
                "a failed post-expiry quota release leaves no active hold but still needs Reserved=0 reconciled"
            );
    }
}
