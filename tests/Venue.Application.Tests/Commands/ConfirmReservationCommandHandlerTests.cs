using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Events;
using Microsoft.Extensions.Logging;
using NSubstitute.ExceptionExtensions;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// VEN-11A.3. <c>ConfirmReservationCommandHandler</c> (T06) — the orchestration around the two CAS
/// primitives, the quota call, and the idempotency record.
///
/// The ordering under test is the substance. Confirm spans three stores that cannot share a
/// transaction: the RSB context, Entitlements' own context, and the idempotency record. The hold CAS
/// is the linearization point (D-24), the RSB transaction is the atomic unit, and the quota
/// confirmation is a compensating action AFTER commit — deliberately, because unlike a reserve there
/// is no inverse for a confirm, so a failure there must leave the booking standing and be recorded
/// for reconciliation rather than unwound.
/// </summary>
public sealed class ConfirmReservationCommandHandlerTests
{
    private const string OperationName = "ResourceSchedulingBooking.ConfirmReservation";
    private const string ConfirmPermission = "reservations.confirm";
    private const string QuotaResourceType = QuotaResourceTypes.Reservation;
    private const string IdemKey = "client-confirm-key-1";
    private static readonly DateTime NowUtc = new(2026, 9, 11, 10, 0, 0, DateTimeKind.Utc);

    private readonly IReservationRepository _reservationRepository =
        Substitute.For<IReservationRepository>();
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
    private readonly IQuotaCounterService _quotaCounterService =
        Substitute.For<IQuotaCounterService>();
    private readonly IPriceSnapshotCaptureService _priceSnapshots =
        Substitute.For<IPriceSnapshotCaptureService>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<ConfirmReservationCommandHandler> _logger = Substitute.For<
        ILogger<ConfirmReservationCommandHandler>
    >();
    private readonly ConfirmReservationCommandHandler _handler;

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _holdId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public ConfirmReservationCommandHandlerTests()
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result<ConfirmReservationResult>>();
        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission(ConfirmPermission).Returns(true);
        _clock.UtcNow.Returns(NowUtc);

        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null);

        _idEncryption.TryDecrypt("encrypted-reservation-id").Returns(_reservationId);
        _idEncryption.TryDecrypt("encrypted-quote-id").Returns(Guid.NewGuid());
        _idEncryption.Encrypt(_reservationId).Returns("encrypted-reservation-id");
        _idEncryption.Encrypt(_holdId).Returns("encrypted-hold-id");

        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(_ => HeldReservation());
        _resourceRepository
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    FacilityResourceProfileId = Guid.NewGuid(),
                    Name = "Court 1",
                }
            );

        _bookingHoldRepository
            .GetActiveByReservationIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(ActiveHold());

        // Default: this command wins both CAS races. Tests modelling a loss override explicitly.
        _bookingHoldRepository
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>())
            .Returns(1);
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _priceSnapshots
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PriceSnapshotCaptureResult(Guid.NewGuid(), WasIdempotentReplay: false));
        _priceSnapshots
            .MarkBoundAsync(
                _tenantId,
                Arg.Any<Guid>(),
                _reservationId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Success());
        _reservationRepository
            .TryBindPriceSnapshotAsync(
                _reservationId,
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        _l[Arg.Any<string>()].Returns("localized message");
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns("localized message");

        _handler = CreateHandler(VenueOperationalScopeGuardTestDouble.Allow());
    }

    private ConfirmReservationCommandHandler CreateHandler(VenueOperationalScopeGuard scope) =>
        new(
            _reservationRepository,
            _bookingHoldRepository,
            _idempotencyRepository,
            _historyRepository,
            _ledgerRepository,
            _quotaCounterService,
            _idEncryption,
            _unitOfWork,
            _l,
            _currentUser,
            _clock,
            _logger,
            _resourceRepository,
            scope,
            _priceSnapshots
        );

    private Reservation HeldReservation(
        ReservationStatus status = ReservationStatus.Held,
        Guid? id = null,
        Guid? tenantId = null
    )
    {
        var reservation = new Reservation
        {
            Id = id ?? _reservationId,
            TenantId = tenantId ?? _tenantId,
            ResourceId = _resourceId,
            ReservationNumber = "RES-20260301-ABC123",
            PayerContactId = Guid.NewGuid(),
            RequestedStartUtc = NowUtc.AddDays(1),
            RequestedEndUtc = NowUtc.AddDays(1).AddHours(1),
            Quantity = 1,
        };

        // VEN-05: walk the lifecycle; Status has no public setter.
        foreach (
            var step in status switch
            {
                ReservationStatus.Draft => Array.Empty<ReservationStatus>(),
                ReservationStatus.Requested => [ReservationStatus.Requested],
                ReservationStatus.Held => [ReservationStatus.Held],
                ReservationStatus.Confirmed =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.Confirmed,
                ],
                ReservationStatus.Expired => [ReservationStatus.Held, ReservationStatus.Expired],
                ReservationStatus.Cancelled => [ReservationStatus.Cancelled],
                ReservationStatus.PendingApproval =>
                [
                    ReservationStatus.Held,
                    ReservationStatus.PendingApproval,
                ],
                _ => throw new ArgumentOutOfRangeException(nameof(status)),
            }
        )
        {
            reservation.TransitionTo(step);
        }

        return reservation;
    }

    private BookingHold ActiveHold() =>
        new()
        {
            Id = _holdId,
            TenantId = _tenantId,
            ReservationId = _reservationId,
            IdempotencyKey = "hold-key",
            Status = BookingHoldStatus.Active,
            ExpiresAtUtc = NowUtc.AddMinutes(10),
        };

    private static ConfirmReservationCommand Command() =>
        new("encrypted-reservation-id", IdemKey, "encrypted-quote-id");

    // ─────────────────────── happy path ───────────────────────

    [Fact]
    public async Task Handle_ConfirmsTheReservation_AndConvertsTheHold()
    {
        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _bookingHoldRepository
            .Received(1)
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>());
        await _reservationRepository
            .Received(1)
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).CommitTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WithPriceQuote_CapturesAndBindsSnapshotBeforeLifecycleTransition()
    {
        var snapshotId = Guid.NewGuid();
        var reservation = HeldReservation();
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        _priceSnapshots
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new PriceSnapshotCaptureResult(
                    snapshotId,
                    WasIdempotentReplay: false,
                    CurrencyCode: "EGP",
                    GrandTotal: 450m
                )
            );
        _reservationRepository
            .TryBindPriceSnapshotAsync(_reservationId, snapshotId, Arg.Any<CancellationToken>())
            .Returns(1);

        var result = await _handler.Handle(
            new ConfirmReservationCommand(
                "encrypted-reservation-id",
                IdemKey,
                "encrypted-quote-id"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await _reservationRepository
            .Received(1)
            .TryBindPriceSnapshotAsync(_reservationId, snapshotId, Arg.Any<CancellationToken>());
        await _priceSnapshots
            .Received(1)
            .MarkBoundAsync(
                _tenantId,
                snapshotId,
                _reservationId,
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        reservation
            .DomainEvents.Should()
            .Contain(e => e is ReservationCommercialSnapshotBoundEvent);
        var commitment = reservation
            .DomainEvents.OfType<ReservationCommercialCommitmentCreatedEvent>()
            .Should()
            .ContainSingle()
            .Subject;
        commitment.CurrencyCode.Should().Be("EGP");
        commitment.TotalAmount.Should().Be(450m);
    }

    [Fact]
    public async Task Handle_RequiresAServerPriceQuoteBeforeItConvertsTheHold()
    {
        var result = await _handler.Handle(
            new ConfirmReservationCommand("encrypted-reservation-id", IdemKey, ""),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _priceSnapshots
            .DidNotReceive()
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ConvertsTheHold_BeforeTransitioningTheReservation()
    {
        // D-24: the hold's CAS is the linearization point. Doing it first means a caller that loses
        // the race has written nothing at all — and, critically, it closes the window in which the
        // expiry job could still see an Active hold for a reservation that is already Confirmed.
        await _handler.Handle(Command(), CancellationToken.None);

        Received.InOrder(() =>
        {
            _bookingHoldRepository.TryConvertAsync(
                _tenantId,
                _holdId,
                NowUtc,
                Arg.Any<CancellationToken>()
            );
            _reservationRepository.TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                Arg.Any<CancellationToken>()
            );
        });
    }

    [Fact]
    public async Task Handle_WritesT06History()
    {
        BookingStatusHistory? captured = null;
        await _historyRepository.AddAsync(
            Arg.Do<BookingStatusHistory>(h => captured = h),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(Command(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.TransitionCode.Should().Be("T06");
        captured.FromStatus.Should().Be(ReservationStatus.Held);
        captured.ToStatus.Should().Be(ReservationStatus.Confirmed);
        captured.ReservationId.Should().Be(_reservationId);
        captured.ActorId.Should().Be(_currentUser.Id);
    }

    [Fact]
    public async Task Handle_WritesAHoldConvertedLedgerEntry_WithZeroDelta()
    {
        // Confirmation does not move capacity — the allocation made at hold time simply stops being
        // hold-backed and becomes confirmation-backed. The entry records WHY the hold went inactive
        // without a release, which is exactly the question an auditor reading the ledger would ask.
        CapacityLedgerEntry? captured = null;
        await _ledgerRepository.AddAsync(
            Arg.Do<CapacityLedgerEntry>(e => captured = e),
            Arg.Any<CancellationToken>()
        );

        await _handler.Handle(Command(), CancellationToken.None);

        captured.Should().NotBeNull();
        captured!.Reason.Should().Be(CapacityLedgerEntryReason.HoldConverted);
        captured
            .DeltaQuantity.Should()
            .Be(0, "confirmation transfers an allocation, it does not change one");
        captured.BookingHoldId.Should().Be(_holdId);
        captured.ReservationId.Should().Be(_reservationId);
    }

    // ─────────────────────── lifecycle guard ───────────────────────

    [Theory]
    [InlineData(ReservationStatus.Draft)]
    [InlineData(ReservationStatus.Requested)]
    [InlineData(ReservationStatus.Confirmed)]
    [InlineData(ReservationStatus.Expired)]
    [InlineData(ReservationStatus.Cancelled)]
    public async Task Handle_RefusesAnythingOtherThanHeld(ReservationStatus status)
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(_ => HeldReservation(status));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RefusesPendingApproval_EvenThoughTheMatrixAllowsItToConfirm()
    {
        // The lifecycle permits PendingApproval → Confirmed (T05's approval path). This command is
        // T06 and owns only Held → Confirmed; approving an override is a different command with a
        // different permission, and conflating them would let this endpoint bypass approval.
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(_ => HeldReservation(ReservationStatus.PendingApproval));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Handle_DoubleConfirm_IsRefused_WhenTheSecondCallCarriesADifferentKey()
    {
        // An already-Confirmed reservation under a fresh idempotency key is a genuine double
        // confirm, not a replay: it must be refused by the guard rather than absorbed silently.
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(_ => HeldReservation(ReservationStatus.Confirmed));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _quotaCounterService
            .DidNotReceive()
            .ConfirmReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────────── the hold must exist and be live ───────────────────────

    [Fact]
    public async Task Handle_RefusesWhenNoActiveHoldExists()
    {
        // A Held reservation with no live hold means the allocation is already gone (expired between
        // the read and now). Confirming would produce a booking backed by no capacity.
        _bookingHoldRepository
            .GetActiveByReservationIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns((BookingHold?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task Handle_UsesServerTimeInTheHoldConversionGuard()
    {
        await _handler.Handle(Command(), CancellationToken.None);

        await _bookingHoldRepository
            .Received(1)
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RollsBack_WhenTheHoldConversionLosesTheRace()
    {
        _bookingHoldRepository
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>())
            .Returns(0);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().CommitTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .ConfirmReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_RollsBack_WhenTheReservationTransitionLosesTheRace()
    {
        _reservationRepository
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                Arg.Any<CancellationToken>()
            )
            .Returns(0);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .DidNotReceive()
            .ConfirmReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────────── quota ───────────────────────

    [Fact]
    public async Task Handle_ConfirmsQuota_AfterTheTransactionCommits()
    {
        // Reserved── / Used++ (VEN-01A). After commit, never before: the quota confirm has no
        // inverse, so performing it first would strand Used on a rolled-back booking.
        await _handler.Handle(Command(), CancellationToken.None);

        Received.InOrder(() =>
        {
            _unitOfWork.CommitTransactionAsync(Arg.Any<CancellationToken>());
            _quotaCounterService.ConfirmReservationAsync(
                _tenantId,
                QuotaResourceType,
                Arg.Any<CancellationToken>()
            );
        });
    }

    [Fact]
    public async Task Handle_KeepsTheConfirmation_WhenQuotaConfirmationFails()
    {
        // The deliberate asymmetry. The booking is committed and the customer has been told it is
        // confirmed; a counter that is now one slot out of step must not undo that. It is logged for
        // reconciliation (VEN-11B) instead.
        _quotaCounterService
            .ConfirmReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("counter store unavailable"));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result
            .IsSuccess.Should()
            .BeTrue("a quota bookkeeping failure must not unmake a committed booking");
        await _unitOfWork.DidNotReceive().RollbackTransactionAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_LogsReconciliationRequirement_WhenQuotaConfirmationFails()
    {
        _quotaCounterService
            .ConfirmReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("counter store unavailable"));

        await _handler.Handle(Command(), CancellationToken.None);

        _logger
            .ReceivedWithAnyArgs(1)
            .Log<object>(LogLevel.Error, default, default!, default, default!);
    }

    // ─────────────────────── idempotency ───────────────────────

    [Fact]
    public async Task Handle_ReplaysTheCachedResult_WithoutReconfirming()
    {
        var cached = BookingIdempotencyRecordMapper.ToRecord(
            _tenantId,
            OperationName,
            IdemKey,
            Result.Success(
                new ConfirmReservationResult("encrypted-reservation-id", "encrypted-hold-id")
            )
        );
        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns(cached);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await _quotaCounterService
            .DidNotReceive()
            .ConfirmReservationAsync(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
        await _resourceRepository
            .Received(1)
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DeniesCachedReplay_WhenCurrentOperationalScopeWasRevoked()
    {
        var cached = BookingIdempotencyRecordMapper.ToRecord(
            _tenantId,
            OperationName,
            IdemKey,
            Result.Success(
                new ConfirmReservationResult("encrypted-reservation-id", "encrypted-hold-id")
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
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_DoesNotReadCachedReceipt_ForReservationOutsideCurrentTenant()
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(HeldReservation(tenantId: Guid.NewGuid()));

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
        await _idempotencyRepository
            .DidNotReceive()
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConflictsCachedReplay_WhenKeyIsReusedForAnotherReservation()
    {
        var otherReservationId = Guid.NewGuid();
        _idEncryption.TryDecrypt("other-encrypted-reservation-id").Returns(otherReservationId);
        _reservationRepository
            .GetByIdAsync(otherReservationId, Arg.Any<CancellationToken>())
            .Returns(HeldReservation(id: otherReservationId));
        var cached = BookingIdempotencyRecordMapper.ToRecord(
            _tenantId,
            OperationName,
            IdemKey,
            Result.Success(
                new ConfirmReservationResult("encrypted-reservation-id", "encrypted-hold-id")
            )
        );
        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns(cached);

        var result = await _handler.Handle(
            new ConfirmReservationCommand(
                "other-encrypted-reservation-id",
                IdemKey,
                "encrypted-quote-id"
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ConflictsCachedReplay_WhenSameReservationKeyUsesAnotherPriceQuote()
    {
        BookingIdempotencyRecord? persistedReceipt = null;
        await _idempotencyRepository.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => persistedReceipt = record),
            Arg.Any<CancellationToken>()
        );

        var first = await _handler.Handle(Command(), CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        persistedReceipt.Should().NotBeNull();

        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns(_ => persistedReceipt);
        _idEncryption.TryDecrypt("different-encrypted-quote-id").Returns(Guid.NewGuid());

        var replay = await _handler.Handle(
            new ConfirmReservationCommand(
                "encrypted-reservation-id",
                IdemKey,
                "different-encrypted-quote-id"
            ),
            CancellationToken.None
        );

        replay.IsSuccess.Should().BeFalse();
        replay.Error.Code.Should().Be(ErrorCodes.OperationConflict);
        await _bookingHoldRepository
            .Received(1)
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ConfirmReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReplaysWinnerAfterLosingHoldCompareAndSwap()
    {
        BookingIdempotencyRecord? persistedReceipt = null;
        await _idempotencyRepository.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(record => persistedReceipt = record),
            Arg.Any<CancellationToken>()
        );

        var first = await _handler.Handle(Command(), CancellationToken.None);
        first.IsSuccess.Should().BeTrue();
        persistedReceipt.Should().NotBeNull();

        _bookingHoldRepository
            .TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>())
            .Returns(0);
        _idempotencyRepository
            .GetAsync(OperationName, IdemKey, Arg.Any<CancellationToken>())
            .Returns((BookingIdempotencyRecord?)null, persistedReceipt);

        var replay = await _handler.Handle(Command(), CancellationToken.None);

        replay.IsSuccess.Should().BeTrue();
        replay.Value.Should().BeEquivalentTo(first.Value);
        await _unitOfWork.Received(1).RollbackTransactionAsync(Arg.Any<CancellationToken>());
        await _quotaCounterService
            .Received(1)
            .ConfirmReservationAsync(_tenantId, QuotaResourceType, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PersistsAnIdempotencyRecord_OnSuccess()
    {
        await _handler.Handle(Command(), CancellationToken.None);

        await _idempotencyRepository
            .Received(1)
            .AddAsync(
                Arg.Is<BookingIdempotencyRecord>(r =>
                    r.OperationName == OperationName && r.Key == IdemKey && r.IsSuccess
                ),
                Arg.Any<CancellationToken>()
            );
    }

    // ─────────────────────── authorization ───────────────────────

    [Fact]
    public async Task Handle_FailsClosed_WhenTenantContextIsMissing()
    {
        _currentUser.EffectiveTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
    }

    [Fact]
    public async Task Handle_RequiresTheConfirmPermission()
    {
        // D-21: re-resolved at execution from trusted server context, never from a cached claim.
        _currentUser.HasPermission(ConfirmPermission).Returns(false);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
        await _bookingHoldRepository
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_ReturnsNotFound_ForAnUnknownReservation()
    {
        _reservationRepository
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns((Reservation?)null);

        var result = await _handler.Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
