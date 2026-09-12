using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Primitives;
using AstraFlow.Mediator;
using Microsoft.Extensions.Logging;
using ResourceSchedulingBooking.Application.Abstractions;
using ResourceSchedulingBooking.Application.Services;
using ResourceSchedulingBooking.Domain.ConflictEngine;
using ResourceSchedulingBooking.Domain.Entities;
using ResourceSchedulingBooking.Domain.Interfaces;

namespace ResourceSchedulingBooking.Application.Commands;

/// <summary>
/// Handler for CreateHoldCommand (T03/T04) — see the command's own doc comment for the full
/// sequence. Order of operations and why:
///
/// 1. Tenant + permission (D-21) — cheapest checks, no writes, fail fast.
/// 2. Idempotency lookup (D-09) — read-only; a hit short-circuits everything below.
/// 3. Load + validate Reservation/SchedulableResource, resolve availability — still read-only.
/// 4. Reserve the quota slot (D-22) FIRST, via <see cref="IQuotaCounterService"/>. This call
///    necessarily happens outside this module's own database transaction (Entitlements owns a
///    separate DbContext — AGENTS.md §6.1 forbids a shared one), so "both-or-neither" with
///    capacity is achieved by explicit compensation
///    (<see cref="IQuotaCounterService.ReleaseReservationAsync"/>), not a joint ACID transaction —
///    the same sequential-with-compensation shape D-23 establishes for the CatalogPricing
///    boundary. Reserving quota BEFORE capacity means a quota failure never has to unwind any
///    capacity write.
/// 5. Inside one explicit database transaction: run the D-24 CAS retry loop
///    (<see cref="ICapacityBucketAllocator"/>) and, only if it succeeds, write
///    BookingHold + CapacityLedgerEntry + BookingStatusHistory + the idempotency record + the
///    Reservation status update, then commit. Any failure inside this step rolls the transaction
///    back explicitly (not merely on a thrown exception) and releases the quota slot reserved in
///    step 4 — "nothing partially commits" holds for both stores, achieved by ordering +
///    compensation rather than a single cross-database transaction.
/// </summary>
public sealed class CreateHoldCommandHandler : IRequestHandler<CreateHoldCommand, Result<CreateHoldResult>>
{
    private const string CreatePermission = "booking-holds.create";
    private const string OperationName = "ResourceSchedulingBooking.CreateHold";
    // VEN-01B: the canonical shared constant, not a literal. Entitlements provisions the counter
    // row under this same value, so a mismatch is now a compile error rather than a silently
    // unenforced quota — a missing row makes TryReserveSlotAsync grant unconditionally.
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;

    /// <summary>
    /// No hold-duration configuration exists anywhere in the shipped schema/feature-gate set
    /// (verified — see work-package report). A fixed 15-minute hold is a documented placeholder
    /// consistent with common booking-hold UX; making it tenant/resource-configurable is future
    /// work, not blocked by this constant.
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
    private readonly IResourceSchedulingBookingUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly ICurrentUser _currentUser;
    private readonly ILogger<CreateHoldCommandHandler> _logger;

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
        IResourceSchedulingBookingUnitOfWork unitOfWork,
        ILocalizer localizer,
        ICurrentUser currentUser,
        ILogger<CreateHoldCommandHandler> logger)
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
    }

    public async Task<Result<CreateHoldResult>> Handle(CreateHoldCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        // D-21: re-resolved from trusted server context at execution, before any write — never
        // from a client-supplied claim or permissions cached when a page loaded.
        if (!_currentUser.HasPermission(CreatePermission))
        {
            // D-21 point 5: audit the denied attempt with actor/tenant/operation/correlation only
            // — never resource or customer detail.
            _logger.LogWarning(
                "Booking hold denied: actor {ActorId} tenant {TenantId} lacks permission {Permission} (correlation {CorrelationId}).",
                _currentUser.Id, tenantId, CreatePermission, Guid.NewGuid());
            return Error.Forbidden(ErrorCodes.Forbidden, _l["booking.permissionDenied"]);
        }

        var idempotencyKeyResult = IdempotencyKey.Create(tenantId.Value, OperationName, request.IdempotencyKey);
        if (!idempotencyKeyResult.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(idempotencyKeyResult.Error);
        }

        // D-09/Q8: a duplicate key returns the original result without re-executing or
        // double-reserving anything.
        var existingRecord = await _idempotencyRepository.GetAsync(OperationName, request.IdempotencyKey, ct);
        if (existingRecord is not null)
        {
            return BookingIdempotencyRecordMapper.Deserialize<CreateHoldResult>(existingRecord);
        }

        var reservationId = _idEncryption.TryDecrypt(request.ReservationId);
        if (!reservationId.HasValue)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["entity.invalidId", new { entity = _l.Entity("reservation") }]);
        }

        var reservation = await _reservationRepository.GetByIdAsync(reservationId.Value, ct);
        if (reservation == null || reservation.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        // T03 (from Requested) and T04 (walk-in fast path, from Draft) are the only valid sources —
        // VEN-05: read that from the lifecycle matrix rather than restating it, so this stays in
        // agreement with D-01 by construction. Still only an early-out, not an interlock; the
        // transition itself is linearized by the CAS further down.
        if (!reservation.CanTransitionTo(ReservationStatus.Held))
        {
            return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notEligibleForHold"]);
        }

        var resource = await _resourceRepository.GetByIdAsync(reservation.ResourceId, ct);
        if (resource == null || resource.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("schedulableResource"));
        }

        if (resource.IsComposite || resource.Capacity is null)
        {
            // Composite/partition/named-unit capacity models are explicitly out of scope for this
            // work package (Decision Register, 2026-08-07 changelog entry, point 3).
            return Error.Validation(ErrorCodes.ValidationFailed, _l["booking.compositeNotBookable"]);
        }

        // Captured as a non-nullable local right after the check above (rather than relying on
        // nullable-flow narrowing of `resource.Capacity` across the several `await`s below).
        var capacityPolicy = resource.Capacity;

        var interval = new TimeInterval(
            DateTime.SpecifyKind(reservation.RequestedStartUtc, DateTimeKind.Utc),
            DateTime.SpecifyKind(reservation.RequestedEndUtc, DateTimeKind.Utc));

        // No setup/cleanup buffer configuration is shipped on SchedulableResource/CapacityPolicy
        // yet (verified — see work-package report), so buffers are zero here; AllocationRequest's
        // buffer parameters exist in the pure engine for when that configuration lands.
        var allocationRequest = new AllocationRequest(resource.Id, reservation.Quantity, interval);

        var availabilityResult = await _availabilityResolver.ResolveAsync(resource.Id, allocationRequest.EffectiveInterval, ct);
        if (!availabilityResult.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(availabilityResult.Error);
        }

        // D-22: reserve the quota slot BEFORE capacity, so a quota failure never needs to unwind
        // a capacity write. Both-or-neither is achieved by this ordering plus explicit release
        // below, not a shared transaction (Entitlements owns its own DbContext).
        var quotaReserved = await _quotaCounterService.TryReserveSlotAsync(tenantId.Value, QuotaResourceType, ct);
        if (!quotaReserved)
        {
            var quotaError = Error.Validation(ErrorCodes.QuotaExceeded, _l["booking.quotaExceeded"]);
            await PersistIdempotencyOutcomeAsync(tenantId.Value, request.IdempotencyKey, Result.Failure<CreateHoldResult>(quotaError), ct);
            return quotaError;
        }

        var graph = ResourceGraph.ForLeaf(resource.Id);
        var policies = new[] { capacityPolicy };

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            var allocationResult = await _capacityAllocator.TryAllocateAsync(
                tenantId.Value, graph, policies, availabilityResult.Value, allocationRequest, ct);

            if (!allocationResult.IsSuccess)
            {
                // CAS retry exhaustion — transient and explicitly retry-safe (D-24). Rolled back
                // and NOT cached under the idempotency key; see CreateHoldCommandHandler class doc
                // / PersistentBookingIdempotencyStore's doc comment for the full rationale.
                await _unitOfWork.RollbackTransactionAsync(ct);
                await _quotaCounterService.ReleaseReservationAsync(tenantId.Value, QuotaResourceType, ct);
                return Result.Failure<CreateHoldResult>(allocationResult.Error);
            }

            var outcome = allocationResult.Value;
            if (!outcome.Evaluation.IsAllowed)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                await _quotaCounterService.ReleaseReservationAsync(tenantId.Value, QuotaResourceType, ct);
                var rejection = ConflictRejectionMapper.ToError(outcome.Evaluation, _l);
                await PersistIdempotencyOutcomeAsync(tenantId.Value, request.IdempotencyKey, Result.Failure<CreateHoldResult>(rejection), ct);
                return rejection;
            }

            // Capacity AND quota are now genuinely secured — commit everything else together.
            var fromStatus = reservation.Status;
            var transitionCode = fromStatus == ReservationStatus.Requested ? "T03" : "T04";

            // VEN-05: the eligibility check near the top of this method read `reservation.Status`
            // into memory long before this transaction opened, so it is an early-out, never an
            // interlock — two concurrent CreateHolds for the same reservation both pass it. Make
            // the transition itself the linearization point: an UPDATE that still names the
            // expected `from` status, so exactly one of them can affect the row.
            //
            // Deliberately placed before the hold, ledger and history are built, so the losing side
            // has nothing to discard and cannot leave a half-formed hold behind.
            var transitioned = await _reservationRepository.TryTransitionStatusAsync(
                reservation.Id, fromStatus, ReservationStatus.Held, ct);

            if (transitioned == 0)
            {
                await _unitOfWork.RollbackTransactionAsync(ct);
                await _quotaCounterService.ReleaseReservationAsync(tenantId.Value, QuotaResourceType, ct);

                // Same condition and same error as the early eligibility check, just detected later
                // — and, like that check, deliberately NOT cached against the idempotency key: the
                // reservation now belongs to another hold, so a replay should re-observe live state
                // rather than be permanently bound to this failure.
                return Error.Conflict(ErrorCodes.OperationConflict, _l["booking.notEligibleForHold"]);
            }

            // ExecuteUpdate does not feed the change tracker, so bring the tracked instance back in
            // line with the row we just wrote. The resulting redundant UPDATE at commit is accepted
            // in exchange for not leaving a stale Status on a live entity for later code to read.
            //
            // Goes through the domain guard like every other transition (VEN-05) rather than
            // assigning: the CAS above proves this handler won the race, not that the edge it wrote
            // was legal. Those are separate claims, and only the matrix can make the second one.
            reservation.TransitionTo(ReservationStatus.Held);

            BookingRequest? bookingRequest = fromStatus == ReservationStatus.Requested
                ? await _bookingRequestRepository.GetByReservationIdAsync(reservation.Id, ct)
                : null;

            var expiresAtUtc = DateTime.UtcNow.Add(HoldDuration);
            var hold = new BookingHold
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ReservationId = reservation.Id,
                BookingRequestId = bookingRequest?.Id,
                IdempotencyKey = request.IdempotencyKey,
                Status = BookingHoldStatus.Active,
                ExpiresAtUtc = expiresAtUtc,
            };
            await _bookingHoldRepository.AddAsync(hold, ct);

            foreach (var bucketKey in outcome.TouchedBuckets)
            {
                await _ledgerRepository.AddAsync(new CapacityLedgerEntry
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId.Value,
                    ResourceId = bucketKey.ResourceId,
                    ReservationId = reservation.Id,
                    BookingHoldId = hold.Id,
                    BucketStartUtc = bucketKey.BucketStartUtc,
                    DeltaQuantity = reservation.Quantity,
                    Reason = CapacityLedgerEntryReason.HoldCreated,
                }, ct);
            }

            var correlationId = Guid.NewGuid();
            await _historyRepository.AddAsync(new BookingStatusHistory
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId.Value,
                ReservationId = reservation.Id,
                FromStatus = fromStatus,
                ToStatus = ReservationStatus.Held,
                TransitionCode = transitionCode,
                ActorId = _currentUser.Id,
                CorrelationId = correlationId,
            }, ct);

            var result = new CreateHoldResult(
                _idEncryption.Encrypt(reservation.Id),
                _idEncryption.Encrypt(hold.Id),
                expiresAtUtc);
            var successResult = Result.Success(result);

            await _idempotencyRepository.AddAsync(
                BookingIdempotencyRecordMapper.ToRecord(tenantId.Value, OperationName, request.IdempotencyKey, successResult),
                ct);

            // CommitTransactionAsync flushes the tracked changes (hold, ledger entries, history,
            // reservation status, idempotency record) and commits atomically with the CAS bucket
            // updates already applied inside this same transaction — "nothing partially commits".
            await _unitOfWork.CommitTransactionAsync(ct);

            return successResult;
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(ct);
            await _quotaCounterService.ReleaseReservationAsync(tenantId.Value, QuotaResourceType, ct);
            throw;
        }
    }

    private async Task PersistIdempotencyOutcomeAsync(
        Guid tenantId, string key, Result<CreateHoldResult> result, CancellationToken ct)
    {
        await _idempotencyRepository.AddAsync(
            BookingIdempotencyRecordMapper.ToRecord(tenantId, OperationName, key, result), ct);
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
