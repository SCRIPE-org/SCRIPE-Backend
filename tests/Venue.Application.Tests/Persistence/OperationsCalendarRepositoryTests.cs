using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

public sealed class OperationsCalendarRepositoryTests : IAsyncLifetime
{
    private readonly ReservationRepositoryTestHarness _db = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task Read_IncludesOnlyCapacityOccupyingTruth_AndOnlyALiveActiveHold()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var resource = await _db.SeedResourceAsync(tenant);
        var otherResource = await _db.SeedResourceAsync(otherTenant);
        var from = Utc(2026, 9, 2, 6);
        var to = Utc(2026, 9, 2, 18);
        var asOf = Utc(2026, 9, 2, 8);

        var liveHeld = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 9),
            Utc(2026, 9, 2, 10),
            ReservationStatus.Held
        );
        await _db.SeedHoldAsync(tenant, liveHeld, BookingHoldStatus.Active, Utc(2026, 9, 2, 9, 30));
        var expiredHeld = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 10),
            Utc(2026, 9, 2, 11),
            ReservationStatus.Held
        );
        await _db.SeedHoldAsync(
            tenant,
            expiredHeld,
            BookingHoldStatus.Active,
            Utc(2026, 9, 2, 7, 59)
        );
        var convertedHeld = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 11),
            Utc(2026, 9, 2, 12),
            ReservationStatus.Held
        );
        await _db.SeedHoldAsync(
            tenant,
            convertedHeld,
            BookingHoldStatus.Converted,
            Utc(2026, 9, 2, 12)
        );
        var confirmed = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 12),
            Utc(2026, 9, 2, 13),
            ReservationStatus.Confirmed
        );
        var checkedIn = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 13),
            Utc(2026, 9, 2, 14),
            ReservationStatus.CheckedIn
        );
        await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 14),
            Utc(2026, 9, 2, 15),
            ReservationStatus.Completed
        );
        var crossTenant = await _db.SeedReservationAsync(
            otherTenant,
            otherResource,
            Utc(2026, 9, 2, 9),
            Utc(2026, 9, 2, 10),
            ReservationStatus.Held
        );
        await _db.SeedHoldAsync(
            otherTenant,
            crossTenant,
            BookingHoldStatus.Active,
            Utc(2026, 9, 2, 10)
        );

        await using var context = _db.CreateContext(tenant);
        var result = await _db.CreateRepository(context)
            .GetOperationsCalendarAllocationsAsync([resource, otherResource], from, to, asOf, 500);

        result.IsTruncated.Should().BeFalse();
        result
            .Items.Select(item => item.Reservation.Id)
            .Should()
            .Equal(liveHeld, confirmed, checkedIn);
        result.Items[0].HoldExpiresAtUtc.Should().Be(Utc(2026, 9, 2, 9, 30));
        result.Items.Skip(1).Should().OnlyContain(item => item.HoldExpiresAtUtc == null);
    }

    [Fact]
    public async Task Read_UsesHalfOpenOverlap_OrdersTouchingBookings_AndReportsTruncation()
    {
        var tenant = Guid.NewGuid();
        var resource = await _db.SeedResourceAsync(tenant);
        var from = Utc(2026, 9, 2, 8);
        var to = Utc(2026, 9, 2, 10);
        await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 7),
            from,
            ReservationStatus.Confirmed
        );
        var first = await _db.SeedReservationAsync(
            tenant,
            resource,
            from,
            Utc(2026, 9, 2, 9),
            ReservationStatus.Confirmed
        );
        var second = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(2026, 9, 2, 9),
            to,
            ReservationStatus.Confirmed
        );
        await _db.SeedReservationAsync(
            tenant,
            resource,
            to,
            Utc(2026, 9, 2, 11),
            ReservationStatus.Confirmed
        );

        await using var context = _db.CreateContext(tenant);
        var all = await _db.CreateRepository(context)
            .GetOperationsCalendarAllocationsAsync([resource], from, to, from, 500);
        var truncated = await _db.CreateRepository(context)
            .GetOperationsCalendarAllocationsAsync([resource], from, to, from, 1);

        all.Items.Select(item => item.Reservation.Id).Should().Equal(first, second);
        truncated.Items.Should().ContainSingle();
        truncated.IsTruncated.Should().BeTrue();
    }

    private static DateTime Utc(int year, int month, int day, int hour, int minute = 0) =>
        new(year, month, day, hour, minute, 0, DateTimeKind.Utc);
}
