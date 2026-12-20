using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

public sealed class CancelReservationReplayAuthorizationTests
{
    private const string OperationName = "ResourceSchedulingBooking.CancelReservation";
    private const string IdempotencyKey = "cancel-replay-key";
    private const string EncryptedReservationId = "encrypted-reservation-id";

    [Fact]
    [Obsolete]
    public async Task Handle_DeniesCachedReplay_WhenCurrentOperationalScopeWasRevoked()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservations = Substitute.For<IReservationRepository>();
        reservations
            .GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(
                new Reservation
                {
                    Id = reservationId,
                    TenantId = tenantId,
                    ResourceId = resourceId,
                }
            );
        var resources = Substitute.For<ISchedulableResourceRepository>();
        resources
            .GetByIdAsync(resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = resourceId,
                    TenantId = tenantId,
                    FacilityResourceProfileId = Guid.NewGuid(),
                }
            );
        var idempotency = Substitute.For<IBookingIdempotencyRecordRepository>();
        idempotency
            .GetAsync(OperationName, IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId,
                    OperationName,
                    IdempotencyKey,
                    Result.Success(
                        new ReservationLifecycleActionResult(
                            EncryptedReservationId,
                            ReservationStatus.Cancelled.ToString()
                        )
                    )
                )
            );
        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("reservations.cancel").Returns(true);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");

        var handler = new CancelReservationCommandHandler(
            reservations,
            idempotency,
            Substitute.For<IBookingStatusHistoryRepository>(),
            Substitute.For<ICapacityLedgerEntryRepository>(),
            Substitute.For<IResourceCapacityBucketRepository>(),
            Substitute.For<IBookingHoldRepository>(),
            Substitute.For<IQuotaCounterService>(),
            ids,
            Substitute
                .For<IVenueUnitOfWork>()
                .ConfigureExecuteInTransaction<Result<ReservationLifecycleActionResult>>(),
            localizer,
            currentUser,
            Substitute.For<ILogger<CancelReservationCommandHandler>>(),
            resources,
            VenueOperationalScopeGuardTestDouble.Deny()
        );

        var result = await handler.Handle(
            new CancelReservationCommand(
                EncryptedReservationId,
                IdempotencyKey,
                "customer request"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await idempotency
            .DidNotReceive()
            .GetAsync(OperationName, IdempotencyKey, Arg.Any<CancellationToken>());
        await reservations
            .DidNotReceive()
            .TryTransitionStatusAsync(
                Arg.Any<Guid>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    [Obsolete]
    public async Task Handle_ConflictsWhenSuccessfulKeyIsReusedWithDifferentCancellationReason()
    {
        var tenantId = Guid.NewGuid();
        var reservationId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();
        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = tenantId,
            ResourceId = resourceId,
            RequestedStartUtc = new DateTime(2026, 10, 20, 9, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 20, 10, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
        };

        var reservations = Substitute.For<IReservationRepository>();
        reservations.GetByIdAsync(reservationId, Arg.Any<CancellationToken>()).Returns(reservation);
        reservations
            .TryTransitionStatusAsync(
                reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Cancelled,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var resources = Substitute.For<ISchedulableResourceRepository>();
        resources
            .GetByIdAsync(resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = resourceId,
                    TenantId = tenantId,
                    FacilityResourceProfileId = Guid.NewGuid(),
                }
            );

        BookingIdempotencyRecord? savedReceipt = null;
        var idempotency = Substitute.For<IBookingIdempotencyRecordRepository>();
        idempotency
            .GetAsync(OperationName, IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(_ => savedReceipt);
        idempotency
            .AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                savedReceipt = call.Arg<BookingIdempotencyRecord>();
                return Task.FromResult(savedReceipt);
            });

        var ids = Substitute.For<IIdEncryptionService>();
        ids.TryDecrypt(EncryptedReservationId).Returns(reservationId);
        ids.Encrypt(reservationId).Returns(EncryptedReservationId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.HasPermission("reservations.cancel").Returns(true);
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns("localized");

        var history = Substitute.For<IBookingStatusHistoryRepository>();
        history
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(call.Arg<BookingStatusHistory>()));

        var handler = new CancelReservationCommandHandler(
            reservations,
            idempotency,
            history,
            Substitute.For<ICapacityLedgerEntryRepository>(),
            Substitute.For<IResourceCapacityBucketRepository>(),
            Substitute.For<IBookingHoldRepository>(),
            Substitute.For<IQuotaCounterService>(),
            ids,
            Substitute
                .For<IVenueUnitOfWork>()
                .ConfigureExecuteInTransaction<Result<ReservationLifecycleActionResult>>(),
            localizer,
            currentUser,
            Substitute.For<ILogger<CancelReservationCommandHandler>>(),
            resources,
            VenueOperationalScopeGuardTestDouble.Allow()
        );

        var first = await handler.Handle(
            new CancelReservationCommand(
                EncryptedReservationId,
                IdempotencyKey,
                "customer request"
            ),
            CancellationToken.None
        );
        var retry = await handler.Handle(
            new CancelReservationCommand(
                EncryptedReservationId,
                IdempotencyKey,
                "operator request"
            ),
            CancellationToken.None
        );

        first.IsSuccess.Should().BeTrue();
        retry.IsSuccess.Should().BeFalse();
        retry.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        savedReceipt.Should().NotBeNull();
        await history
            .Received(1)
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
        await reservations
            .Received(1)
            .TryTransitionStatusAsync(
                reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Cancelled,
                Arg.Any<CancellationToken>()
            );
    }
}
