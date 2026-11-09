using Core.Application.Abstractions;
using Core.Application.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Commands;
using Venue.Application.Tests.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;
using Venue.Infrastructure.Persistence.Repositories;

namespace Venue.Application.Tests.Persistence;

/// <summary>
/// Relational proof for the transaction around the already-relational reservation CAS. The sibling
/// status-transition suite drives actual competing SQL updates; these tests prove that the winner's
/// history/idempotency/capacity evidence commits once and post-CAS failure restores the source row.
/// </summary>
public sealed class OperationalLifecycleTransactionTests
{
    private const string EncryptedReservationId = "encrypted-reservation";
    private static readonly DateTime SlotStart = new(2026, 9, 11, 9, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SlotEnd = SlotStart.AddHours(1);

    [Fact]
    public async Task CheckIn_CommitsStatusHistoryAndIdempotencyOnce_AndReplayAddsNothing()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await using (var context = harness.CreateContext(tenantId))
        {
            var handler = CreateCheckInHandler(context, tenantId, actorId, reservationId);
            var command = new CheckInReservationCommand(EncryptedReservationId, "check-in-once");

            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
        }

        await using var verification = harness.CreateContext(tenantId);
        (await verification.Reservations.AsNoTracking().SingleAsync(r => r.Id == reservationId))
            .Status.Should()
            .Be(ReservationStatus.CheckedIn);
        (
            await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(h => h.ReservationId == reservationId && h.TransitionCode == "T09")
                .ToListAsync()
        )
            .Should()
            .ContainSingle()
            .Which.ActorId.Should()
            .Be(actorId);
        (
            await verification
                .BookingIdempotencyRecords.AsNoTracking()
                .Where(r => r.OperationName == "ResourceSchedulingBooking.CheckInReservation")
                .ToListAsync()
        )
            .Should()
            .ContainSingle();
    }

    [Fact]
    public async Task Complete_CommitsTerminalCapacityReleaseExactlyOnce()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.CheckedIn,
            quantity: 2
        );
        await SeedAllocationAsync(harness, tenantId, resourceId, reservationId, quantity: 2);

        await using (var context = harness.CreateContext(tenantId))
        {
            var handler = CreateCompleteHandler(context, tenantId, actorId, reservationId);
            var command = new CompleteReservationCommand(EncryptedReservationId, "complete-once");

            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
        }

        await using var verification = harness.CreateContext(tenantId);
        (await verification.Reservations.AsNoTracking().SingleAsync(r => r.Id == reservationId))
            .Status.Should()
            .Be(ReservationStatus.Completed);
        var buckets = await verification
            .ResourceCapacityBuckets.AsNoTracking()
            .Where(b => b.ResourceId == resourceId)
            .OrderBy(b => b.BucketStartUtc)
            .ToListAsync();
        buckets.Should().HaveCount(2);
        buckets.Should().OnlyContain(bucket => bucket.ConsumedQuantity == 0 && bucket.Version == 1);
        (
            await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(e =>
                    e.ReservationId == reservationId
                    && e.Reason == CapacityLedgerEntryReason.ReservationCompleted
                )
                .ToListAsync()
        )
            .Should()
            .HaveCount(2)
            .And.OnlyContain(entry => entry.DeltaQuantity == -2);
        (
            await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(h => h.ReservationId == reservationId && h.TransitionCode == "T10")
                .ToListAsync()
        )
            .Should()
            .ContainSingle();
    }

    [Fact]
    public async Task NoShow_CommitsReasonHistoryAndTerminalCapacityReleaseExactlyOnce()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed,
            quantity: 2
        );
        await SeedAllocationAsync(harness, tenantId, resourceId, reservationId, quantity: 2);

        await using (var context = harness.CreateContext(tenantId))
        {
            var handler = CreateNoShowHandler(context, tenantId, actorId, reservationId);
            var command = new MarkReservationNoShowCommand(
                EncryptedReservationId,
                "no-show-once",
                "  Customer did not arrive  "
            );

            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
            (await handler.Handle(command, CancellationToken.None)).IsSuccess.Should().BeTrue();
        }

        await using var verification = harness.CreateContext(tenantId);
        (await verification.Reservations.AsNoTracking().SingleAsync(r => r.Id == reservationId))
            .Status.Should()
            .Be(ReservationStatus.NoShow);
        (
            await verification
                .ResourceCapacityBuckets.AsNoTracking()
                .Where(b => b.ResourceId == resourceId)
                .ToListAsync()
        )
            .Should()
            .HaveCount(2)
            .And.OnlyContain(bucket => bucket.ConsumedQuantity == 0);
        (
            await verification
                .CapacityLedgerEntries.AsNoTracking()
                .Where(e =>
                    e.ReservationId == reservationId
                    && e.Reason == CapacityLedgerEntryReason.ReservationMarkedNoShow
                )
                .ToListAsync()
        )
            .Should()
            .HaveCount(2)
            .And.OnlyContain(entry => entry.DeltaQuantity == -2);
        (
            await verification
                .BookingStatusHistories.AsNoTracking()
                .Where(h => h.ReservationId == reservationId && h.TransitionCode == "T12")
                .ToListAsync()
        )
            .Should()
            .ContainSingle()
            .Which.Reason.Should()
            .Be("Customer did not arrive");
    }

    [Fact]
    public async Task PostCasHistoryFailure_RollsBackReservationAndLeavesNoSideEffects()
    {
        await using var harness = new ReservationRepositoryTestHarness();
        var tenantId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var resourceId = await harness.SeedResourceAsync(tenantId);
        var reservationId = await harness.SeedReservationAsync(
            tenantId,
            resourceId,
            SlotStart,
            SlotEnd,
            ReservationStatus.Confirmed
        );

        await using (var context = harness.CreateContext(tenantId))
        {
            var failingHistory = Substitute.For<IBookingStatusHistoryRepository>();
            failingHistory
                .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>())
                .ThrowsAsync(new InvalidOperationException("history unavailable"));
            var handler = CreateCheckInHandler(
                context,
                tenantId,
                actorId,
                reservationId,
                failingHistory
            );

            var act = () =>
                handler.Handle(
                    new CheckInReservationCommand(EncryptedReservationId, "rollback-key"),
                    CancellationToken.None
                );

            await act.Should().ThrowAsync<InvalidOperationException>();
        }

        await using var verification = harness.CreateContext(tenantId);
        (await verification.Reservations.AsNoTracking().SingleAsync(r => r.Id == reservationId))
            .Status.Should()
            .Be(ReservationStatus.Confirmed);
        (
            await verification
                .BookingStatusHistories.AsNoTracking()
                .CountAsync(h => h.ReservationId == reservationId && h.TransitionCode == "T09")
        )
            .Should()
            .Be(0);
        (
            await verification
                .BookingIdempotencyRecords.AsNoTracking()
                .CountAsync(r => r.OperationName == "ResourceSchedulingBooking.CheckInReservation")
        )
            .Should()
            .Be(0);
    }

    private static CheckInReservationCommandHandler CreateCheckInHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId,
        IBookingStatusHistoryRepository? history = null
    )
    {
        var currentUser = CurrentUser(tenantId, actorId, "reservations.check-in");
        var ids = Encryption(reservationId);
        return new CheckInReservationCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            history ?? new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            ids,
            new VenueUnitOfWork(context),
            Localizer(),
            currentUser,
            NullLogger<CheckInReservationCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static CompleteReservationCommandHandler CreateCompleteHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId
    )
    {
        var currentUser = CurrentUser(tenantId, actorId, "reservations.complete");
        return new CompleteReservationCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            Encryption(reservationId),
            new VenueUnitOfWork(context),
            Localizer(),
            currentUser,
            NullLogger<CompleteReservationCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static MarkReservationNoShowCommandHandler CreateNoShowHandler(
        VenueDbContext context,
        Guid tenantId,
        Guid actorId,
        Guid reservationId
    )
    {
        var currentUser = CurrentUser(tenantId, actorId, "reservations.no-show");
        return new MarkReservationNoShowCommandHandler(
            new ReservationRepository(context),
            new BookingIdempotencyRecordRepository(context),
            new BookingStatusHistoryRepository(context),
            new CapacityLedgerEntryRepository(context),
            new ResourceCapacityBucketRepository(context),
            Encryption(reservationId),
            new VenueUnitOfWork(context),
            Localizer(),
            currentUser,
            NullLogger<MarkReservationNoShowCommandHandler>.Instance,
            new SchedulableResourceRepository(context),
            VenueOperationalScopeGuardTestDouble.Allow()
        );
    }

    private static ICurrentUser CurrentUser(Guid tenantId, Guid actorId, string permission)
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(actorId);
        currentUser.HasPermission(permission).Returns(true);
        return currentUser;
    }

    private static IIdEncryptionService Encryption(Guid reservationId)
    {
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        ids.Encrypt(reservationId).Returns(EncryptedReservationId);
        return ids;
    }

    private static ILocalizer Localizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns("localized");
        return localizer;
    }

    private static async Task SeedAllocationAsync(
        ReservationRepositoryTestHarness harness,
        Guid tenantId,
        Guid resourceId,
        Guid reservationId,
        int quantity
    )
    {
        await using var context = harness.CreateContext(tenantId);
        foreach (var bucketStartUtc in new[] { SlotStart, SlotStart.AddMinutes(30) })
        {
            context.ResourceCapacityBuckets.Add(
                new ResourceCapacityBucket
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = resourceId,
                    BucketStartUtc = bucketStartUtc,
                    ConsumedQuantity = quantity,
                    Version = 0,
                    UpdatedAtUtc = SlotStart,
                }
            );
            context.CapacityLedgerEntries.Add(
                new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    ResourceId = resourceId,
                    ReservationId = reservationId,
                    BucketStartUtc = bucketStartUtc,
                    DeltaQuantity = quantity,
                    Reason = CapacityLedgerEntryReason.HoldCreated,
                }
            );
        }
        await context.SaveChangesAsync();
    }
}
