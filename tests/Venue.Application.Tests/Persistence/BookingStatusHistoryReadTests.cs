using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

public sealed class BookingStatusHistoryReadTests : IAsyncLifetime
{
    private readonly ReservationRepositoryTestHarness _db = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _db.DisposeAsync();

    [Fact]
    public async Task Read_IsTenantIsolatedReservationScopedAndChronological()
    {
        var tenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var resource = await _db.SeedResourceAsync(tenant);
        var otherResource = await _db.SeedResourceAsync(otherTenant);
        var reservation = await _db.SeedReservationAsync(
            tenant,
            resource,
            Utc(10),
            Utc(11),
            ReservationStatus.Held
        );
        var otherReservation = await _db.SeedReservationAsync(
            otherTenant,
            otherResource,
            Utc(10),
            Utc(11),
            ReservationStatus.Held
        );
        await _db.SeedHistoryAsync(tenant, reservation, "T04", Utc(9));
        await _db.SeedHistoryAsync(tenant, reservation, "T01", Utc(8));
        await _db.SeedHistoryAsync(otherTenant, otherReservation, "T01", Utc(7));

        await using var context = _db.CreateContext(tenant);
        var result = await _db.CreateHistoryRepository(context)
            .GetByReservationIdAsync(reservation);

        result.Select(item => item.TransitionCode).Should().Equal("T01", "T04");
        result
            .Should()
            .OnlyContain(item => item.ReservationId == reservation && item.TenantId == tenant);
    }

    private static DateTime Utc(int hour) => new(2026, 9, 10, hour, 0, 0, DateTimeKind.Utc);
}
