using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Shared T14/T15 protocol. Both operations remain Confirmed and are linearized by the
/// expected-source allocation SQL update after the transfer coordinator has locked both sides.
/// </summary>
public abstract partial class ConfirmedReservationChangeCommandHandlerBase
{
    private const int IdempotencyFingerprintVersion = 1;
    private readonly IReservationRepository _reservations;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IBookingIdempotencyRecordRepository _idempotency;
    private readonly IBookingStatusHistoryRepository _history;
    private readonly ICapacityLedgerEntryRepository _ledger;
    private readonly IAvailabilityProjectionResolver _availability;
    private readonly ICapacityTransferCoordinator _transfer;
    private readonly IIdEncryptionService _ids;
    private readonly IVenueUnitOfWork _uow;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger _logger;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IPriceSnapshotCaptureService? _priceSnapshots;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;
    private readonly ICommercialCapabilityResolver? _capabilityResolver;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfirmedReservationChangeCommandHandlerBase"/> class.
    /// </summary>
    protected ConfirmedReservationChangeCommandHandlerBase(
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
        ILogger logger,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService? priceSnapshots = null,
        IBookingSlotPolicyValidator? slotPolicyValidator = null,
        ICommercialCapabilityResolver? capabilityResolver = null
    )
    {
        _reservations = reservations;
        _resources = resources;
        _idempotency = idempotency;
        _history = history;
        _ledger = ledger;
        _availability = availability;
        _transfer = transfer;
        _ids = ids;
        _uow = uow;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
        _scope = scope;
        _priceSnapshots = priceSnapshots;
        _slotPolicyValidator = slotPolicyValidator;
        _capabilityResolver = capabilityResolver;
    }

    /// <summary>
    /// Validates authorization, scope, idempotency replay, optimistic concurrency, and change preconditions, then executes the capacity transfer transaction.
    /// </summary>
    protected Task<Result<ReservationLifecycleActionResult>> ExecuteAsync(
        string encryptedReservationId,
        string encryptedTargetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        string idempotencyKey,
        string operationName,
        string permission,
        string transitionCode,
        CapacityLedgerEntryReason ledgerReason,
        string actionName,
        bool requiresSameResource,
        bool requiresSameInterval,
        string? encryptedPriceQuoteId,
        CancellationToken ct
    ) =>
        ExecuteAsync(
            encryptedReservationId,
            encryptedTargetResourceId,
            targetStartUtc,
            targetEndUtc,
            idempotencyKey,
            operationName,
            permission,
            transitionCode,
            ledgerReason,
            actionName,
            requiresSameResource,
            requiresSameInterval,
            encryptedPriceQuoteId,
            null,
            ct
        );

    /// <summary>
    /// Validates authorization, scope, idempotency replay, optional <paramref name="rowVersion"/> concurrency token, and change preconditions, then executes the capacity transfer transaction.
    /// </summary>
    protected async Task<Result<ReservationLifecycleActionResult>> ExecuteAsync(
        string encryptedReservationId,
        string encryptedTargetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        string idempotencyKey,
        string operationName,
        string permission,
        string transitionCode,
        CapacityLedgerEntryReason ledgerReason,
        string actionName,
        bool requiresSameResource,
        bool requiresSameInterval,
        string? encryptedPriceQuoteId,
        byte[]? rowVersion,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        if (!_currentUser.HasPermission(permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["booking.changeOperationPermissionDenied"]
            );

        var keyResult = IdempotencyKey.Create(tenantId.Value, operationName, idempotencyKey);
        if (!keyResult.IsSuccess)
            return Result.Failure<ReservationLifecycleActionResult>(keyResult.Error);

        if (
            targetStartUtc.Kind != DateTimeKind.Utc
            || targetEndUtc.Kind != DateTimeKind.Utc
            || targetEndUtc <= targetStartUtc
        )
            return Error.Validation(ErrorCodes.Range, _l["booking.changeOperationIntervalInvalid"]);

        var reservationId = _ids.TryDecrypt(encryptedReservationId);
        var targetResourceId = _ids.TryDecrypt(encryptedTargetResourceId);
        if (!reservationId.HasValue || !targetResourceId.HasValue)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );

        var reservation = await _reservations.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        var source = await _resources.GetByIdAsync(reservation.ResourceId, ct);
        if (
            source is null
            || source.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(source, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        var target = await _resources.GetByIdAsync(targetResourceId.Value, ct);
        if (target is null || target.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        var targetScope = await _scope.EnsureCanAccessAsync(target, ct);
        if (!targetScope.IsSuccess)
            return Result.Failure<ReservationLifecycleActionResult>(targetScope.Error);

        Guid? priceQuoteId = null;
        if (!string.IsNullOrWhiteSpace(encryptedPriceQuoteId))
        {
            priceQuoteId = _ids.TryDecrypt(encryptedPriceQuoteId);
            if (!priceQuoteId.HasValue)
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("priceQuote") }]
                );
        }

        var requestFingerprint = CreateRequestFingerprint(
            reservationId.Value,
            targetResourceId.Value,
            targetStartUtc,
            targetEndUtc,
            priceQuoteId
        );
        var existing = await _idempotency.GetAsync(operationName, idempotencyKey, ct);
        if (existing is not null)
            return ReplayChange(
                existing,
                reservationId.Value,
                targetResourceId.Value,
                targetStartUtc,
                targetEndUtc,
                requestFingerprint,
                reservation
            );

        if (
            rowVersion is { Length: > 0 }
            && (reservation.RowVersion is null || !reservation.RowVersion.SequenceEqual(rowVersion))
        )
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                _l["booking.changeOperationConcurrent"]
            );

        var validationResult = await ValidateChangePreconditionsAsync(
            reservation,
            target,
            targetResourceId.Value,
            targetStartUtc,
            targetEndUtc,
            priceQuoteId,
            requiresSameResource,
            requiresSameInterval,
            ct
        );
        if (!validationResult.IsSuccess)
            return Result.Failure<ReservationLifecycleActionResult>(validationResult.Error);

        return await ExecuteTransferTransactionAsync(
            tenantId.Value,
            reservation,
            target,
            targetStartUtc,
            targetEndUtc,
            priceQuoteId,
            idempotencyKey,
            operationName,
            transitionCode,
            ledgerReason,
            actionName,
            requestFingerprint,
            ct
        );
    }
}
