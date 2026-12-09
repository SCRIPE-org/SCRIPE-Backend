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
/// T15 handler: moves a confirmed reservation to a different resource while transferring capacity atomically.
/// </summary>
public sealed class ChangeReservationResourceCommandHandler
    : ConfirmedReservationChangeCommandHandlerBase,
        IRequestHandler<ChangeReservationResourceCommand, Result<ReservationLifecycleActionResult>>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChangeReservationResourceCommandHandler"/> class.
    /// </summary>
    [ActivatorUtilitiesConstructor]
    public ChangeReservationResourceCommandHandler(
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
        ILogger<ChangeReservationResourceCommandHandler> logger,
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
    /// Moves a confirmed reservation to the target resource, enforcing optimistic concurrency if supplied.
    /// </summary>
    /// <param name="request">Resource change command payload.</param>
    /// <param name="ct">Request cancellation token.</param>
    /// <returns>Updated reservation lifecycle result on success or replay; otherwise an error result.</returns>
    public Task<Result<ReservationLifecycleActionResult>> Handle(
        ChangeReservationResourceCommand request,
        CancellationToken ct
    ) =>
        ExecuteAsync(
            request.ReservationId,
            request.TargetResourceId,
            request.RequestedStartUtc,
            request.RequestedEndUtc,
            request.IdempotencyKey,
            "ResourceSchedulingBooking.ChangeReservationResource",
            "reservations.change-resource",
            "T15",
            CapacityLedgerEntryReason.ReservationResourceChanged,
            "ChangeResource",
            false,
            true,
            request.PriceQuoteId,
            request.RowVersion,
            ct
        );
}
