using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Commercial;
using Core.Application.Abstractions.Sports;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.Security;
using Core.Domain.Enums;
using Core.Domain.Events;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon;
using Venue.Application.Abstractions;
using Venue.Application.Authorization;
using Venue.Application.Commands;
using Venue.Application.Services;
using Venue.Application.Tests.Authorization;
using Venue.Domain.ConflictEngine;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Services;
using Xunit;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// Verifies capability-aware settlement mode resolution, external settlement reference lifecycle,
/// non-Paid guest financial summary guarantees, snapshot-free reservation transfers, and SportsCore gating.
/// </summary>
public sealed class ReservationCommercialSettlementTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _actorId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();
    private readonly Guid _holdId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _quoteId = Guid.NewGuid();

    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IBookingHoldRepository _holds = Substitute.For<IBookingHoldRepository>();
    private readonly IBookingIdempotencyRecordRepository _idempotency =
        Substitute.For<IBookingIdempotencyRecordRepository>();
    private readonly IBookingStatusHistoryRepository _history =
        Substitute.For<IBookingStatusHistoryRepository>();
    private readonly ICapacityLedgerEntryRepository _ledger =
        Substitute.For<ICapacityLedgerEntryRepository>();
    private readonly IQuotaCounterService _quota = Substitute.For<IQuotaCounterService>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IVenueUnitOfWork _unitOfWork = Substitute.For<IVenueUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public ReservationCommercialSettlementTests()
    {
        _unitOfWork.ConfigureExecuteInTransaction<Result<ConfirmReservationResult>>();
        _unitOfWork.ConfigureExecuteInTransaction<Result<DTOs.ReservationResponse>>();
        _unitOfWork.ConfigureExecuteInTransaction<Result<ReservationLifecycleActionResult>>();

        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(_actorId);
        _currentUser.HasPermission("reservations.confirm").Returns(true);
        _currentUser.HasPermission("reservations.reschedule").Returns(true);
        _clock.UtcNow.Returns(NowUtc);

        _ids.TryDecrypt("enc-res").Returns(_reservationId);
        _ids.TryDecrypt("enc-res-target").Returns(_resourceId);
        _ids.TryDecrypt("enc-quote").Returns(_quoteId);
        _ids.Encrypt(_reservationId).Returns("enc-res");
        _ids.Encrypt(_holdId).Returns("enc-hold");
        _ids.Encrypt(Arg.Is<Guid>(g => g != _reservationId && g != _holdId))
            .Returns(call => call.Arg<Guid>().ToString("N"));
        _ids.EncryptString(Arg.Any<string>()).Returns(call => "enc_" + call.Arg<string>());

        _l[Arg.Any<string>()].Returns(call => call.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(call => call.Arg<string>());
        _l.NotFound(Arg.Any<string>()).Returns("not-found");

        _resources
            .GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(
                new SchedulableResource
                {
                    Id = _resourceId,
                    TenantId = _tenantId,
                    FacilityResourceProfileId = _profileId,
                    Name = "Space Alpha",
                    PublicationStatus = PublicationStatus.Published,
                    Capacity = new CapacityPolicy
                    {
                        AllocationMode = ResourceAllocationMode.SingleUnit,
                    },
                }
            );
        _holds
            .GetActiveByReservationIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(
                new BookingHold
                {
                    Id = _holdId,
                    TenantId = _tenantId,
                    ReservationId = _reservationId,
                    IdempotencyKey = "hold-key",
                    Status = BookingHoldStatus.Active,
                    ExpiresAtUtc = NowUtc.AddMinutes(15),
                }
            );
        _holds.TryConvertAsync(_tenantId, _holdId, NowUtc, Arg.Any<CancellationToken>()).Returns(1);
        _reservations
            .TryTransitionStatusAsync(
                _reservationId,
                ReservationStatus.Held,
                ReservationStatus.Confirmed,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
        _reservations
            .TryBindPriceSnapshotAsync(
                _reservationId,
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(1);
    }

    private Reservation CreateHeldReservation()
    {
        var r = new Reservation
        {
            Id = _reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            ReservationNumber = "RES-COMM-001",
            CustomerContactId = Guid.NewGuid(),
            BookerContactId = Guid.NewGuid(),
            PayerContactId = Guid.NewGuid(),
            RequestedStartUtc = NowUtc.AddDays(2),
            RequestedEndUtc = NowUtc.AddDays(2).AddHours(1),
            Quantity = 1,
        };
        r.TransitionTo(ReservationStatus.Held);
        return r;
    }

    private static ICommercialCapabilityResolver StubCapabilities(
        Guid tenantId,
        bool catalogPricing,
        bool finance,
        bool sportsCore = true
    )
    {
        var resolver = Substitute.For<ICommercialCapabilityResolver>();
        var caps = new CommercialCapabilities(
            tenantId,
            CatalogPricingDeployed: catalogPricing,
            CatalogPricingEnabled: catalogPricing,
            FinanceDeployed: finance,
            FinanceEnabled: finance,
            VenueDeployed: true,
            VenueEnabled: true,
            SportsCoreDeployed: sportsCore,
            SportsCoreEnabled: sportsCore
        );
        resolver.ResolveAsync(tenantId, Arg.Any<CancellationToken>()).Returns(caps);
        resolver
            .ResolveSettlementModeAsync(
                tenantId,
                Arg.Any<CommercialSettlementMode?>(),
                Arg.Any<decimal>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(call =>
            {
                var requested = call.ArgAt<CommercialSettlementMode?>(1);
                var amount = call.ArgAt<decimal>(2);
                if (amount < 0m)
                {
                    return Result.Failure<CommercialSettlementMode>(
                        Error.Validation(ErrorCodes.Range, "Invalid amount")
                    );
                }

                if (requested.HasValue)
                {
                    return caps.SupportsSettlementMode(requested.Value, amount)
                        ? Result.Success(requested.Value)
                        : Error.Validation(
                            ErrorCodes.OperationConflict,
                            "booking.externalSettlementInvalidMode"
                        );
                }

                return Result.Success(caps.GetDefaultSettlementMode(amount));
            });
        return resolver;
    }

    private ConfirmReservationCommandHandler CreateConfirmHandler(
        IPriceSnapshotCaptureService? priceSnapshots,
        ICommercialCapabilityResolver capabilities
    ) =>
        new(
            _reservations,
            _holds,
            _idempotency,
            _history,
            _ledger,
            _quota,
            _ids,
            _unitOfWork,
            _l,
            _currentUser,
            _clock,
            Substitute.For<ILogger<ConfirmReservationCommandHandler>>(),
            _resources,
            VenueOperationalScopeGuardTestDouble.Allow(),
            priceSnapshots,
            slotPolicyValidator: null,
            capabilityResolver: capabilities,
            facilityProfiles: null
        );

    private ConfirmReservationExternalSettlementCommandHandler CreateExternalSettlementHandler(
        VenueOperationalScopeGuard? scope = null
    ) =>
        new(
            _reservations,
            _resources,
            _idempotency,
            _unitOfWork,
            _ids,
            new SecureIdMapper(new ScripeSecureIdCodec(_ids)),
            _l,
            _currentUser,
            _clock,
            scope ?? VenueOperationalScopeGuardTestDouble.Allow(),
            Substitute.For<ILogger<ConfirmReservationExternalSettlementCommandHandler>>(),
            profiles: null
        );

    [Fact]
    public async Task ConfirmReservation_WithoutCatalogPricingOrFinance_DefaultsToFreeNonCommercial_AndConfirmsQuota()
    {
        var reservation = CreateHeldReservation();
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        var handler = CreateConfirmHandler(
            priceSnapshots: null,
            StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );

        var result = await handler.Handle(
            new ConfirmReservationCommand("enc-res", "idem-free-1", null),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                result.IsSuccess ? string.Empty : $"{result.Error.Code}: {result.Error.Message}"
            );
        result.Value.SettlementMode.Should().Be(CommercialSettlementMode.FreeNonCommercial);
        result.Value.ExternalSettlementStatus.Should().Be(ExternalSettlementStatus.NotApplicable);
        reservation.SettlementMode.Should().Be(CommercialSettlementMode.FreeNonCommercial);
        reservation.PriceSnapshotId.Should().BeNull();
        reservation
            .DomainEvents.Should()
            .ContainSingle()
            .Which.Should()
            .BeOfType<ReservationCommercialCommitmentCreatedEvent>();
        await _quota
            .Received(1)
            .ConfirmReservationAsync(_tenantId, Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConfirmReservation_ExternalSettlementWithPendingReference_SetsPendingAndEmitsCommitmentEvent()
    {
        var reservation = CreateHeldReservation();
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        var handler = CreateConfirmHandler(
            priceSnapshots: null,
            StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );

        var result = await handler.Handle(
            new ConfirmReservationCommand(
                "enc-res",
                "idem-ext-pending",
                null,
                CommercialSettlementMode.ExternalSettlement,
                null
            ),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                result.IsSuccess ? string.Empty : $"{result.Error.Code}: {result.Error.Message}"
            );
        result.Value.SettlementMode.Should().Be(CommercialSettlementMode.ExternalSettlement);
        result
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.PendingExternalReference);
        result.Value.ExternalSettlementReference.Should().BeNull();
        reservation
            .ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.PendingExternalReference);
        reservation
            .DomainEvents.Should()
            .ContainSingle()
            .Which.Should()
            .BeOfType<ReservationCommercialCommitmentCreatedEvent>();
    }

    [Fact]
    public async Task ConfirmReservation_ExternalSettlementWithInlineReference_SetsExternallyConfirmedAndEmitsBothEvents()
    {
        var reservation = CreateHeldReservation();
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);
        var handler = CreateConfirmHandler(
            priceSnapshots: null,
            StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );

        var result = await handler.Handle(
            new ConfirmReservationCommand(
                "enc-res",
                "idem-ext-inline",
                null,
                CommercialSettlementMode.ExternalSettlement,
                "  POS-99881  "
            ),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                result.IsSuccess ? string.Empty : $"{result.Error.Code}: {result.Error.Message}"
            );
        result
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.ExternallyConfirmed);
        result.Value.ExternalSettlementReference.Should().Be("POS-99881");
        reservation.ExternalSettlementConfirmedAtUtc.Should().Be(NowUtc);
        reservation.ExternalSettlementConfirmedByActorId.Should().Be(_actorId);
        reservation
            .DomainEvents.Should()
            .Contain(e => e is ReservationCommercialCommitmentCreatedEvent);
        reservation
            .DomainEvents.Should()
            .Contain(e => e is ReservationExternalSettlementConfirmedEvent);
    }

    [Fact]
    public async Task ConfirmReservation_RejectsInvalidCapabilityCombinations()
    {
        var reservation = CreateHeldReservation();
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        // 1. Supplying PriceQuoteId when CatalogPricing is absent fails closed.
        var noCatalogHandler = CreateConfirmHandler(
            priceSnapshots: null,
            StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );
        var r1 = await noCatalogHandler.Handle(
            new ConfirmReservationCommand("enc-res", "idem-1", "enc-quote"),
            CancellationToken.None
        );
        r1.IsSuccess.Should().BeFalse();

        // 2. Requesting ExternalSettlement while NativeFinance is enabled is rejected.
        var snapshots = Substitute.For<IPriceSnapshotCaptureService>();
        var financeEnabledHandler = CreateConfirmHandler(
            snapshots,
            StubCapabilities(_tenantId, catalogPricing: true, finance: true)
        );
        var r2 = await financeEnabledHandler.Handle(
            new ConfirmReservationCommand(
                "enc-res",
                "idem-2",
                "enc-quote",
                CommercialSettlementMode.ExternalSettlement,
                "EXT-1"
            ),
            CancellationToken.None
        );
        r2.IsSuccess.Should().BeFalse();

        // 3. Requesting FreeNonCommercial on a quoted reservation is rejected.
        var r3 = await financeEnabledHandler.Handle(
            new ConfirmReservationCommand(
                "enc-res",
                "idem-3",
                "enc-quote",
                CommercialSettlementMode.FreeNonCommercial
            ),
            CancellationToken.None
        );
        r3.IsSuccess.Should().BeFalse();

        // 4. Requesting FreeNonCommercial without PriceQuoteId when CatalogPricing is enabled fails closed (billing-bypass guard).
        var r4 = await financeEnabledHandler.Handle(
            new ConfirmReservationCommand(
                "enc-res",
                "idem-4",
                null,
                CommercialSettlementMode.FreeNonCommercial
            ),
            CancellationToken.None
        );
        r4.IsSuccess.Should().BeFalse();
        r4.Error.Code.Should().Be(ErrorCodes.Required);
        await _holds
            .DidNotReceive()
            .TryConvertAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<DateTime>(),
                Arg.Any<CancellationToken>()
            );
        await snapshots
            .DidNotReceive()
            .CapturePendingAsync(
                Arg.Any<PriceSnapshotCaptureRequest>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ConfirmExternalSettlement_ConfirmsPendingReservation_ReplaysIdempotently_AndRejectsPayloadConflict()
    {
        var reservation = CreateHeldReservation();
        reservation.TransitionTo(ReservationStatus.Confirmed);
        reservation.EstablishCommercialCommitment(
            CommercialSettlementMode.ExternalSettlement,
            _profileId,
            null,
            null,
            null,
            "SAR",
            0m,
            "idem-init",
            null,
            _actorId,
            NowUtc
        );
        reservation.ClearDomainEvents();
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        BookingIdempotencyRecord? savedRecord = null;
        await _idempotency.AddAsync(
            Arg.Do<BookingIdempotencyRecord>(r => savedRecord = r),
            Arg.Any<CancellationToken>()
        );
        _idempotency
            .GetAsync(
                "ResourceSchedulingBooking.ConfirmExternalSettlement",
                "idem-settle-1",
                Arg.Any<CancellationToken>()
            )
            .Returns(_ => savedRecord);

        var handler = CreateExternalSettlementHandler();
        var cmd = new ConfirmReservationExternalSettlementCommand(
            "enc-res",
            "  SAP-DOC-2026-42 ",
            "Verified receipt",
            "idem-settle-1"
        );

        var first = await handler.Handle(cmd, CancellationToken.None);

        first.IsSuccess.Should().BeTrue();
        first
            .Value.ExternalSettlementStatus.Should()
            .Be(ExternalSettlementStatus.ExternallyConfirmed);
        first.Value.ExternalSettlementReference.Should().Be("SAP-DOC-2026-42");
        reservation.ExternalSettlementReference.Should().Be("SAP-DOC-2026-42");
        reservation.ExternalSettlementConfirmedByActorId.Should().Be(_actorId);
        reservation
            .DomainEvents.Should()
            .ContainSingle()
            .Which.Should()
            .BeOfType<ReservationExternalSettlementConfirmedEvent>();

        // Same key + same reference -> replay without mutating or throwing.
        var replay = await handler.Handle(cmd, CancellationToken.None);
        replay.IsSuccess.Should().BeTrue();
        replay.IsReplay().Should().BeTrue();

        // Same key + different reference -> 409 Conflict.
        var conflict = await handler.Handle(
            cmd with
            {
                ExternalSettlementReference = "SAP-OTHER",
            },
            CancellationToken.None
        );
        conflict.IsSuccess.Should().BeFalse();
        conflict.Error.Code.Should().Be(ErrorCodes.OperationConflict);
    }

    [Fact]
    public async Task ConfirmExternalSettlement_WhenScopeDeniedOrUnauthorized_RefusesFailClosed()
    {
        var reservation = CreateHeldReservation();
        reservation.TransitionTo(ReservationStatus.Confirmed);
        reservation.SettlementMode = CommercialSettlementMode.ExternalSettlement;
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var deniedScopeHandler = CreateExternalSettlementHandler(
            VenueOperationalScopeGuardTestDouble.Deny()
        );
        var scopeResult = await deniedScopeHandler.Handle(
            new ConfirmReservationExternalSettlementCommand("enc-res", "REF-1"),
            CancellationToken.None
        );
        scopeResult.IsSuccess.Should().BeFalse();
        scopeResult.Error.Code.Should().Be(ErrorCodes.NotFound);

        _currentUser.HasPermission("reservations.confirm").Returns(false);
        var forbiddenHandler = CreateExternalSettlementHandler();
        var permResult = await forbiddenHandler.Handle(
            new ConfirmReservationExternalSettlementCommand("enc-res", "REF-1"),
            CancellationToken.None
        );
        permResult.IsSuccess.Should().BeFalse();
        permResult.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GuestFinancialSummaryResolver_NeverMarksUnpaidOrExternalOrUnavailableAsPaid()
    {
        var freeRes = CreateHeldReservation();
        freeRes.SettlementMode = CommercialSettlementMode.FreeNonCommercial;
        var freeSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            _tenantId,
            freeRes,
            financeReader: null,
            capabilityResolver: null
        );
        freeSummary.Should().BeNull();

        var extPending = CreateHeldReservation();
        extPending.SettlementMode = CommercialSettlementMode.ExternalSettlement;
        extPending.ExternalSettlementStatus = ExternalSettlementStatus.PendingExternalReference;
        var extPendingSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            _tenantId,
            extPending,
            financeReader: null,
            capabilityResolver: null
        );
        extPendingSummary.Should().NotBeNull();
        extPendingSummary!.Status.Should().Be("PendingExternalReference");
        extPendingSummary.Status.Should().NotBe("Paid");
        extPendingSummary.CurrencyCode.Should().BeNull();
        extPendingSummary.TotalAmount.Should().BeNull();
        extPendingSummary.PaidAmount.Should().BeNull();
        extPendingSummary.OutstandingAmount.Should().BeNull();

        var extConfirmed = CreateHeldReservation();
        extConfirmed.SettlementMode = CommercialSettlementMode.ExternalSettlement;
        extConfirmed.ExternalSettlementStatus = ExternalSettlementStatus.ExternallyConfirmed;
        extConfirmed.ExternalSettlementReference = "ERP-77";
        var extConfirmedSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            _tenantId,
            extConfirmed,
            financeReader: null,
            capabilityResolver: null
        );
        extConfirmedSummary!.Status.Should().Be("ExternallyConfirmed");
        extConfirmedSummary.InvoiceNumber.Should().Be("ERP-77");
        extConfirmedSummary.CurrencyCode.Should().BeNull();
        extConfirmedSummary.TotalAmount.Should().BeNull();

        var nativeNoFinance = CreateHeldReservation();
        nativeNoFinance.SettlementMode = CommercialSettlementMode.NativeFinance;
        var unavailSummary = await GuestFinancialSummaryResolver.ResolveAsync(
            _tenantId,
            nativeNoFinance,
            financeReader: null,
            capabilityResolver: StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );
        unavailSummary!.Status.Should().Be("Unavailable");
        unavailSummary.Status.Should().NotBe("Paid");
        unavailSummary.CurrencyCode.Should().BeNull();
        unavailSummary.TotalAmount.Should().BeNull();
        unavailSummary.PaidAmount.Should().BeNull();
        unavailSummary.OutstandingAmount.Should().BeNull();
    }

    [Fact]
    public void EstablishCommercialCommitment_PricedWithoutCurrencyOrInvalidCurrency_ThrowsInsteadOfFabricatingSar()
    {
        var reservation = CreateHeldReservation();
        reservation.TransitionTo(ReservationStatus.Confirmed);

        var missingCurrencyAction = () =>
            reservation.EstablishCommercialCommitment(
                CommercialSettlementMode.NativeFinance,
                _profileId,
                null,
                null,
                null,
                currencyCode: null,
                totalAmount: 250m,
                idempotencyKey: "idem-missing-curr",
                inlineExternalReference: null,
                confirmedByActorId: _actorId,
                utcNow: NowUtc
            );
        missingCurrencyAction.Should().Throw<ArgumentException>();

        var invalidCurrencyAction = () =>
            reservation.EstablishCommercialCommitment(
                CommercialSettlementMode.NativeFinance,
                _profileId,
                null,
                null,
                null,
                currencyCode: "US",
                totalAmount: 250m,
                idempotencyKey: "idem-invalid-curr",
                inlineExternalReference: null,
                confirmedByActorId: _actorId,
                utcNow: NowUtc
            );
        invalidCurrencyAction.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task RescheduleReservation_WithoutPriceSnapshotOrCatalogPricing_SucceedsCleanly()
    {
        var reservation = CreateHeldReservation();
        reservation.TransitionTo(ReservationStatus.Confirmed);
        reservation.SettlementMode = CommercialSettlementMode.FreeNonCommercial;
        reservation.PriceSnapshotId = null;
        _reservations
            .GetByIdAsync(_reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var newStart = NowUtc.AddDays(3);
        var newEnd = newStart.AddHours(1);
        var targetInterval = new TimeInterval(newStart, newEnd);
        var availability = Substitute.For<IAvailabilityProjectionResolver>();
        availability
            .ResolveAsync(_resourceId, Arg.Any<TimeInterval>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new AvailabilityProjection(_resourceId, [targetInterval])));
        var transfer = Substitute.For<ICapacityTransferCoordinator>();
        transfer
            .TryTransferAsync(
                _tenantId,
                reservation,
                Arg.Any<SchedulableResource>(),
                Arg.Any<TimeInterval>(),
                Arg.Any<AvailabilityProjection>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new CapacityTransferOutcome(
                        ConflictEvaluation.Allowed(
                            _resourceId,
                            targetInterval,
                            "Capacity available"
                        ),
                        [],
                        []
                    )
                )
            );
        _reservations
            .TryUpdateConfirmedAllocationAsync(
                _reservationId,
                _resourceId,
                reservation.RequestedStartUtc,
                reservation.RequestedEndUtc,
                _resourceId,
                newStart,
                newEnd,
                Arg.Any<CancellationToken>()
            )
            .Returns(1);

        var handler = new RescheduleReservationCommandHandler(
            _reservations,
            _resources,
            _idempotency,
            _history,
            _ledger,
            availability,
            transfer,
            _ids,
            _unitOfWork,
            _l,
            _currentUser,
            Substitute.For<ILogger<RescheduleReservationCommandHandler>>(),
            VenueOperationalScopeGuardTestDouble.Allow(),
            priceSnapshots: null,
            slotPolicyValidator: null,
            capabilityResolver: StubCapabilities(_tenantId, catalogPricing: false, finance: false)
        );

        var result = await handler.Handle(
            new RescheduleReservationCommand(
                "enc-res",
                "enc-res-target",
                newStart,
                newEnd,
                "idem-resched-1",
                (string?)null
            ),
            CancellationToken.None
        );

        result
            .IsSuccess.Should()
            .BeTrue(
                result.IsSuccess ? string.Empty : $"{result.Error.Code}: {result.Error.Message}"
            );
        reservation.RequestedStartUtc.Should().Be(newStart);
    }

    [Fact]
    public async Task VenueSportsContract_GatesBehindSportsCoreEnabled()
    {
        var inner = Substitute.For<ISportsCoreContract>();
        inner
            .GetActiveSportsAsync(Arg.Any<CancellationToken>())
            .Returns(
                Result.Success<IReadOnlyList<SportDto>>([
                    new SportDto(Guid.NewGuid(), "Padel", "بادل", "Padel court", null, null, true),
                ])
            );
        inner
            .IsSportValidAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(true));

        var disabledResolver = StubCapabilities(
            _tenantId,
            catalogPricing: true,
            finance: true,
            sportsCore: false
        );
        var disabledContract = new VenueSportsContract(inner, disabledResolver, _currentUser);

        var sportsWhenDisabled = await disabledContract.GetActiveSportsAsync();
        sportsWhenDisabled.IsSuccess.Should().BeTrue();
        sportsWhenDisabled.Value.Should().BeEmpty();
        (await disabledContract.IsSportValidAsync(Guid.NewGuid())).Value.Should().BeFalse();
        await inner.DidNotReceive().GetActiveSportsAsync(Arg.Any<CancellationToken>());

        var enabledResolver = StubCapabilities(
            _tenantId,
            catalogPricing: true,
            finance: true,
            sportsCore: true
        );
        var enabledContract = new VenueSportsContract(inner, enabledResolver, _currentUser);

        var sportsWhenEnabled = await enabledContract.GetActiveSportsAsync();
        sportsWhenEnabled.IsSuccess.Should().BeTrue();
        sportsWhenEnabled.Value.Should().ContainSingle();
    }
}
