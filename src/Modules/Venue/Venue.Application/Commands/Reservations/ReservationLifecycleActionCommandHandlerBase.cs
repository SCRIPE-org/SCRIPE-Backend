using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Shared transaction protocol for the narrow live reservation operations (T09/T10/T12). This is
/// orchestration only: transition legality remains exclusively in <see cref="ReservationLifecycle"/>
/// and persistence concurrency remains exclusively in
/// <see cref="IReservationRepository.TryTransitionStatusAsync"/>.
/// </summary>
public abstract partial class ReservationLifecycleActionCommandHandlerBase
{
    private const int MaximumReasonLength = 1000;
    private const int IdempotencyFingerprintVersion = 1;

    /// <summary>Repository for reservation aggregates.</summary>
    protected readonly IReservationRepository _reservationRepository;

    /// <summary>Repository for durable booking idempotency receipts.</summary>
    protected readonly IBookingIdempotencyRecordRepository _idempotencyRepository;

    /// <summary>Repository for booking status transition history.</summary>
    protected readonly IBookingStatusHistoryRepository _historyRepository;

    /// <summary>Repository for capacity ledger entries.</summary>
    protected readonly ICapacityLedgerEntryRepository _ledgerRepository;

    /// <summary>Repository for resource capacity buckets.</summary>
    protected readonly IResourceCapacityBucketRepository _bucketRepository;

    /// <summary>Service for encrypting and decrypting public entity identifiers.</summary>
    protected readonly IIdEncryptionService _idEncryption;

    /// <summary>Unit of work coordinating Venue module database transactions.</summary>
    protected readonly IVenueUnitOfWork _unitOfWork;

    /// <summary>Shared localization service.</summary>
    protected readonly ILocalizer _l;

    /// <summary>Current authenticated user execution context.</summary>
    protected readonly ICurrentUser _currentUser;

    /// <summary>Structured diagnostic logger.</summary>
    protected readonly ILogger _logger;

    /// <summary>Repository for schedulable resources.</summary>
    protected readonly ISchedulableResourceRepository _resourceRepository;

    /// <summary>Operational scope guard verifying actor access to target facilities.</summary>
    protected readonly VenueOperationalScopeGuard _scope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReservationLifecycleActionCommandHandlerBase"/> class.
    /// </summary>
    protected ReservationLifecycleActionCommandHandlerBase(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope
    )
    {
        _reservationRepository = reservationRepository;
        _idempotencyRepository = idempotencyRepository;
        _historyRepository = historyRepository;
        _ledgerRepository = ledgerRepository;
        _bucketRepository = bucketRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
        _resourceRepository = resourceRepository;
        _scope = scope;
    }

    /// <summary>
    /// Metadata describing a single live-operation reservation lifecycle transition.
    /// </summary>
    protected sealed record TransitionDefinition(
        string OperationName,
        string Permission,
        string ActionName,
        ReservationStatus FromStatus,
        ReservationStatus ToStatus,
        string TransitionCode,
        string NotEligibleResourceKey,
        string ConcurrentUpdateResourceKey,
        CapacityLedgerEntryReason? CapacityReleaseReason = null,
        bool RequiresReason = false
    );

    /// <summary>
    /// Validates authorization, scope, idempotency replay, and preconditions, then runs the transition transaction.
    /// </summary>
    protected async Task<Result<ReservationLifecycleActionResult>> ExecuteAsync(
        string encryptedReservationId,
        string idempotencyKey,
        string? reason,
        TransitionDefinition transition,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // D-21: authorization is resolved from trusted server context immediately before the
        // operation. It is independent per action; view or confirm authority never implies live
        // operations authority.
        if (!_currentUser.HasPermission(transition.Permission))
        {
            var deniedCorrelationId = Guid.NewGuid();
            _logger.LogWarning(
                "Reservation {ActionName} denied: actor {ActorId} tenant {TenantId} lacks permission "
                    + "{Permission} (correlation {CorrelationId}).",
                transition.ActionName,
                _currentUser.Id,
                tenantId.Value,
                transition.Permission,
                deniedCorrelationId
            );
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["booking.liveOperationPermissionDenied"]
            );
        }

        var idempotencyKeyResult = IdempotencyKey.Create(
            tenantId.Value,
            transition.OperationName,
            idempotencyKey
        );
        if (!idempotencyKeyResult.IsSuccess)
        {
            return Result.Failure<ReservationLifecycleActionResult>(idempotencyKeyResult.Error);
        }

        var reservationId = _idEncryption.TryDecrypt(encryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (
            resource is null
            || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess
        )
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var normalizedReason = reason?.Trim();
        var requestFingerprint = CreateRequestFingerprint(
            transition.OperationName,
            reservationId.Value,
            normalizedReason
        );

        // A durable receipt cannot preserve authority after the reservation leaves the actor's
        // current operational scope. Validate live target access before reading the cached result.
        var existingRecord = await _idempotencyRepository.GetAsync(
            transition.OperationName,
            idempotencyKey,
            ct
        );
        if (existingRecord is not null)
        {
            return ReplayLifecycleAction(existingRecord, reservationId.Value, requestFingerprint);
        }

        // D-09: current authorization is checked before replay. Required business inputs such as
        // the T12 no-show reason are bound to the key by the request fingerprint.
        if (transition.RequiresReason && string.IsNullOrWhiteSpace(normalizedReason))
        {
            return Error.Validation(ErrorCodes.Required, _l["booking.noShowReasonRequired"]);
        }

        if (normalizedReason?.Length > MaximumReasonLength)
        {
            return Error.Validation(ErrorCodes.MaxLength, _l["booking.noShowReasonTooLong"]);
        }

        // The exact source state identifies this transition code. The matrix remains the lifecycle
        // authority; the explicit source check prevents (for example) T09 from consuming T16's
        // separately-authorized NoShow -> CheckedIn edge merely because that edge is legal.
        if (
            reservation.Status != transition.FromStatus
            || !reservation.CanTransitionTo(transition.ToStatus)
        )
        {
            _logger.LogInformation(
                "Reservation {ActionName} rejected in current state {CurrentStatus}: reservation "
                    + "{ReservationId} tenant {TenantId}.",
                transition.ActionName,
                reservation.Status,
                reservation.Id,
                tenantId.Value
            );
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l[transition.NotEligibleResourceKey]
            );
        }

        return await ExecuteTransitionTransactionAsync(
            tenantId.Value,
            reservation,
            idempotencyKey,
            normalizedReason,
            requestFingerprint,
            transition,
            ct
        );
    }
}
