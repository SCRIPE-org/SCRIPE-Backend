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
/// T12 handler: Confirmed -&gt; NoShow, persisting a reason and releasing capacity atomically.
/// </summary>
public sealed class MarkReservationNoShowCommandHandler
    : ReservationLifecycleActionCommandHandlerBase,
        IRequestHandler<MarkReservationNoShowCommand, Result<ReservationLifecycleActionResult>>
{
    private static readonly TransitionDefinition Definition = new(
        OperationName: "ResourceSchedulingBooking.MarkReservationNoShow",
        Permission: "reservations.no-show",
        ActionName: "mark-no-show",
        FromStatus: ReservationStatus.Confirmed,
        ToStatus: ReservationStatus.NoShow,
        TransitionCode: "T12",
        NotEligibleResourceKey: "booking.notEligibleForNoShow",
        ConcurrentUpdateResourceKey: "booking.noShowConcurrentUpdate",
        CapacityReleaseReason: CapacityLedgerEntryReason.ReservationMarkedNoShow,
        RequiresReason: true
    );

    /// <summary>
    /// Initializes a new instance of the <see cref="MarkReservationNoShowCommandHandler"/> class.
    /// </summary>
    public MarkReservationNoShowCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<MarkReservationNoShowCommandHandler> logger,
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
    /// Marks a confirmed reservation as no-show, recording the reason and releasing its capacity.
    /// </summary>
    /// <param name="request">No-show command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public Task<Result<ReservationLifecycleActionResult>> Handle(
        MarkReservationNoShowCommand request,
        CancellationToken ct
    ) =>
        ExecuteAsync(request.ReservationId, request.IdempotencyKey, request.Reason, Definition, ct);
}
