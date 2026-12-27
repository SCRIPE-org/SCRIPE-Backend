using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Represents the GetReservationOperationalDetailQueryHandler type.
/// </summary>
public sealed class GetReservationOperationalDetailQueryHandler
    : IRequestHandler<
        GetReservationOperationalDetailQuery,
        Result<ReservationOperationalDetailResponse>
    >
{
    private readonly IReservationRepository _reservations;
    private readonly IBookingHoldRepository _holds;
    private readonly IBookingStatusHistoryRepository _history;
    private readonly IIdEncryptionService _ids;
    private readonly IDateTimeProvider _clock;
    private readonly ILocalizer _localizer;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of <see cref="GetReservationOperationalDetailQueryHandler"/>.
    /// </summary>
    public GetReservationOperationalDetailQueryHandler(
        IReservationRepository reservations,
        IBookingHoldRepository holds,
        IBookingStatusHistoryRepository history,
        IIdEncryptionService ids,
        IDateTimeProvider clock,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
    {
        _reservations = reservations;
        _holds = holds;
        _history = history;
        _ids = ids;
        _clock = clock;
        _localizer = localizer;
        _resources = resources;
        _scope = scope;
    }

    /// <summary>
    /// Retrieves the operational detail projection, active hold, and status history for a reservation.
    /// </summary>
    public async Task<Result<ReservationOperationalDetailResponse>> Handle(
        GetReservationOperationalDetailQuery request,
        CancellationToken ct
    )
    {
        var reservationId = _ids.TryDecrypt(request.Id);
        if (!reservationId.HasValue || reservationId.Value == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _localizer["entity.invalidId", new { entity = _localizer.Entity("reservation") }]
            );
        }

        // All three repositories use the request's ambient tenant query filter. Looking up the
        // aggregate first makes missing and cross-tenant ids indistinguishable and prevents any
        // satellite probing when the reservation is outside the caller's tenant.
        var reservation = await _reservations.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("reservation"));

        var resource = await _resources.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _localizer.NotFound("reservation"));

        var asOfUtc = _clock.UtcNow;
        // These repositories share the request-scoped RSB DbContext. EF Core forbids concurrent
        // operations on one context, so keep same-module reads sequential; cross-module frontend
        // enrichment is where independent requests are safely parallelized.
        var hold = await _holds.GetActiveByReservationIdAsync(reservation.Id, ct);
        var historyRows = await _history.GetByReservationIdAsync(reservation.Id, ct);
        var liveHold =
            hold is not null && hold.ExpiresAtUtc > asOfUtc
                ? new ReservationOperationalHoldResponse(_ids.Encrypt(hold.Id), hold.ExpiresAtUtc)
                : null;
        var history = historyRows
            .OrderBy(item => item.CreatedAt)
            .ThenBy(item => item.Id)
            .Select(item => new ReservationStatusHistoryResponse(
                item.FromStatus,
                item.ToStatus,
                item.TransitionCode,
                item.CreatedAt,
                item.Reason
            ))
            .ToArray();

        return Result.Success(
            new ReservationOperationalDetailResponse(
                _ids.Encrypt(reservation.Id),
                reservation.ReservationNumber,
                reservation.Status,
                _ids.Encrypt(reservation.ResourceId),
                reservation.RequestedStartUtc,
                reservation.RequestedEndUtc,
                reservation.Quantity,
                _ids.Encrypt(reservation.CustomerContactId),
                _ids.Encrypt(reservation.PayerContactId),
                reservation.PriceSnapshotId.HasValue
                    ? _ids.Encrypt(reservation.PriceSnapshotId.Value)
                    : null,
                reservation.CreatedAt,
                reservation.ModifiedAt,
                asOfUtc,
                liveHold,
                history,
                reservation.SettlementMode,
                reservation.ExternalSettlementStatus,
                reservation.ExternalSettlementReference,
                reservation.ExternalSettlementConfirmedAtUtc
            )
        );
    }
}
