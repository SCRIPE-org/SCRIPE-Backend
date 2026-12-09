using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// T14 handler: reschedules a confirmed reservation to a new time interval while transferring capacity atomically.
/// </summary>
public sealed class RescheduleReservationCommandHandler
    : ConfirmedReservationChangeCommandHandlerBase,
        IRequestHandler<RescheduleReservationCommand, Result<ReservationLifecycleActionResult>>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RescheduleReservationCommandHandler"/> class.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public RescheduleReservationCommandHandler(
        IReservationRepository reservations,
        ISchedulableResourceRepository resources,
        IBookingIdempotencyRecordRepository idempotency,
        IBookingStatusHistoryRepository history,
        ICapacityLedgerEntryRepository ledger,
        IAvailabilityProjectionResolver availability,
        ICapacityTransferCoordinator transfer,
        IIdEncryptionService ids,
        IVenueUnitOfWork uow,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<RescheduleReservationCommandHandler> logger,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService? priceSnapshots = null,
        IBookingSlotPolicyValidator? slotPolicyValidator = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
        : base(
            reservations,
            resources,
            idempotency,
            history,
            ledger,
            availability,
            transfer,
            ids,
            uow,
            localizer,
            currentUser,
            logger,
            scope,
            priceSnapshots,
            slotPolicyValidator,
            capabilityResolver
        ) { }

    /// <summary>
    /// Reschedules a confirmed reservation to the requested interval, enforcing optimistic concurrency if supplied.
    /// </summary>
    /// <param name="request">Reschedule command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public Task<Result<ReservationLifecycleActionResult>> Handle(
        RescheduleReservationCommand request,
        CancellationToken ct
    ) =>
        ExecuteAsync(
            request.ReservationId,
            request.ResourceId,
            request.RequestedStartUtc,
            request.RequestedEndUtc,
            request.IdempotencyKey,
            "ResourceSchedulingBooking.RescheduleReservation",
            "reservations.reschedule",
            "T14",
            CapacityLedgerEntryReason.ReservationRescheduled,
            "Reschedule",
            true,
            false,
            request.PriceQuoteId,
            request.RowVersion,
            ct
        );
}
