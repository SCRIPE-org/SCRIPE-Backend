using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Services;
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
        var contextResult = await ResolveAuthorizedTargetAndCheckReplayAsync(request, ct);
        if (!contextResult.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(contextResult.Error);
        }

        var (tenantId, reservation, resource, replayResult) = contextResult.Value;
        if (replayResult is not null)
        {
            return replayResult;
        }

        var availabilityAndQuota = await ValidateSlotAndReserveQuotaAsync(
            tenantId,
            reservation,
            resource,
            request.IdempotencyKey,
            ct
        );
        if (!availabilityAndQuota.IsSuccess)
        {
            return Result.Failure<CreateHoldResult>(availabilityAndQuota.Error);
        }

        var (availability, allocationRequest) = availabilityAndQuota.Value;
        return await ExecuteAllocationTransactionAsync(
            tenantId,
            reservation,
            resource,
            availability,
            allocationRequest,
            request.IdempotencyKey,
            ct
        );
    }
}
