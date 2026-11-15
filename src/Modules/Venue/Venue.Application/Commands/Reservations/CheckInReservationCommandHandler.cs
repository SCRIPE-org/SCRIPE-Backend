using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// T09 handler: Confirmed -&gt; CheckedIn, retaining capacity.
/// </summary>
public sealed class CheckInReservationCommandHandler
    : ReservationLifecycleActionCommandHandlerBase,
        IRequestHandler<CheckInReservationCommand, Result<ReservationLifecycleActionResult>>
{
    private static readonly TransitionDefinition Definition = new(
        OperationName: "ResourceSchedulingBooking.CheckInReservation",
        Permission: "reservations.check-in",
        ActionName: "check-in",
        FromStatus: ReservationStatus.Confirmed,
        ToStatus: ReservationStatus.CheckedIn,
        TransitionCode: "T09",
        NotEligibleResourceKey: "booking.notEligibleForCheckIn",
        ConcurrentUpdateResourceKey: "booking.checkInConcurrentUpdate"
    );

    /// <summary>
    /// Initializes a new instance of the <see cref="CheckInReservationCommandHandler"/> class.
    /// </summary>
    public CheckInReservationCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CheckInReservationCommandHandler> logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope
    )
        : base(
            reservationRepository,
            idempotencyRepository,
            historyRepository,
            ledgerRepository,
            bucketRepository,
            idEncryption,
            unitOfWork,
            localizer,
            currentUser,
            logger,
            resourceRepository,
            scope
        ) { }

    /// <summary>
    /// Checks in a confirmed reservation while preserving its capacity allocation.
    /// </summary>
    /// <param name="request">Check-in command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public Task<Result<ReservationLifecycleActionResult>> Handle(
        CheckInReservationCommand request,
        CancellationToken ct
    ) => ExecuteAsync(request.ReservationId, request.IdempotencyKey, null, Definition, ct);
}
