using AstraFlow.Assertions;
using Venue.Domain.Entities;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Relational proof for the guarded reservation lifecycle write used by VEN-05B. Handler tests
/// establish which side effects surround the CAS; these tests establish that its SQL predicate is
/// genuinely atomic and remains behind the ambient tenant fence.
/// </summary>
public sealed class ReservationStatusTransitionTests
{
    private static readonly DateTime SlotStart = new(2026, 3, 1, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotEnd = new(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ConcurrentSnapshotBinds_ExactlyOneWins_AndCannotOverwriteCommercialTruth()
    {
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
        var snapshotIds = Enumerable.Range(0, callers).Select(_ => Guid.NewGuid()).ToArray();
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var attempts = snapshotIds
            .Select(async snapshotId =>
            {
                await start.Task;
                await using var context = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(context)
                    .TryBindPriceSnapshotAsync(reservationId, snapshotId);
            })
            .ToArray();

        start.SetResult();
        var rowsAffected = await Task.WhenAll(attempts);

        rowsAffected.Count(rows => rows == 1).Should().Be(1);
        rowsAffected.Count(rows => rows == 0).Should().Be(callers - 1);
        snapshotIds
            .Should()
            .Contain(
                (await harness.ReadReservationAsync(tenantId, reservationId))!
                    .PriceSnapshotId!
                    .Value
            );
    }

    [Fact]
    public async Task SnapshotBind_CannotCrossTenantBoundary()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(ownerTenantId);
        var reservationId = await harness.SeedReservationAsync(
            ownerTenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Held
        );

        await using var otherTenantContext = harness.CreateContext(otherTenantId);
        var affected = await harness
            .CreateRepository(otherTenantContext)
            .TryBindPriceSnapshotAsync(reservationId, Guid.NewGuid());

        affected.Should().Be(0);
        (await harness.ReadReservationAsync(ownerTenantId, reservationId))!
            .PriceSnapshotId.Should()
            .BeNull();
    }

    [Fact]
    public async Task ConcurrentDraftToRequestedTransitions_ExactlyOneWins()
    {
        const int callers = 12;
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Draft
        );

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task;
                await using var context = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(context)
                    .TryTransitionStatusAsync(
                        reservationId,
                        ReservationStatus.Draft,
                        ReservationStatus.Requested
                    );
            })
            .ToArray();

        start.SetResult();
        var rowsAffected = await Task.WhenAll(attempts);

        rowsAffected.Count(rows => rows == 1).Should().Be(1);
        rowsAffected.Count(rows => rows == 0).Should().Be(callers - 1);
        (await harness.ReadReservationAsync(tenantId, reservationId))!
            .Status.Should()
            .Be(ReservationStatus.Requested);
    }

    [Fact]
    public async Task DraftToRequestedTransition_CannotCrossTenantBoundary()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(ownerTenantId);
        var reservationId = await harness.SeedReservationAsync(
            ownerTenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Draft
        );

        await using var otherTenantContext = harness.CreateContext(otherTenantId);
        var rowsAffected = await harness
            .CreateRepository(otherTenantContext)
            .TryTransitionStatusAsync(
                reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Requested
            );

        rowsAffected.Should().Be(0);
        (await harness.ReadReservationAsync(ownerTenantId, reservationId))!
            .Status.Should()
            .Be(ReservationStatus.Draft);
    }

    [Fact]
    public async Task ConcurrentConfirmedToCheckedInTransitions_ExactlyOneWins()
    {
        const int callers = 12;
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

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task;
                await using var context = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(context)
                    .TryTransitionStatusAsync(
                        reservationId,
                        ReservationStatus.Confirmed,
                        ReservationStatus.CheckedIn
                    );
            })
            .ToArray();

        start.SetResult();
        var rowsAffected = await Task.WhenAll(attempts);

        rowsAffected.Count(rows => rows == 1).Should().Be(1);
        rowsAffected.Count(rows => rows == 0).Should().Be(callers - 1);
        (await harness.ReadReservationAsync(tenantId, reservationId))!
            .Status.Should()
            .Be(ReservationStatus.CheckedIn);
    }

    [Fact]
    public async Task ConcurrentCheckInAndNoShow_ExactlyOneTransitionWins()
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

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<int> AttemptAsync(ReservationStatus target)
        {
            await start.Task;
            await using var context = harness.CreateContext(tenantId);
            return await harness
                .CreateRepository(context)
                .TryTransitionStatusAsync(reservationId, ReservationStatus.Confirmed, target);
        }

        var checkIn = AttemptAsync(ReservationStatus.CheckedIn);
        var noShow = AttemptAsync(ReservationStatus.NoShow);
        start.SetResult();

        var rowsAffected = await Task.WhenAll(checkIn, noShow);
        rowsAffected.Should().ContainSingle(rows => rows == 1);
        rowsAffected.Should().ContainSingle(rows => rows == 0);

        var persisted = (await harness.ReadReservationAsync(tenantId, reservationId))!.Status;
        persisted.Should().BeOneOf(ReservationStatus.CheckedIn, ReservationStatus.NoShow);
    }

    [Fact]
    public async Task ConcurrentCheckedInToCompletedTransitions_ExactlyOneWins()
    {
        const int callers = 12;
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.CheckedIn
        );

        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempts = Enumerable
            .Range(0, callers)
            .Select(async _ =>
            {
                await start.Task;
                await using var context = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(context)
                    .TryTransitionStatusAsync(
                        reservationId,
                        ReservationStatus.CheckedIn,
                        ReservationStatus.Completed
                    );
            })
            .ToArray();

        start.SetResult();
        var rowsAffected = await Task.WhenAll(attempts);

        rowsAffected.Count(rows => rows == 1).Should().Be(1);
        rowsAffected.Count(rows => rows == 0).Should().Be(callers - 1);
        (await harness.ReadReservationAsync(tenantId, reservationId))!
            .Status.Should()
            .Be(ReservationStatus.Completed);
    }

    [Fact]
    public async Task Complete_CannotSkipTheCheckedInSourceState()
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

        await using var context = harness.CreateContext(tenantId);

        var attempt = async () =>
            await harness
                .CreateRepository(context)
                .TryTransitionStatusAsync(
                    reservationId,
                    ReservationStatus.Confirmed,
                    ReservationStatus.Completed
                );

        await attempt.Should().ThrowAsync<InvalidOperationException>();
        (await harness.ReadReservationAsync(tenantId, reservationId))!
            .Status.Should()
            .Be(ReservationStatus.Confirmed);
    }

    [Theory]
    [InlineData(ReservationStatus.CheckedIn)]
    [InlineData(ReservationStatus.NoShow)]
    [InlineData(ReservationStatus.Completed)]
    public async Task OperationalTransition_CannotCrossTenantBoundary(ReservationStatus target)
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(ownerTenantId);
        var source =
            target == ReservationStatus.Completed
                ? ReservationStatus.CheckedIn
                : ReservationStatus.Confirmed;
        var reservationId = await harness.SeedReservationAsync(
            ownerTenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            source
        );

        await using var otherTenantContext = harness.CreateContext(otherTenantId);
        var rowsAffected = await harness
            .CreateRepository(otherTenantContext)
            .TryTransitionStatusAsync(reservationId, source, target);

        rowsAffected.Should().Be(0);
        (await harness.ReadReservationAsync(ownerTenantId, reservationId))!
            .Status.Should()
            .Be(source);
    }

    [Fact]
    public async Task ConcurrentConfirmedAllocationChanges_ExactlyOneWins()
    {
        const int callers = 12;
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var sourceResourceId = await harness.SeedResourceAsync(tenantId);
        var firstTargetResourceId = await harness.SeedResourceAsync(tenantId);
        var secondTargetResourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            sourceResourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var attempts = Enumerable
            .Range(0, callers)
            .Select(async index =>
            {
                await start.Task;
                await using var context = harness.CreateContext(tenantId);
                return await harness
                    .CreateRepository(context)
                    .TryUpdateConfirmedAllocationAsync(
                        reservationId,
                        sourceResourceId,
                        SlotStart,
                        SlotEnd,
                        index % 2 == 0 ? firstTargetResourceId : secondTargetResourceId,
                        SlotStart.AddHours(1),
                        SlotEnd.AddHours(1)
                    );
            })
            .ToArray();

        start.SetResult();
        var rowsAffected = await Task.WhenAll(attempts);

        rowsAffected.Count(rows => rows == 1).Should().Be(1);
        rowsAffected.Count(rows => rows == 0).Should().Be(callers - 1);
        var persisted = (await harness.ReadReservationAsync(tenantId, reservationId))!;
        persisted.Status.Should().Be(ReservationStatus.Confirmed);
        new[] { firstTargetResourceId, secondTargetResourceId }
            .Should()
            .Contain(persisted.ResourceId);
        persisted.RequestedStartUtc.Should().Be(SlotStart.AddHours(1));
        persisted.RequestedEndUtc.Should().Be(SlotEnd.AddHours(1));
    }

    [Fact]
    public async Task ConfirmedAllocationChange_CannotCrossTenantBoundary()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var ownerTenantId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        var sourceResourceId = await harness.SeedResourceAsync(ownerTenantId);
        var targetResourceId = await harness.SeedResourceAsync(ownerTenantId);
        var reservationId = await harness.SeedReservationAsync(
            ownerTenantId,
            sourceResourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await using var otherTenantContext = harness.CreateContext(otherTenantId);
        var rowsAffected = await harness
            .CreateRepository(otherTenantContext)
            .TryUpdateConfirmedAllocationAsync(
                reservationId,
                sourceResourceId,
                SlotStart,
                SlotEnd,
                targetResourceId,
                SlotStart.AddHours(1),
                SlotEnd.AddHours(1)
            );

        rowsAffected.Should().Be(0);
        var persisted = (await harness.ReadReservationAsync(ownerTenantId, reservationId))!;
        persisted.ResourceId.Should().Be(sourceResourceId);
        persisted.RequestedStartUtc.Should().Be(SlotStart);
    }

    [Fact]
    public async Task ConfirmedCommercialAllocationChange_AdvancesSnapshotOnlyWithTheExpectedAllocation()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var sourceResourceId = await harness.SeedResourceAsync(tenantId);
        var targetResourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            sourceResourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );
        var previousSnapshotId = Guid.NewGuid();
        var replacementSnapshotId = Guid.NewGuid();
        await using (var seedContext = harness.CreateContext(tenantId))
        {
            var reservation = await seedContext.Reservations.FindAsync(reservationId);
            reservation.Should().NotBeNull();
            reservation.PriceSnapshotId = previousSnapshotId;
            await seedContext.SaveChangesAsync();
        }

        await using var context = harness.CreateContext(tenantId);
        var affected = await harness
            .CreateRepository(context)
            .TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
                reservationId,
                sourceResourceId,
                SlotStart,
                SlotEnd,
                previousSnapshotId,
                targetResourceId,
                SlotStart.AddHours(1),
                SlotEnd.AddHours(1),
                replacementSnapshotId
            );

        affected.Should().Be(1);
        var persisted = (await harness.ReadReservationAsync(tenantId, reservationId))!;
        persisted.ResourceId.Should().Be(targetResourceId);
        persisted.PriceSnapshotId.Should().Be(replacementSnapshotId);

        await using var staleContext = harness.CreateContext(tenantId);
        var staleAffected = await harness
            .CreateRepository(staleContext)
            .TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
                reservationId,
                sourceResourceId,
                SlotStart,
                SlotEnd,
                previousSnapshotId,
                sourceResourceId,
                SlotStart,
                SlotEnd,
                Guid.NewGuid()
            );
        staleAffected.Should().Be(0);
        (await harness.ReadReservationAsync(tenantId, reservationId))!
            .PriceSnapshotId.Should()
            .Be(replacementSnapshotId);
    }
}
