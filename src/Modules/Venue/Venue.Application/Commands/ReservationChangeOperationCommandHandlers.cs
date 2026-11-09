using System.Security.Cryptography;
using System.Text;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>T13 ordinary cancellation. CheckedIn cancellation is T17 and deliberately has no path
/// through this handler.</summary>
/// <summary>
/// Represents the CancelReservationCommandHandler type.
/// </summary>
public sealed class CancelReservationCommandHandler
    : ReservationLifecycleActionCommandHandlerBase,
        IRequestHandler<CancelReservationCommand, Result<ReservationLifecycleActionResult>>
{
    private const string OperationName = "ResourceSchedulingBooking.CancelReservation";
    private const string Permission = "reservations.cancel";
    private const int MaximumReasonLength = 1000;
    private const int IdempotencyFingerprintVersion = 1;
    private readonly IBookingHoldRepository _holds;
    private readonly IQuotaCounterService _quota;
    private readonly ILogger<CancelReservationCommandHandler> _typedLogger;

    public CancelReservationCommandHandler(
        IReservationRepository reservations,
        IBookingIdempotencyRecordRepository idempotency,
        IBookingStatusHistoryRepository history,
        ICapacityLedgerEntryRepository ledger,
        IResourceCapacityBucketRepository buckets,
        IBookingHoldRepository holds,
        IQuotaCounterService quota,
        IIdEncryptionService ids,
        IVenueUnitOfWork unitOfWork,
        Core.Application.Localization.ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CancelReservationCommandHandler> logger,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
        : base(
            reservations,
            idempotency,
            history,
            ledger,
            buckets,
            ids,
            unitOfWork,
            localizer,
            currentUser,
            logger,
            resources,
            scope
        )
    {
        _holds = holds;
        _quota = quota;
        _typedLogger = logger;
    }

    public async Task<Result<ReservationLifecycleActionResult>> Handle(
        CancelReservationCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        if (!_currentUser.HasPermission(Permission))
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["booking.changeOperationPermissionDenied"]
            );

        var keyResult = IdempotencyKey.Create(
            tenantId.Value,
            OperationName,
            request.IdempotencyKey
        );
        if (!keyResult.IsSuccess)
            return Result.Failure<ReservationLifecycleActionResult>(keyResult.Error);
        var reason = request.Reason?.Trim();
        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        var requestFingerprint = CreateCancellationFingerprint(reservationId.Value, reason);
        var existing = await _idempotencyRepository.GetAsync(
            OperationName,
            request.IdempotencyKey,
            ct
        );
        if (existing is not null)
        {
            if (existing.ValueTypeName == typeof(CancellationIdempotencyReceipt).FullName)
            {
                var receiptResult =
                    BookingIdempotencyRecordMapper.Deserialize<CancellationIdempotencyReceipt>(
                        existing
                    );
                if (!receiptResult.IsSuccess)
                    return Result.Failure<ReservationLifecycleActionResult>(receiptResult.Error);

                var receipt = receiptResult.Value;
                if (
                    receipt.FingerprintVersion != IdempotencyFingerprintVersion
                    || !CryptographicOperations.FixedTimeEquals(
                        Encoding.ASCII.GetBytes(receipt.RequestFingerprint),
                        Encoding.ASCII.GetBytes(requestFingerprint)
                    )
                )
                {
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.idempotencyKeyPayloadConflict"]
                    );
                }

                return Result.Replay(receipt.Result);
            }

            // Older receipts did not include the request reason. Preserve their established
            // reservation-identity compatibility; new receipts bind the reason below.
            var replay =
                BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(
                    existing
                );
            if (replay.IsSuccess)
            {
                var replayReservationId = _idEncryption.TryDecrypt(replay.Value.ReservationId);
                if (
                    !replayReservationId.HasValue
                    || replayReservationId.Value != reservationId.Value
                )
                    return Error.Conflict(
                        ErrorCodes.OperationConflict,
                        _l["booking.idempotencyKeyPayloadConflict"]
                    );
            }

            return replay.IsSuccess ? replay.WithIdempotentReplay() : replay;
        }

        if (string.IsNullOrWhiteSpace(reason))
            return Error.Validation(ErrorCodes.Required, _l["booking.cancellationReasonRequired"]);
        if (reason.Length > MaximumReasonLength)
            return Error.Validation(ErrorCodes.MaxLength, _l["booking.cancellationReasonTooLong"]);

        var source = reservation.Status;
        var ordinarySource =
            source
            is ReservationStatus.Draft
                or ReservationStatus.Requested
                or ReservationStatus.Held
                or ReservationStatus.PendingApproval
                or ReservationStatus.Confirmed;
        if (!ordinarySource || !reservation.CanTransitionTo(ReservationStatus.Cancelled))
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForCancellation"]
            );

        BookingHold? activeHold = null;
        if (source == ReservationStatus.Held)
        {
            activeHold = await _holds.GetActiveByReservationIdAsync(reservation.Id, ct);
            if (activeHold is null)
                return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.noActiveHold"]);
        }

        var correlationId = Guid.NewGuid();
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            if (
                activeHold is not null
                && await _holds.TryReleaseAsync(tenantId.Value, activeHold.Id, ct) == 0
            )
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["booking.changeOperationConcurrent"]
                );
            }

            if (
                await _reservationRepository.TryTransitionStatusAsync(
                    reservation.Id,
                    source,
                    ReservationStatus.Cancelled,
                    ct
                ) == 0
            )
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["booking.changeOperationConcurrent"]
                );
            }

            reservation.TransitionTo(ReservationStatus.Cancelled);
            if (source is ReservationStatus.Held or ReservationStatus.Confirmed)
            {
                var release = await ReleaseCapacityAsync(
                    tenantId.Value,
                    reservation,
                    CapacityLedgerEntryReason.ReservationCancelled,
                    "Cancel",
                    correlationId,
                    ct
                );
                if (!release.IsSuccess)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                    return Result.Failure<ReservationLifecycleActionResult>(release.Error);
                }
            }

            await _historyRepository.AddAsync(
                new BookingStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ReservationId = reservation.Id,
                    FromStatus = source,
                    ToStatus = ReservationStatus.Cancelled,
                    TransitionCode = "T13",
                    ActorId = _currentUser.Id,
                    ActorType = "Staff",
                    Reason = reason,
                    CorrelationId = correlationId,
                },
                ct
            );
            var result = new ReservationLifecycleActionResult(
                _idEncryption.Encrypt(reservation.Id),
                ReservationStatus.Cancelled.ToString()
            );
            var receipt = new CancellationIdempotencyReceipt(
                IdempotencyFingerprintVersion,
                requestFingerprint,
                result
            );
            await _idempotencyRepository.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId.Value,
                    OperationName,
                    request.IdempotencyKey,
                    Result.Success(receipt)
                ),
                ct
            );
            await _unitOfWork.CommitTransactionAsync(ct);

            if (activeHold is not null)
            {
                try
                {
                    await _quota.ReleaseReservationAsync(
                        tenantId.Value,
                        QuotaResourceTypes.Reservation,
                        ct
                    );
                }
                catch (Exception ex)
                {
                    _typedLogger.LogError(
                        ex,
                        "Reservation {ReservationId} cancellation released its hold in RSB but quota release failed for tenant {TenantId}; reconciliation required.",
                        reservation.Id,
                        tenantId.Value
                    );
                }
            }

            _typedLogger.LogInformation(
                "Reservation cancellation committed T13 for reservation {ReservationId} tenant {TenantId} actor {ActorId} correlation {CorrelationId}.",
                reservation.Id,
                tenantId.Value,
                _currentUser.Id,
                correlationId
            );
            return Result.Success(result);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private static string CreateCancellationFingerprint(
        Guid reservationId,
        string? normalizedReason
    )
    {
        var reasonPart = normalizedReason is null
            ? "null"
            : $"{normalizedReason.Length}:{normalizedReason}";
        var canonical = $"cancel-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{reasonPart}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private sealed record CancellationIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationLifecycleActionResult Result
    );
}

/// <summary>Shared T14/T15 protocol. Both operations remain Confirmed and are linearized by the
/// expected-source allocation SQL update after the transfer coordinator has locked both sides.</summary>
/// <summary>
/// Represents the ConfirmedReservationChangeCommandHandlerBase type.
/// </summary>
public abstract class ConfirmedReservationChangeCommandHandlerBase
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
    private readonly Core.Application.Localization.ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger _logger;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IPriceSnapshotCaptureService _priceSnapshots;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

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
        Core.Application.Localization.ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger logger,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService priceSnapshots,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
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
    }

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

        if (reservation.Status != ReservationStatus.Confirmed)
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l["booking.notEligibleForChangeOperation"]
            );

        if (reservation.PriceSnapshotId.HasValue && !priceQuoteId.HasValue)
            return Error.Validation(
                ErrorCodes.Required,
                _l["booking.changeOperationPriceQuoteRequired"]
            );
        if (!reservation.PriceSnapshotId.HasValue && priceQuoteId.HasValue)
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationPriceQuoteUnexpected"]
            );
        if (requiresSameResource && reservation.ResourceId != targetResourceId.Value)
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationCombinedMoveNotSupported"]
            );
        if (
            requiresSameInterval
            && (
                reservation.RequestedStartUtc != targetStartUtc
                || reservation.RequestedEndUtc != targetEndUtc
            )
        )
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationCombinedMoveNotSupported"]
            );
        if (
            reservation.ResourceId == targetResourceId.Value
            && reservation.RequestedStartUtc == targetStartUtc
            && reservation.RequestedEndUtc == targetEndUtc
        )
            return Error.Validation(ErrorCodes.Range, _l["booking.changeOperationNoChange"]);

        if (
            target.ArchivedAtUtc.HasValue
            || target.IsComposite
            || target.Capacity is null
            || target.PublicationStatus != PublicationStatus.Published
        )
            return Error.Validation(
                ErrorCodes.OperationConflict,
                _l["booking.changeOperationTargetNotBookable"]
            );

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                target,
                targetStartUtc,
                targetEndUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
                return Result.Failure<ReservationLifecycleActionResult>(slotValidation.Error);
        }

        var targetInterval = new TimeInterval(targetStartUtc, targetEndUtc);
        var sourceResourceId = reservation.ResourceId;
        var sourceStartUtc = reservation.RequestedStartUtc;
        var sourceEndUtc = reservation.RequestedEndUtc;
        var sourcePriceSnapshotId = reservation.PriceSnapshotId;
        var correlationId = Guid.NewGuid();
        await _uow.BeginTransactionAsync(ct);
        try
        {
            var availability = await _availability.ResolveAsync(target.Id, targetInterval, ct);
            if (!availability.IsSuccess)
            {
                await _uow.RollbackTransactionAsync(ct);
                return Result.Failure<ReservationLifecycleActionResult>(availability.Error);
            }
            var transfer = await _transfer.TryTransferAsync(
                tenantId.Value,
                reservation,
                target,
                targetInterval,
                availability.Value,
                ct
            );
            if (!transfer.IsSuccess)
            {
                await _uow.RollbackTransactionAsync(ct);
                return Result.Failure<ReservationLifecycleActionResult>(transfer.Error);
            }
            if (!transfer.Value.Evaluation.IsAllowed)
            {
                await _uow.RollbackTransactionAsync(ct);
                return ConflictRejectionMapper.ToError(transfer.Value.Evaluation, _l);
            }

            Guid? replacementSnapshotId = null;
            if (priceQuoteId.HasValue)
            {
                var capture = await _priceSnapshots.CapturePendingAsync(
                    new PriceSnapshotCaptureRequest(
                        tenantId.Value,
                        priceQuoteId.Value,
                        reservation.Id,
                        target.Id,
                        reservation.PayerPartyId,
                        reservation.Quantity,
                        targetStartUtc,
                        targetEndUtc,
                        CreateCommercialCaptureKey(operationName, idempotencyKey),
                        _currentUser.Id
                    ),
                    ct
                );
                if (!capture.IsSuccess)
                {
                    await _uow.RollbackTransactionAsync(ct);
                    return Result.Failure<ReservationLifecycleActionResult>(capture.Error);
                }

                replacementSnapshotId = capture.Value.PriceSnapshotId;
            }

            var moved = replacementSnapshotId.HasValue
                ? await _reservations.TryUpdateConfirmedAllocationAndPriceSnapshotAsync(
                    reservation.Id,
                    sourceResourceId,
                    sourceStartUtc,
                    sourceEndUtc,
                    reservation.PriceSnapshotId!.Value,
                    target.Id,
                    targetStartUtc,
                    targetEndUtc,
                    replacementSnapshotId.Value,
                    ct
                )
                : await _reservations.TryUpdateConfirmedAllocationAsync(
                    reservation.Id,
                    sourceResourceId,
                    sourceStartUtc,
                    sourceEndUtc,
                    target.Id,
                    targetStartUtc,
                    targetEndUtc,
                    ct
                );
            if (moved == 0)
            {
                await _uow.RollbackTransactionAsync(ct);
                var winner = await _idempotency.GetAsync(operationName, idempotencyKey, ct);
                return winner is not null
                    ? ReplayChange(
                        winner,
                        reservationId.Value,
                        targetResourceId.Value,
                        targetStartUtc,
                        targetEndUtc,
                        requestFingerprint,
                        reservation
                    )
                    : Error.Conflict(
                        ErrorCodes.ConcurrencyConflict,
                        _l["booking.changeOperationConcurrent"]
                    );
            }

            foreach (var key in transfer.Value.SourceBuckets)
                await AddLedgerAsync(key, -reservation.Quantity);
            foreach (var key in transfer.Value.TargetBuckets)
                await AddLedgerAsync(key, reservation.Quantity);

            reservation.ResourceId = target.Id;
            reservation.RequestedStartUtc = targetStartUtc;
            reservation.RequestedEndUtc = targetEndUtc;
            if (replacementSnapshotId.HasValue)
                reservation.PriceSnapshotId = replacementSnapshotId;
            await _history.AddAsync(
                new BookingStatusHistory
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ReservationId = reservation.Id,
                    FromStatus = ReservationStatus.Confirmed,
                    ToStatus = ReservationStatus.Confirmed,
                    TransitionCode = transitionCode,
                    ActorId = _currentUser.Id,
                    CorrelationId = correlationId,
                    ActorType = "Staff",
                },
                ct
            );
            var result = Result.Success(
                new ReservationLifecycleActionResult(
                    _ids.Encrypt(reservation.Id),
                    ReservationStatus.Confirmed.ToString()
                )
            );
            var receipt = new ChangeIdempotencyReceipt(
                IdempotencyFingerprintVersion,
                requestFingerprint,
                result.Value
            );
            await _idempotency.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId.Value,
                    operationName,
                    idempotencyKey,
                    Result.Success(receipt)
                ),
                ct
            );
            if (replacementSnapshotId.HasValue)
                reservation.RecordCommercialSnapshotChanged(
                    sourcePriceSnapshotId!.Value,
                    target.FacilityResourceProfileId,
                    transitionCode,
                    _currentUser.Id
                );
            await _uow.CommitTransactionAsync(ct);
            if (replacementSnapshotId.HasValue)
                await MarkPriceSnapshotBoundAsync(
                    tenantId.Value,
                    replacementSnapshotId.Value,
                    reservation.Id,
                    ct
                );
            _logger.LogInformation(
                "Reservation {Action} committed {TransitionCode}: reservation {ReservationId} tenant {TenantId} source {SourceResourceId} {SourceStartUtc}-{SourceEndUtc} target {TargetResourceId} {TargetStartUtc}-{TargetEndUtc} correlation {CorrelationId}.",
                actionName,
                transitionCode,
                reservation.Id,
                tenantId.Value,
                sourceResourceId,
                sourceStartUtc,
                sourceEndUtc,
                target.Id,
                targetStartUtc,
                targetEndUtc,
                correlationId
            );
            return result;

            async Task AddLedgerAsync(ResourceBucketKey key, int delta) =>
                await _ledger.AddAsync(
                    new CapacityLedgerEntry
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId.Value,
                        ResourceId = key.ResourceId,
                        ReservationId = reservation.Id,
                        BucketStartUtc = key.BucketStartUtc,
                        DeltaQuantity = delta,
                        Reason = ledgerReason,
                    },
                    ct
                );
        }
        catch
        {
            await _uow.RollbackTransactionAsync(ct);
            throw;
        }
    }

    private static string CreateRequestFingerprint(
        Guid reservationId,
        Guid targetResourceId,
        DateTime targetStartUtc,
        DateTime targetEndUtc,
        Guid? priceQuoteId
    )
    {
        var canonical =
            $"change-v{IdempotencyFingerprintVersion}\n{reservationId:N}\n{targetResourceId:N}"
            + $"\n{targetStartUtc.Ticks}\n{targetEndUtc.Ticks}\n{priceQuoteId?.ToString("N") ?? "-"}";
        return Convert
            .ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)))
            .ToLowerInvariant();
    }

    private Result<ReservationLifecycleActionResult> ReplayChange(
        BookingIdempotencyRecord record,
        Guid requestedReservationId,
        Guid requestedTargetResourceId,
        DateTime requestedStartUtc,
        DateTime requestedEndUtc,
        string requestFingerprint,
        Reservation currentReservation
    )
    {
        if (record.ValueTypeName == typeof(ChangeIdempotencyReceipt).FullName)
        {
            var receiptResult =
                BookingIdempotencyRecordMapper.Deserialize<ChangeIdempotencyReceipt>(record);
            if (!receiptResult.IsSuccess)
                return Result.Failure<ReservationLifecycleActionResult>(receiptResult.Error);

            var receipt = receiptResult.Value;
            if (
                receipt.FingerprintVersion != IdempotencyFingerprintVersion
                || !CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(receipt.RequestFingerprint),
                    Encoding.ASCII.GetBytes(requestFingerprint)
                )
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.idempotencyKeyPayloadConflict"]
                );
            }

            return Result.Replay(receipt.Result);
        }

        // Older receipts did not persist their request payload. Their resulting allocation still
        // lets us reject a different reservation, target, or interval while keeping them readable.
        var replay = BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(
            record
        );
        if (replay.IsSuccess)
        {
            var replayReservationId = _ids.TryDecrypt(replay.Value.ReservationId);
            if (
                !replayReservationId.HasValue
                || replayReservationId.Value != requestedReservationId
                || currentReservation.ResourceId != requestedTargetResourceId
                || currentReservation.RequestedStartUtc != requestedStartUtc
                || currentReservation.RequestedEndUtc != requestedEndUtc
            )
            {
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.idempotencyKeyPayloadConflict"]
                );
            }
        }

        return replay.IsSuccess ? replay.WithIdempotentReplay() : replay;
    }

    private sealed record ChangeIdempotencyReceipt(
        int FingerprintVersion,
        string RequestFingerprint,
        ReservationLifecycleActionResult Result
    );

    private static string CreateCommercialCaptureKey(string operationName, string idempotencyKey) =>
        Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes($"{operationName}:{idempotencyKey}"))
        );

    private async Task MarkPriceSnapshotBoundAsync(
        Guid tenantId,
        Guid priceSnapshotId,
        Guid reservationId,
        CancellationToken ct
    )
    {
        try
        {
            var result = await _priceSnapshots.MarkBoundAsync(
                tenantId,
                priceSnapshotId,
                reservationId,
                _currentUser.Id,
                ct
            );
            if (!result.IsSuccess)
            {
                _logger.LogError(
                    "Reservation commercial change committed for reservation {ReservationId} tenant {TenantId}, but snapshot {PriceSnapshotId} could not be marked bound. Code={ErrorCode}; reconciliation required.",
                    reservationId,
                    tenantId,
                    priceSnapshotId,
                    result.Error.Code
                );
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Reservation commercial change committed for reservation {ReservationId} tenant {TenantId}, but snapshot {PriceSnapshotId} could not be marked bound; reconciliation required.",
                reservationId,
                tenantId,
                priceSnapshotId
            );
        }
    }
}

/// <summary>
/// Represents the RescheduleReservationCommandHandler type.
/// </summary>
public sealed class RescheduleReservationCommandHandler
    : ConfirmedReservationChangeCommandHandlerBase,
        IRequestHandler<RescheduleReservationCommand, Result<ReservationLifecycleActionResult>>
{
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
        Core.Application.Localization.ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<RescheduleReservationCommandHandler> logger,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService priceSnapshots,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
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
            slotPolicyValidator
        ) { }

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
            ct
        );
}

/// <summary>
/// Represents the ChangeReservationResourceCommandHandler type.
/// </summary>
public sealed class ChangeReservationResourceCommandHandler
    : ConfirmedReservationChangeCommandHandlerBase,
        IRequestHandler<ChangeReservationResourceCommand, Result<ReservationLifecycleActionResult>>
{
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
        Core.Application.Localization.ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<ChangeReservationResourceCommandHandler> logger,
        VenueOperationalScopeGuard scope,
        IPriceSnapshotCaptureService priceSnapshots,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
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
            slotPolicyValidator
        ) { }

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
            ct
        );
}
