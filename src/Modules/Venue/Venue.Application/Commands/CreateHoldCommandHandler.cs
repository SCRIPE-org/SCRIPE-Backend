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

/// <summary>
/// Coordinates the creation of temporary resource booking holds.
/// </summary>
/// <remarks>
/// Execution sequence and architectural invariants:
/// 1. Tenant &amp; Permission Verification: Resolves active tenant context and verifies hold creation permissions server-side.
/// 2. Idempotency Check: Reads existing operation record to prevent double-reserving capacity on retried requests.
/// 3. Resource Availability: Validates the target reservation and resource topology, resolving availability intervals.
/// 4. Quota Pre-allocation: Reserves tenant monthly reservation quota via <see cref="IQuotaCounterService"/> prior to locking capacity.
/// 5. Atomic Capacity Allocation: Executes compare-and-swap allocation within an isolated database transaction,
///    committing holds, ledger entries, and audit history simultaneously with compensatory release on failure.
/// </remarks>
/// <summary>
/// Represents the CreateHoldCommandHandler type.
/// </summary>
public sealed partial class CreateHoldCommandHandler
    : IRequestHandler<CreateHoldCommand, Result<CreateHoldResult>>
{
    private const string CreatePermission = "booking-holds.create";
    private const string OperationName = "ResourceSchedulingBooking.CreateHold";

    // VEN-01B: the canonical shared constant, not a literal. Entitlements provisions the counter
    // row under this same value, so a mismatch is now a compile error rather than a silently
    // unenforced quota — a missing row makes TryReserveSlotAsync grant unconditionally.
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;

    /// <summary>
    /// Default duration for holding bookable resource capacity pending payment or confirmation.
    /// </summary>
    private static readonly TimeSpan HoldDuration = TimeSpan.FromMinutes(15);

    private readonly IReservationRepository _reservationRepository;
    private readonly IBookingRequestRepository _bookingRequestRepository;
    private readonly IBookingHoldRepository _bookingHoldRepository;
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository;
    private readonly IBookingStatusHistoryRepository _historyRepository;
    private readonly ICapacityLedgerEntryRepository _ledgerRepository;
    private readonly ISchedulableResourceRepository _resourceRepository;
    private readonly IAvailabilityProjectionResolver _availabilityResolver;
    private readonly ICapacityBucketAllocator _capacityAllocator;
    private readonly IQuotaCounterService _quotaCounterService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IVenueUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CreateHoldCommandHandler> _logger;
    private readonly VenueOperationalScopeGuard _scope;
    private readonly IFeatureChecker _featureChecker;
    private readonly IBookingSlotPolicyValidator? _slotPolicyValidator;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateHoldCommandHandler"/> class with required domain repositories and services.
    /// </summary>
    /// <param name="reservationRepository">Repository for managing reservations.</param>
    /// <param name="bookingRequestRepository">Repository for accessing initial booking requests.</param>
    /// <param name="bookingHoldRepository">Repository for persisting booking holds.</param>
    /// <param name="idempotencyRepository">Repository for ensuring request idempotency.</param>
    /// <param name="historyRepository">Repository for audit history logging.</param>
    /// <param name="ledgerRepository">Repository for capacity ledger entries.</param>
    /// <param name="resourceRepository">Repository for schedulable resources.</param>
    /// <param name="availabilityResolver">Service for evaluating resource availability projections.</param>
    /// <param name="capacityAllocator">Allocator executing compare-and-swap capacity locking.</param>
    /// <param name="quotaCounterService">Cross-module client for managing tenant quotas.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting entity identifiers.</param>
    /// <param name="unitOfWork">Unit of work coordinating transaction boundaries.</param>
    /// <param name="localizer">String localizer for localized messages.</param>
    /// <param name="currentUser">Context accessor for the authenticated user.</param>
    /// <param name="logger">Structured logger instance.</param>
    /// <param name="scope">Operational scope guard.</param>
    /// <param name="featureChecker">Feature and quota checker.</param>
    /// <param name="slotPolicyValidator">Optional validator for resource slot policies.</param>
    /// <exception cref="ArgumentNullException">Thrown if any required dependency is null.</exception>
    /// <remarks>
    /// This constructor enforces non-null dependencies, ensuring that all required services are provided.
    /// </remarks>
    public CreateHoldCommandHandler(
        IReservationRepository reservationRepository,
        IBookingRequestRepository bookingRequestRepository,
        IBookingHoldRepository bookingHoldRepository,
        IBookingIdempotencyRecordRepository idempotencyRepository,
        IBookingStatusHistoryRepository historyRepository,
        ICapacityLedgerEntryRepository ledgerRepository,
        ISchedulableResourceRepository resourceRepository,
        IAvailabilityProjectionResolver availabilityResolver,
        ICapacityBucketAllocator capacityAllocator,
        IQuotaCounterService quotaCounterService,
        IIdEncryptionService idEncryption,
        IVenueUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CreateHoldCommandHandler> logger,
        VenueOperationalScopeGuard scope,
        IFeatureChecker featureChecker,
        IBookingSlotPolicyValidator? slotPolicyValidator = null
    )
    {
        _reservationRepository = reservationRepository;
        _bookingRequestRepository = bookingRequestRepository;
        _bookingHoldRepository = bookingHoldRepository;
        _idempotencyRepository = idempotencyRepository;
        _historyRepository = historyRepository;
        _ledgerRepository = ledgerRepository;
        _resourceRepository = resourceRepository;
        _availabilityResolver = availabilityResolver;
        _capacityAllocator = capacityAllocator;
        _quotaCounterService = quotaCounterService;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _currentUser = currentUser;
        _logger = logger;
        _scope = scope;
        _featureChecker = featureChecker;
        _slotPolicyValidator = slotPolicyValidator;
    }

    /// <summary>
    /// Processes the hold creation request, locking capacity and recording the active hold.
    /// </summary>
    /// <param name="request">The command containing reservation details and idempotency key.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A result containing encrypted identifiers and hold expiration, or a descriptive error.</returns>
    public async Task<Result<CreateHoldResult>> Handle(
        CreateHoldCommand request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // Verify hold creation permission directly from trusted server context.
        if (!_currentUser.HasPermission(CreatePermission))
        {
            _logger.LogWarning(
                "Booking hold denied: actor {ActorId} tenant {TenantId} lacks permission {Permission} (correlation {CorrelationId}).",
                _currentUser.Id,
                tenantId,
                CreatePermission,
                Guid.NewGuid()
            );
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var idempotencyKeyResult = IdempotencyKey.Create(
            tenantId.Value,
            OperationName,
            request.IdempotencyKey
        );
        if (!idempotencyKeyResult.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(idempotencyKeyResult.Error);
        }

        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted || reservation.TenantId != tenantId.Value)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return Result.Failure<CreateHoldResult>(scopeResult.Error);

        // A durable receipt cannot preserve authority after the reservation leaves this actor's
        // current operational scope. Resolve the owning target before returning any cached result.
        var existingRecord = await _idempotencyRepository.GetAsync(
            OperationName,
            request.IdempotencyKey,
            ct
        );
        if (existingRecord is not null)
        {
            var replay = BookingIdempotencyRecordMapper.Deserialize<CreateHoldResult>(
                existingRecord
            );
            if (replay.IsSuccess)
            {
                var replayReservationId = _idEncryption.TryDecrypt(replay.Value.ReservationId);
                if (
                    !replayReservationId.HasValue
                    || replayReservationId.Value != reservationId.Value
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

        // T03 (from Requested) and T04 (walk-in fast path, from Draft) are the only valid sources —
        // VEN-05: read that from the lifecycle matrix rather than restating it, so this stays in
        // agreement with D-01 by construction. Check after receipt lookup so a successful request
        // can replay when its reservation is already Held; the transition CAS remains the write
        // linearization point for requests without a prior successful receipt.
        if (!reservation.CanTransitionTo(ReservationStatus.Held))
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notEligibleForHold"]);
        }

        if (resource.IsComposite || resource.Capacity is null)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["booking.compositeNotBookable"]
            );
        }

        if (_slotPolicyValidator is not null)
        {
            var slotValidation = await _slotPolicyValidator.ValidateSlotAsync(
                resource,
                reservation.RequestedStartUtc,
                reservation.RequestedEndUtc,
                ct
            );
            if (!slotValidation.IsSuccess)
            {
                return Result.Failure<CreateHoldResult>(slotValidation.Error);
            }
        }

        var capacityPolicy = resource.Capacity;

        var interval = new TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc)
        );

        var allocationRequest = new AllocationRequest(resource.Id, reservation.Quantity, interval);

        var availabilityResult = await _availabilityResolver.ResolveAsync(
            resource.Id,
            allocationRequest.EffectiveInterval,
            ct
        );
        if (!availabilityResult.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(availabilityResult.Error);
        }

        var maxActiveHolds = await _featureChecker.GetLimitAsync(
            tenantId.Value,
            "Venue.MaxActiveHolds",
            ct
        );
        if (maxActiveHolds >= 0)
        {
            var activeHoldsCount = await _bookingHoldRepository.CountActiveForTenantAsync(
                tenantId.Value,
                ct
            );
            if (activeHoldsCount >= maxActiveHolds)
            {
                var holdQuotaError = Error.Validation(
                    ErrorCodes.QuotaExceeded,
                    _l["booking.maxActiveHoldsExceeded"]
                );
                await PersistIdempotencyOutcomeAsync(
                    tenantId.Value,
                    request.IdempotencyKey,
                    Result.Failure<CreateHoldResult>(holdQuotaError),
                    ct
                );
                return holdQuotaError;
            }
        }

        // Pre-reserve quota slot before acquiring capacity lock to avoid compensating capacity allocations on quota exhaustion.
        var quotaReserved = await _quotaCounterService.TryReserveSlotAsync(
            tenantId.Value,
            QuotaResourceType,
            ct
        );
        if (!quotaReserved)
        {
            var quotaError = Error.Validation(
                ErrorCodes.QuotaExceeded,
                _l["booking.quotaExceeded"]
            );
            await PersistIdempotencyOutcomeAsync(
                tenantId.Value,
                request.IdempotencyKey,
                Result.Failure<CreateHoldResult>(quotaError),
                ct
            );
            return quotaError;
        }

        var graph = ResourceGraph.ForLeaf(resource.Id);
        var policies = new[] { capacityPolicy };

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var allocationResult = await _capacityAllocator.TryAllocateAsync(
                tenantId.Value,
                graph,
                policies,
                availabilityResult.Value,
                allocationRequest,
                ct
            );

            if (!allocationResult.IsSuccess)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                await _quotaCounterService.ReleaseReservationAsync(
                    tenantId.Value,
                    QuotaResourceType,
                    ct
                );
                return Result.Failure<CreateHoldResult>(allocationResult.Error);
            }

            var outcome = allocationResult.Value;
            if (!outcome.Evaluation.IsAllowed)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                await _quotaCounterService.ReleaseReservationAsync(
                    tenantId.Value,
                    QuotaResourceType,
                    ct
                );
                var rejection = ConflictRejectionMapper.ToError(outcome.Evaluation, _l);
                await PersistIdempotencyOutcomeAsync(
                    tenantId.Value,
                    request.IdempotencyKey,
                    Result.Failure<CreateHoldResult>(rejection),
                    ct
                );
                return rejection;
            }

            // Atomically record hold, capacity ledger entries, status transition history, and commit transaction.
            return await CommitHoldAllocationAsync(
                tenantId.Value,
                reservation,
                outcome,
                request.IdempotencyKey,
                ct
            );
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            await _quotaCounterService.ReleaseReservationAsync(
                tenantId.Value,
                QuotaResourceType,
                ct
            );
            throw;
        }
    }
}
