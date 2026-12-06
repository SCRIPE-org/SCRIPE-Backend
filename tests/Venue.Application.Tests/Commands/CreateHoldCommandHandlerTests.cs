using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// CreateHoldCommandHandler (T03/T04) — the centerpiece command. Covers: the authorization
/// re-check (D-21), idempotent replay (D-09/Q8), quota-then-capacity ordering with compensation
/// (D-22/Q2/Q7), the real (not stubbed) ConflictEvaluator's allow/reject outcomes via a mocked
/// ICapacityBucketAllocator boundary, and CAS-exhaustion vs genuine-rejection idempotency-caching
/// asymmetry. ICapacityBucketAllocator and IAvailabilityProjectionResolver are mocked here — their
/// own internal mechanics are covered by CapacityBucketAllocatorTests and the Domain-level
/// ConflictEvaluator tests; this file tests CreateHoldCommandHandler's orchestration around them.
/// </summary>
public sealed class CreateHoldCommandHandlerTests
{
    private const string OperationName = "ResourceSchedulingBooking.CreateHold";

    // VEN-01B: the shared constant, so this stub cannot drift from what the handler actually
    // reserves against. When it did drift, every quota-dependent test here failed at once — which is
    // the intended behaviour, since a silent drift in production means the quota is never enforced.
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;

    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
    private readonly IBookingRequestRepository _bookingRequestRepository =
        Substitute.For<IBookingRequestRepository>();
    private readonly IBookingHoldRepository _bookingHoldRepository =
        Substitute.For<IBookingHoldRepository>();
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepository =
        Substitute.For<IBookingIdempotencyRecordRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepository =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly ICapacityLedgerEntryRepository _ledgerRepository =
        Substitute.For<ICapacityLedgerEntryRepository>();
    private readonly ISchedulableResourceRepository _resourceRepository =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IAvailabilityProjectionResolver _availabilityResolver =
        Substitute.For<IAvailabilityProjectionResolver>();
    private readonly ICapacityBucketAllocator _capacityAllocator =
        Substitute.For<ICapacityBucketAllocator>();
    private readonly IQuotaCounterService _quotaCounterService =
        Substitute.For<IQuotaCounterService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILogger<CreateHoldCommandHandler> _logger = Substitute.For<
        ILogger<CreateHoldCommandHandler>
    >();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly CreateHoldCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private const string IdemKey = "client-idem-key-1";

    public CreateHoldCommandHandlerTests()
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result<CreateHoldResult>>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission("booking-holds.create").Returns(true);

        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null);

        _idEncryption.TryDecrypt("encrypted-reservation-id").Returns(_reservationId);
        _idEncryption.Encrypt(_reservationId).Returns("encrypted-reservation-id");
        _idEncryption.Encrypt(Arg.Is<Guid>(g => g != _reservationId)).Returns("encrypted-hold-id");

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(RequestedReservation());

        // Default: this command wins the VEN-05 guarded transition. Tests that model losing the
        // race override this explicitly.
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                Arg.Any<ReservationStatus>(),
                ReservationStatus.Held,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    Name = "Court 1",
                    IsComposite = false,
                    Capacity = new CapacityPolicy
                    {
                        AllocationMode = ResourceAllocationMode.SingleUnit,
                        MaxConcurrentUsage = 1,
                    },
                }
            );

        _availabilityResolver
            .ResolveAsync(_resourceId, Arg.Any<TimeInterval>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new AvailabilityProjection(
                        _resourceId,
                        new[] { new TimeInterval(Utc(9, 0), Utc(10, 0)) }
                    )
                )
            );

        _quotaCounterService
            .TryReserveSlotAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>())
            .Returns(true);

        _capacityAllocator
            .TryAllocateAsync(
                _tenantId,
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CapacityAllocationOutcome(
                        ConflictEvaluation.Allowed(
                            _resourceId,
                            new TimeInterval(Utc(9, 0), Utc(10, 0)),
                            "free",
                            1,
                            0,
                            1
                        ),
                        new List<ResourceBucketKey> { new(_resourceId, Utc(9, 0)) }
                    )
                )
            );

        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _featureChecker
            .GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);

        _handler = CreateHandler(VenueOperationalScopeGuardTestDouble.Allow());
    }

    private CreateHoldCommandHandler CreateHandler(VenueOperationalScopeGuard scope) =>
        new(
            _reservationRepository,
            _bookingRequestRepository,
            _bookingHoldRepository,
            _idempotencyRepository,
            _historyRepository,
            _ledgerRepository,
            _resourceRepository,
            _availabilityResolver,
            _capacityAllocator,
            _quotaCounterService,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _logger,
            scope,
            _featureChecker
        );

    private static DateTime Utc(int hour, int minute) =>
        new(2026, 1, 1, hour, minute, 0, DateTimeKind.Utc);

    // VEN-05: Status has no public setter, so these walk the lifecycle instead of assigning a state.
    // A reservation starts in Draft (T01), which is exactly what the walk-in fast-path tests want.
    private Reservation DraftReservation() =>
        new()
        {
            Id = _reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            RequestedStartUtc = Utc(9, 0),
            RequestedEndUtc = Utc(10, 0),
            Quantity = 1,
            ReservationNumber = "RES-20260101-ABC123",
        };

    private Reservation RequestedReservation()
    {
        var reservation = DraftReservation();
        reservation.TransitionTo(ReservationStatus.Requested); // T02
        return reservation;
    }

    private static CreateHoldCommand Command() => new("encrypted-reservation-id", IdemKey);

    [Fact]
    public async Task Handle_ShouldFailClosed_WhenEffectiveTenantIdIsNull()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
    }

    /// <summary>D-21 A1-A3: revoked permission fails closed, nothing is written, no capacity/quota touched.</summary>
    [Fact]
    public async Task Handle_ShouldReturnForbidden_AndWriteNothing_WhenPermissionIsMissing()
    {
        _currentUser.HasPermission("booking-holds.create").Returns(false);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _capacityAllocator
            .DidNotReceive()
            .TryAllocateAsync(
                Arg.Any<Guid>(),
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            );
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
    }

    /// <summary>D-09/Q8: a duplicate idempotency key returns the original result and re-executes nothing.</summary>
    [Fact]
    public async Task Handle_ShouldReturnCachedResult_WithoutReEvaluatingOrReReserving_WhenIdempotencyKeyAlreadyUsed()
    {
        var heldReservation = RequestedReservation();
        heldReservation.TransitionTo(ReservationStatus.Held);
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(heldReservation);

        var expiry = DateTime.UtcNow.AddMinutes(15);
        var cached = Result.Success(
            new CreateHoldResult("encrypted-reservation-id", "encrypted-hold-id", expiry)
        );
        var record = BookingIdempotencyRecordMapper.ToRecord(
            _tenantId,
            OperationName,
            IdemKey,
            cached
        );
        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns(record);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ReservationId.Should().Be("encrypted-reservation-id");
        result.Value.BookingHoldId.Should().Be("encrypted-hold-id");
        await _reservationRepository
            .Received(1)
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _capacityAllocator
            .DidNotReceive()
            .TryAllocateAsync(
                Arg.Any<Guid>(),
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            );
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldNotReadCachedReceipt_WhenCurrentOperationalScopeWasRevoked()
    {
        var cached = BookingIdempotencyRecordMapper.ToRecord(
            _tenantId,
            OperationName,
            IdemKey,
            Result.Success(
                new CreateHoldResult(
                    "encrypted-reservation-id",
                    "encrypted-hold-id",
                    DateTime.UtcNow.AddMinutes(10)
                )
            )
        );
        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns(cached);
        var handler = CreateHandler(VenueOperationalScopeGuardTestDouble.Deny());

        var result = await handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _idempotencyRepository
            .DidNotReceive()
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenReservationDoesNotExist()
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnConflict_WhenReservationIsNotEligibleForHold()
    {
        var reservation = RequestedReservation();
        reservation.TransitionTo(ReservationStatus.Held); // T03 — already holding capacity
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnNotFound_WhenResourceDoesNotExist()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns((SchedulableResource?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Handle_ShouldReturnValidationError_WhenResourceIsComposite()
    {
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    IsComposite = true,
                    Capacity = null,
                }
            );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ValidationFailed);
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldPropagateError_WhenAvailabilityResolutionFails()
    {
        var availabilityError = Error.Validation(ErrorCodes.InvalidTimezone, "bad timezone");
        _availabilityResolver
            .ResolveAsync(_resourceId, Arg.Any<TimeInterval>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<AvailabilityProjection>(availabilityError));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Should().Be(availabilityError);
        await _quotaCounterService
            .DidNotReceive()
            .TryReserveSlotAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Q7: no quota slot available → typed quota-exceeded error, capacity never attempted.</summary>
    [Fact]
    public async Task Handle_ShouldReturnQuotaExceeded_AndNeverAttemptCapacity_WhenQuotaReservationFails()
    {
        _quotaCounterService
            .TryReserveSlotAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.QuotaExceeded);
        await _capacityAllocator
            .DidNotReceive()
            .TryAllocateAsync(
                Arg.Any<Guid>(),
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            );
        // Nothing was reserved, so nothing is released.
        await _quotaCounterService
            .DidNotReceive()
            .ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
        // A deterministic business rejection IS cached under the idempotency key.
        await _idempotencyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingIdempotencyRecord>(r => !r.IsSuccess),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>A genuine ConflictEvaluator rejection releases the already-reserved quota slot and rolls back — nothing partially commits.</summary>
    [Fact]
    public async Task Handle_ShouldReleaseQuota_RollBack_AndCacheRejection_WhenCapacityEvaluationIsRejected()
    {
        var rejection = ConflictEvaluation.Rejected(
            _resourceId,
            new TimeInterval(Utc(9, 0), Utc(10, 0)),
            ConflictReasonCode.ExclusiveOverlap,
            "already booked"
        );
        _capacityAllocator
            .TryAllocateAsync(
                _tenantId,
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CapacityAllocationOutcome(rejection, Array.Empty<ResourceBucketKey>())
                )
            );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
        await _idempotencyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingIdempotencyRecord>(r => !r.IsSuccess),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>CAS retry exhaustion (conflict.row-version) is transient and retry-safe — released and rolled back, but explicitly NOT cached under the idempotency key.</summary>
    [Fact]
    public async Task Handle_ShouldReleaseQuota_RollBack_AndNotCacheIdempotency_WhenCapacityAllocationIsRetryExhausted()
    {
        var casError = Error.Conflict(ErrorCodes.ConcurrencyConflict, "retry exhausted");
        _capacityAllocator
            .TryAllocateAsync(
                _tenantId,
                Arg.Any<ResourceGraph>(),
                Arg.Any<IReadOnlyList<CapacityPolicy>>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<AllocationRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Failure<CapacityAllocationOutcome>(casError));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
        // The one deliberate asymmetry: this outcome is never persisted to the idempotency store.
        await _idempotencyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingIdempotencyRecord>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Q2: capacity and quota both succeed atomically; hold/ledger/history/status all commit together.</summary>
    [Fact]
    public async Task Handle_ShouldReserveCapacityAndQuota_AndCommitEverythingTogether_WhenAllowed()
    {
        BookingHold? capturedHold = null;
        await _bookingHoldRepository.AddAsync(
            Arg.Do<BookingHold>(h => capturedHold = h),
            Arg.Any<CancellationToken>()
        );
        CapacityLedgerEntry? capturedLedger = null;
        await _ledgerRepository.AddAsync(
            Arg.Do<CapacityLedgerEntry>(e => capturedLedger = e),
            Arg.Any<CancellationToken>()
        );
        BookingStatusHistory? capturedHistory = null;
        await _historyRepository.AddAsync(
            Arg.Do<BookingStatusHistory>(h => capturedHistory = h),
            Arg.Any<CancellationToken>()
        );

        var reservation = RequestedReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        var bookingRequestId = Guid.NewGuid();
        _bookingRequestRepository
            .GetByReservationIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(
                new BookingRequest
                {
                    Id = bookingRequestId,
                    TenantId = _tenantId,
                    ReservationId = _reservationId,
                }
            );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.ReservationId.Should().Be("encrypted-reservation-id");
        result.Value.BookingHoldId.Should().Be("encrypted-hold-id");

        await _quotaCounterService
            .Received(1)
            .TryReserveSlotAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .ReleaseReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _quotaCounterService
            .DidNotReceive()
            .ConfirmReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );

        capturedHold.Should().NotBeNull();
        capturedHold!.ReservationId.Should().Be(_reservationId);
        capturedHold.BookingRequestId.Should().Be(bookingRequestId);
        capturedHold.Status.Should().Be(BookingHoldStatus.Active);
        capturedHold.IdempotencyKey.Should().Be(IdemKey);

        capturedLedger.Should().NotBeNull();
        capturedLedger!.ReservationId.Should().Be(_reservationId);
        capturedLedger.BookingHoldId.Should().Be(capturedHold.Id);
        capturedLedger.Reason.Should().Be(CapacityLedgerEntryReason.HoldCreated);

        capturedHistory.Should().NotBeNull();
        capturedHistory!.FromStatus.Should().Be(ReservationStatus.Requested);
        capturedHistory.ToStatus.Should().Be(ReservationStatus.Held);
        capturedHistory.TransitionCode.Should().Be("T03");

        reservation.Status.Should().Be(ReservationStatus.Held);

        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _idempotencyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingIdempotencyRecord>(r => r.IsSuccess),
                Arg.Any<CancellationToken>()
            );
    }

    /// <summary>T04 walk-in fast path: Draft → Held directly, no BookingRequest exists, so BookingHold.BookingRequestId is null.</summary>
    [Fact]
    public async Task Handle_ShouldUseT04_AndLeaveBookingRequestIdNull_WhenReservationWasDraft()
    {
        var reservation = DraftReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        BookingHold? capturedHold = null;
        await _bookingHoldRepository.AddAsync(
            Arg.Do<BookingHold>(h => capturedHold = h),
            Arg.Any<CancellationToken>()
        );
        BookingStatusHistory? capturedHistory = null;
        await _historyRepository.AddAsync(
            Arg.Do<BookingStatusHistory>(h => capturedHistory = h),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        capturedHold!.BookingRequestId.Should().BeNull();
        capturedHistory!.TransitionCode.Should().Be("T04");
        capturedHistory.FromStatus.Should().Be(ReservationStatus.Draft);
        await _bookingRequestRepository
            .DidNotReceive()
            .GetByReservationIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldRollBackAndReleaseQuota_WhenAnUnexpectedExceptionIsThrownDuringWrites()
    {
        _bookingHoldRepository
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("simulated failure"));

        Func<Task> act = () => _handler.Handle(Command(), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    // ── VEN-05 regression suite ────────────────────────────────────────────
    //
    // The defect: eligibility was checked by reading `reservation.Status` in memory, and the new
    // status was later applied as a plain assignment. Nothing interlocked the two. Two concurrent
    // CreateHoldCommands for the same reservation therefore both observed `Requested`, both passed
    // the check, and both wrote `Held` — two active holds against one reservation, each with its
    // own capacity allocation and its own quota slot.
    //
    // The fix makes the transition itself the linearization point: an UPDATE whose WHERE clause
    // still names the expected `from` status, so exactly one concurrent command can affect a row.

    /// <summary>
    /// The losing side of that race: the guarded transition affects zero rows because a concurrent
    /// command already moved the reservation out of `Requested`. Nothing may be written, the
    /// capacity transaction must roll back, and the quota slot must go back to the pool.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldRollBackAndReleaseQuota_WhenAConcurrentCommandWinsTheStatusTransition()
    {
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Requested,
                ReservationStatus.Held,
                Arg.Any<CancellationToken>()
            )
            .Returns(0); // lost the race

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse("the reservation was already taken by a concurrent hold");
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);

        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ReleaseReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());

        // The transition is attempted before any of the write-side state is built up, so a lost
        // race discards nothing and cannot leave a half-formed hold behind.
        await _bookingHoldRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingHold>(), Arg.Any<CancellationToken>());
        await _ledgerRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<CapacityLedgerEntry>(), Arg.Any<CancellationToken>());
        await _historyRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<BookingStatusHistory>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The winning side, and the test that keeps this suite honest: the handler must reach `Held`
    /// through the guarded transition, not through a bare assignment. Without this assertion the
    /// defect could be reintroduced while every other test still passed.
    /// </summary>
    [Fact]
    public async Task Handle_ShouldReachHeldThroughTheGuardedTransition_FromRequested()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _reservationRepository
            .Received(1)
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Requested,
                ReservationStatus.Held,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    /// <summary>T04's walk-in fast path guards the transition it actually makes — Draft, not Requested.</summary>
    [Fact]
    public async Task Handle_ShouldGuardTheDraftTransition_OnTheWalkInFastPath()
    {
        var draft = DraftReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(draft);
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Held,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _reservationRepository
            .Received(1)
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Draft,
                ReservationStatus.Held,
                Arg.Any<CancellationToken>()
            );
        // A Draft reservation must never be guarded against Requested — that would let a walk-in
        // hold overwrite a reservation someone else had already moved to Requested.
        await _reservationRepository
            .DidNotReceive()
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Requested,
                Arg.Any<ReservationStatus>(),
                Arg.Any<CancellationToken>()
            );
    }
}
