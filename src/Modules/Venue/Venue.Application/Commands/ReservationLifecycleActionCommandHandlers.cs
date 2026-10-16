using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Commands;

/// <summary>
/// Shared transaction protocol for the narrow live reservation operations (T09/T10/T12). This is
/// orchestration only: transition legality remains exclusively in <see cref="ReservationLifecycle"/>
/// and persistence concurrency remains exclusively in
/// <see cref="IReservationRepository.TryTransitionStatusAsync"/>.
/// </summary>
public abstract class ReservationLifecycleActionCommandHandlerBase
{
    private const int MaximumReasonLength = 1000;

    protected readonly IReservationRepository _reservationRepository;
    protected readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    protected readonly IBookingStatusHistoryRepository _historyRepository;
    protected readonly ICapacityLedgerEntryRepository _ledgerRepository;
    protected readonly IResourceCapacityBucketRepository _bucketRepository;
    protected readonly IIdEncryptionService _idEncryption;
    protected readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    protected readonly ILocalizer _l;
    protected readonly ICurrentUser _currentUser;
    protected readonly ILogger _logger;
    protected readonly ISchedulableResourceRepository _resourceRepository;
    protected readonly VenueOperationalScopeGuard _scope;

    protected ReservationLifecycleActionCommandHandlerBase(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope)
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
        bool RequiresReason = false);

    protected async Task<Result<ReservationLifecycleActionResult>> ExecuteAsync(
        string encryptedReservationId,
        string idempotencyKey,
        string? reason,
        TransitionDefinition transition,
        CancellationToken ct)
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
                "Reservation {ActionName} denied: actor {ActorId} tenant {TenantId} lacks permission " +
                "{Permission} (correlation {CorrelationId}).",
                transition.ActionName,
                _currentUser.Id,
                tenantId.Value,
                transition.Permission,
                deniedCorrelationId);
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.liveOperationPermissionDenied"]);
        }

        var idempotencyKeyResult = IdempotencyKey.Create(
            tenantId.Value, transition.OperationName, idempotencyKey);
        if (!idempotencyKeyResult.IsSuccess)
        {
            return Result.Failure<ReservationLifecycleActionResult>(idempotencyKeyResult.Error);
        }

        // D-09: a completed replay wins even if a caller subsequently changed optional request
        // fields. The key identifies the original committed operation; it does not start another.
        var existingRecord = await _idempotencyRepository.GetAsync(
            transition.OperationName, idempotencyKey, ct);
        if (existingRecord is not null)
        {
            return BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(existingRecord);
        }

        var normalizedReason = reason?.Trim();
        if (transition.RequiresReason && string.IsNullOrWhiteSpace(normalizedReason))
        {
            return Error.Validation(ErrorCodes.Required, _l["booking.noShowReasonRequired"]);
        }

        if (normalizedReason?.Length > MaximumReasonLength)
        {
            return Error.Validation(ErrorCodes.MaxLength, _l["booking.noShowReasonTooLong"]);
        }

        var reservationId = _idEncryption.TryDecrypt(encryptedReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation is null || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource is null || resource.IsDeleted
            || !(await _scope.EnsureCanAccessAsync(resource, ct)).IsSuccess)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        // The exact source state identifies this transition code. The matrix remains the lifecycle
        // authority; the explicit source check prevents (for example) T09 from consuming T16's
        // separately-authorized NoShow -> CheckedIn edge merely because that edge is legal.
        if (reservation.Status != transition.FromStatus ||
            !reservation.CanTransitionTo(transition.ToStatus))
        {
            _logger.LogInformation(
                "Reservation {ActionName} rejected in current state {CurrentStatus}: reservation " +
                "{ReservationId} tenant {TenantId}.",
                transition.ActionName,
                reservation.Status,
                reservation.Id,
                tenantId.Value);
            return Error.Conflict(
                ErrorCodes.OperationConflict,
                _l[transition.NotEligibleResourceKey]);
        }

        var correlationId = Guid.NewGuid();
        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            // The guarded UPDATE is the linearization point. All later side effects share this RSB
            // transaction, so a loser writes no history, idempotency, or capacity ledger entry.
            var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                reservation.Id,
                transition.FromStatus,
                transition.ToStatus,
                ct);

            if (transitioned == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);

                // Two simultaneous deliveries bearing the same key are one logical operation. The
                // losing CAS has normally waited for the winner's transaction, so after rollback
                // its success record is visible and can be replayed instead of misreported as a
                // conflict. A different-key loser has no matching record and receives the explicit
                // concurrency taxonomy below.
                var winningRecord = await _idempotencyRepository.GetAsync(
                    transition.OperationName, idempotencyKey, ct);
                if (winningRecord is not null)
                {
                    _logger.LogInformation(
                        "Reservation {ActionName} concurrent delivery replayed committed result for " +
                        "tenant {TenantId} (correlation {CorrelationId}).",
                        transition.ActionName,
                        tenantId.Value,
                        correlationId);
                    return BookingIdempotencyRecordMapper.Deserialize<ReservationLifecycleActionResult>(winningRecord);
                }

                _logger.LogInformation(
                    "Reservation {ActionName} lost lifecycle CAS for reservation {ReservationId} tenant " +
                    "{TenantId} (correlation {CorrelationId}).",
                    transition.ActionName,
                    reservation.Id,
                    tenantId.Value,
                    correlationId);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l[transition.ConcurrentUpdateResourceKey]);
            }

            // ExecuteUpdate bypasses the change tracker. Realign the tracked aggregate through the
            // canonical domain guard, never through a second mutable lifecycle authority.
            reservation.TransitionTo(transition.ToStatus);

            if (transition.CapacityReleaseReason.HasValue)
            {
                var releaseResult = await ReleaseCapacityAsync(
                    tenantId.Value,
                    reservation,
                    transition.CapacityReleaseReason.Value,
                    transition.ActionName,
                    correlationId,
                    ct);
                if (!releaseResult.IsSuccess)
                {
                    await _unitOfWork.RollbackTransactionAsync(ct);
                    return Result.Failure<ReservationLifecycleActionResult>(releaseResult.Error);
                }
            }

            await _historyRepository.AddAsync(new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ReservationId = reservation.Id,
                FromStatus = transition.FromStatus,
                ToStatus = transition.ToStatus,
                TransitionCode = transition.TransitionCode,
                ActorId = _currentUser.Id,
                Reason = transition.RequiresReason ? normalizedReason : null,
                CorrelationId = correlationId,
            }, ct);

            var successResult = Result.Success(new ReservationLifecycleActionResult(
                _idEncryption.Encrypt(reservation.Id),
                transition.ToStatus.ToString()));

            await _idempotencyRepository.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(
                    tenantId.Value,
                    transition.OperationName,
                    idempotencyKey,
                    successResult),
                ct);

            await _unitOfWork.CommitTransactionAsync(ct);

            _logger.LogInformation(
                "Reservation {ActionName} committed transition {TransitionCode} from {FromStatus} to " +
                "{ToStatus} for reservation {ReservationId} tenant {TenantId} actor {ActorId} " +
                "(correlation {CorrelationId}).",
                transition.ActionName,
                transition.TransitionCode,
                transition.FromStatus,
                transition.ToStatus,
                reservation.Id,
                tenantId.Value,
                _currentUser.Id,
                correlationId);

            return successResult;
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            throw;
        }
    }

    /// <summary>
    /// Reverses the reservation's current leaf allocation. T14/T15 can move a confirmed
    /// reservation after its original HoldCreated entries were written, so historical hold ledger
    /// rows are evidence, not a safe pointer to the allocation that exists now. The authoritative
    /// current resource/interval/quantity lives on Reservation; the bucket grid is derived with
    /// the same D-24 helper that acquired it. The caller already owns lifecycle CAS, and every
    /// bucket CAS plus negative ledger append remains in the same transaction.
    /// </summary>
    protected async Task<Result> ReleaseCapacityAsync(
        Guid tenantId,
        Reservation reservation,
        CapacityLedgerEntryReason releaseReason,
        string actionName,
        Guid correlationId,
        CancellationToken ct)
    {
        var interval = new Core.Domain.Primitives.TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc));
        var allocationKeys = Venue.Domain.ConflictEngine.ConflictEvaluator.DeriveLockOrder(
            [reservation.ResourceId], interval);

        foreach (var key in allocationKeys)
        {
            var bucket = await _bucketRepository.GetExistingAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                ct);

            if (bucket is null || bucket.ConsumedQuantity < reservation.Quantity)
            {
                _logger.LogError(
                    "Reservation {ActionName} capacity integrity failure for reservation {ReservationId} " +
                    "tenant {TenantId}, resource {ResourceId}, bucket {BucketStartUtc}: bucket present " +
                    "{BucketPresent}, consumed {ConsumedQuantity}, release {ReleaseQuantity} " +
                    "(correlation {CorrelationId}).",
                    actionName,
                    reservation.Id,
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    bucket is not null,
                    bucket?.ConsumedQuantity,
                    reservation.Quantity,
                    correlationId);
                return Error.Conflict(
                    ErrorCodes.OperationConflict,
                    _l["booking.capacityReleaseInconsistent"]);
            }

            var applied = await _bucketRepository.TryApplyDeltaAsync(
                tenantId,
                key.ResourceId,
                key.BucketStartUtc,
                bucket.ConsumedQuantity - reservation.Quantity,
                bucket.Version,
                ct);

            if (applied == 0)
            {
                _logger.LogWarning(
                    "Reservation {ActionName} capacity release lost bucket CAS for reservation " +
                    "{ReservationId} tenant {TenantId}, resource {ResourceId}, bucket {BucketStartUtc} " +
                    "(correlation {CorrelationId}).",
                    actionName,
                    reservation.Id,
                    tenantId,
                    key.ResourceId,
                    key.BucketStartUtc,
                    correlationId);
                return Error.Conflict(
                    ErrorCodes.ConcurrencyConflict,
                    _l["booking.capacityReleaseBusy"]);
            }

            await _ledgerRepository.AddAsync(new CapacityLedgerEntry
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ResourceId = key.ResourceId,
                ReservationId = reservation.Id,
                BucketStartUtc = key.BucketStartUtc,
                DeltaQuantity = -reservation.Quantity,
                Reason = releaseReason,
            }, ct);
        }

        return Result.Success();
    }
}

/// <summary>T09 handler: Confirmed -> CheckedIn, retaining capacity.</summary>
/// <summary>
/// Represents the CheckInReservationCommandHandler type.
/// </summary>
public sealed class CheckInReservationCommandHandler : ReservationLifecycleActionCommandHandlerBase,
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
        ConcurrentUpdateResourceKey: "booking.checkInConcurrentUpdate");

    public CheckInReservationCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CheckInReservationCommandHandler> logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope)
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
            scope)
    {
    }

    public Task<Result<ReservationLifecycleActionResult>> Handle(
        CheckInReservationCommand request, CancellationToken ct) =>
        ExecuteAsync(request.ReservationId, request.IdempotencyKey, null, Definition, ct);
}

/// <summary>T10 handler: CheckedIn -> Completed, releasing capacity atomically.</summary>
/// <summary>
/// Represents the CompleteReservationCommandHandler type.
/// </summary>
public sealed class CompleteReservationCommandHandler : ReservationLifecycleActionCommandHandlerBase,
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
        CapacityReleaseReason: CapacityLedgerEntryReason.ReservationCompleted);

    public CompleteReservationCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CompleteReservationCommandHandler> logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope)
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
            scope)
    {
    }

    public Task<Result<ReservationLifecycleActionResult>> Handle(
        CompleteReservationCommand request, CancellationToken ct) =>
        ExecuteAsync(request.ReservationId, request.IdempotencyKey, null, Definition, ct);
}

/// <summary>T12 handler: Confirmed -> NoShow, persisting a reason and releasing capacity atomically.</summary>
/// <summary>
/// Represents the MarkReservationNoShowCommandHandler type.
/// </summary>
public sealed class MarkReservationNoShowCommandHandler : ReservationLifecycleActionCommandHandlerBase,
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
        RequiresReason: true);

    public MarkReservationNoShowCommandHandler(
        IReservationRepository reservationRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        IResourceCapacityBucketRepository bucketRepository,
        IIdEncryptionService idEncryption,
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<MarkReservationNoShowCommandHandler> logger,
        ISchedulableResourceRepository resourceRepository,
        VenueOperationalScopeGuard scope)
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
            scope)
    {
    }

    public Task<Result<ReservationLifecycleActionResult>> Handle(
        MarkReservationNoShowCommand request, CancellationToken ct) =>
        ExecuteAsync(request.ReservationId, request.IdempotencyKey, request.Reason, Definition, ct);
}
