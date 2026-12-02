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
/// T10 handler: CheckedIn -&gt; Completed, releasing capacity atomically.
/// </summary>
public sealed class CompleteReservationCommandHandler
    : ReservationLifecycleActionCommandHandlerBase,
        IRequestHandler<CompleteReservationCommand, Result<ReservationLifecycleActionResult>>
{
    private static readonly TransitionDefinition Definition = new(
        OperationName: "ResourceSchedulingBooking.CompleteReservation",
        Permission: "reservations.complete",
        ActionName: "complete",
        FromStatus: ReservationStatus.CheckedIn,
        ToStatus: ReservationStatus.Completed,
        TransitionCode: "T10",
        NotEligibleResourceKey: "booking.notEligibleForCompletion",
        ConcurrentUpdateResourceKey: "booking.completeConcurrentUpdate",
        CapacityReleaseReason: CapacityLedgerEntryReason.ReservationCompleted
    );

    /// <summary>
    /// Initializes a new instance of the <see cref="CompleteReservationCommandHandler"/> class.
    /// </summary>
    public CompleteReservationCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CompleteReservationCommandHandler> logger,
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
    /// Marks a checked-in reservation as completed and atomically releases its consumed capacity.
    /// </summary>
    /// <param name="request">Completion command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public Task<Result<ReservationLifecycleActionResult>> Handle(
        CompleteReservationCommand request,
        CancellationToken ct
    ) => ExecuteAsync(request.ReservationId, request.IdempotencyKey, null, Definition, ct);
}
