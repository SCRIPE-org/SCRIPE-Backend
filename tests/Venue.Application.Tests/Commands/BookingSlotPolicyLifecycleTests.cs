using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Venue.Application.Abstractions;
using Venue.Application.Commands;
using Venue.Application.Queries;
using Venue.Application.Services;
using Venue.Domain.Availability;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Commands;

/// <summary>
/// Authoritative end-to-end enforcement of resource BookingSlotPolicy across all lifecycle entry points:
/// Draft creation (T01), Hold (T03/T04), Confirm (T06), Availability Search, Reschedule (T14), and Change Resource (T15).
/// </summary>
public sealed class BookingSlotPolicyLifecycleTests
{
    private readonly IReservationRepository _reservationRepo = Substitute.For<IReservationRepository>();
    private readonly ISchedulableResourceRepository _resourceRepo = Substitute.For<ISchedulableResourceRepository>();
    private readonly IBookingStatusHistoryRepository _historyRepo = Substitute.For<IBookingStatusHistoryRepository>();
    private readonly IPartyReader _partyReader = Substitute.For<IPartyReader>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IResourceSchedulingBookingUnitOfWork _uow = Substitute.For<IResourceSchedulingBookingUnitOfWork>();
    private readonly ILocalizer _l = Substitute.For<ILocalizer>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IAvailabilityCalendarRepository _calendars = Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IFacilityResourceProfileRepository _profiles = Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IBookingHoldRepository _holdRepo = Substitute.For<IBookingHoldRepository>();
    private readonly IBookingIdempotencyRecordRepository _idempotencyRepo = Substitute.For<IBookingIdempotencyRecordRepository>();
    private readonly ICapacityLedgerEntryRepository _ledgerRepo = Substitute.For<ICapacityLedgerEntryRepository>();
    private readonly IAvailabilityProjectionResolver _availabilityProjectionResolver = Substitute.For<IAvailabilityProjectionResolver>();
    private readonly IAvailabilityDecisionResolver _availabilityDecisionResolver = Substitute.For<IAvailabilityDecisionResolver>();
    private readonly ICapacityBucketAllocator _capacityAllocator = Substitute.For<ICapacityBucketAllocator>();
    private readonly IQuotaCounterService _quotaCounter = Substitute.For<IQuotaCounterService>();
    private readonly IPriceSnapshotCaptureService _priceSnapshots = Substitute.For<IPriceSnapshotCaptureService>();
    private readonly ICapacityTransferCoordinator _transfer = Substitute.For<ICapacityTransferCoordinator>();

    private readonly BookingSlotPolicyValidator _slotValidator;
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();
    private readonly Guid _partyId = Guid.NewGuid();

    private readonly SchedulableResource _resource60;

    public BookingSlotPolicyLifecycleTests()
    {
        _l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());

        _currentUser.EffectiveTenantId.Returns(_tenantId);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.HasPermission(Arg.Any<string>()).Returns(true);

        _ids.TryDecrypt("res-60").Returns(_resourceId);
        _ids.TryDecrypt("party-1").Returns(_partyId);
        _ids.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");

        _partyReader.GetByIdAsync(_tenantId, _partyId, Arg.Any<CancellationToken>())
            .Returns(Result.Success(new PartySummary(_partyId, _tenantId, "Ahmed Customer")));

        _features.GetLimitAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(-1);

        _resource60 = new SchedulableResource
        {
            Id = _resourceId,
            TenantId = _tenantId,
            Name = "Padel Court 1",
            PublicationStatus = PublicationStatus.Published,
            Capacity = new CapacityPolicy
            {
                MaxConcurrentUsage = 1,
                OverbookingAllowed = false,
            },
            SlotPolicy = new BookingSlotPolicy
            {
                SlotDurationMinutes = 60,
                StartIncrementMinutes = 60,
                TimeZoneId = "UTC",
                AllowMultiSlot = false,
            },
        };

        _resourceRepo.GetByIdAsync(_resourceId, Arg.Any<CancellationToken>())
            .Returns(_resource60);

        _slotValidator = new BookingSlotPolicyValidator(_calendars, _l, _profiles);
    }

    private static void SetStatus(Reservation res, ReservationStatus status)
    {
        typeof(Reservation).GetProperty(nameof(Reservation.Status))!
            .SetValue(res, status);
    }

    [Fact]
    public async Task CreateBookingDraft_WhenIntervalIsAligned_Succeeds()
    {
        var handler = new CreateBookingDraftCommandHandler(
            _reservationRepo, _resourceRepo, _historyRepo, _partyReader,
            _ids, _uow, _l, _currentUser, VenueOperationalScopeGuardTestDouble.Allow(),
            _features, _idempotencyRepo, _slotValidator);

        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc);

        var command = new CreateBookingDraftCommand("res-60", "party-1", null, null, startUtc, endUtc, 1);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task CreateBookingDraft_WhenStartIsUnaligned_FailsAuthoritatively()
    {
        var handler = new CreateBookingDraftCommandHandler(
            _reservationRepo, _resourceRepo, _historyRepo, _partyReader,
            _ids, _uow, _l, _currentUser, VenueOperationalScopeGuardTestDouble.Allow(),
            _features, _idempotencyRepo, _slotValidator);

        // 13:15 is unaligned for a 60-min start grid
        var startUtc = new DateTime(2026, 10, 10, 13, 15, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 15, 0, DateTimeKind.Utc);

        var command = new CreateBookingDraftCommand("res-60", "party-1", null, null, startUtc, endUtc, 1);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotStartUnaligned", result.Error.Message);
    }

    [Fact]
    public async Task CreateBookingDraft_WhenDurationIsInvalid_FailsAuthoritatively()
    {
        var handler = new CreateBookingDraftCommandHandler(
            _reservationRepo, _resourceRepo, _historyRepo, _partyReader,
            _ids, _uow, _l, _currentUser, VenueOperationalScopeGuardTestDouble.Allow(),
            _features, _idempotencyRepo, _slotValidator);

        // 90 minutes requested on single-slot 60m resource
        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 30, 0, DateTimeKind.Utc);

        var command = new CreateBookingDraftCommand("res-60", "party-1", null, null, startUtc, endUtc, 1);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotDurationInvalid", result.Error.Message);
    }

    [Fact]
    public async Task CreateHold_WhenReservationSlotIsUnaligned_RejectsHold()
    {
        var reservationId = Guid.NewGuid();
        _ids.TryDecrypt("resv-unaligned").Returns(reservationId);

        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            RequestedStartUtc = new DateTime(2026, 10, 10, 13, 30, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 10, 14, 30, 0, DateTimeKind.Utc),
            Quantity = 1,
        };
        // Status defaults to Draft, which can transition to Held (T04 walk-in fast path)
        _reservationRepo.GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var handler = new CreateHoldCommandHandler(
            _reservationRepo, Substitute.For<IBookingRequestRepository>(),
            _holdRepo, _idempotencyRepo, _historyRepo, _ledgerRepo, _resourceRepo,
            _availabilityProjectionResolver, _capacityAllocator, _quotaCounter, _ids, _uow,
            _l, _currentUser, NullLogger<CreateHoldCommandHandler>.Instance,
            VenueOperationalScopeGuardTestDouble.Allow(), _features, _slotValidator);

        var command = new CreateHoldCommand("resv-unaligned", "hold-key-1");
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotStartUnaligned", result.Error.Message);
    }

    [Fact]
    public async Task SearchAvailability_WhenSlotIsUnaligned_RejectsQueryBeforeResolver()
    {
        var handler = new SearchAvailabilityQueryHandler(
            _resourceRepo, _calendars, _reservationRepo, _availabilityDecisionResolver,
            _ids, _currentUser, _l, VenueOperationalScopeGuardTestDouble.Allow(),
            _slotValidator);

        var startUtc = new DateTime(2026, 10, 10, 13, 15, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 15, 0, DateTimeKind.Utc);

        var query = new SearchAvailabilityQuery("res-60", "UTC", startUtc, endUtc, 1);
        var result = await handler.Handle(query, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotStartUnaligned", result.Error.Message);
        // Decision Resolver was never touched
        await _availabilityDecisionResolver.DidNotReceiveWithAnyArgs()
            .ResolveDecisionAsync(default, default, default);
    }

    [Fact]
    public async Task Reschedule_WhenTargetIntervalIsUnaligned_FailsAuthoritatively()
    {
        var reservationId = Guid.NewGuid();
        _ids.TryDecrypt("resv-confirmed").Returns(reservationId);

        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            RequestedStartUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
        };
        SetStatus(reservation, ReservationStatus.Confirmed);
        _reservationRepo.GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        var handler = new RescheduleReservationCommandHandler(
            _reservationRepo, _resourceRepo, _idempotencyRepo, _historyRepo,
            _ledgerRepo, _availabilityProjectionResolver, _transfer, _ids, _uow,
            _l, _currentUser, NullLogger<RescheduleReservationCommandHandler>.Instance,
            VenueOperationalScopeGuardTestDouble.Allow(), _priceSnapshots, _slotValidator);

        // Try rescheduling to 14:15 - 15:15 (unaligned on 60m grid)
        var newStartUtc = new DateTime(2026, 10, 10, 14, 15, 0, DateTimeKind.Utc);
        var newEndUtc = new DateTime(2026, 10, 10, 15, 15, 0, DateTimeKind.Utc);

        var command = new RescheduleReservationCommand(
            "resv-confirmed", "res-60", newStartUtc, newEndUtc, "resched-key-1", null);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotStartUnaligned", result.Error.Message);
    }

    [Fact]
    public async Task ChangeResource_WhenTargetResourceHasIncompatibleSlotPolicy_FailsAuthoritatively()
    {
        var reservationId = Guid.NewGuid();
        var targetResourceId = Guid.NewGuid();
        _ids.TryDecrypt("resv-confirmed").Returns(reservationId);
        _ids.TryDecrypt("res-target-90").Returns(targetResourceId);

        var reservation = new Reservation
        {
            Id = reservationId,
            TenantId = _tenantId,
            ResourceId = _resourceId,
            // 60-min interval: 13:00 - 14:00
            RequestedStartUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc),
            Quantity = 1,
        };
        SetStatus(reservation, ReservationStatus.Confirmed);
        _reservationRepo.GetByIdAsync(reservationId, Arg.Any<CancellationToken>())
            .Returns(reservation);

        // Target resource requires 90-minute slots!
        var targetResource90 = new SchedulableResource
        {
            Id = targetResourceId,
            TenantId = _tenantId,
            Name = "Padel Court 2 (90m)",
            PublicationStatus = PublicationStatus.Published,
            Capacity = new CapacityPolicy
            {
                MaxConcurrentUsage = 1,
                OverbookingAllowed = false,
            },
            SlotPolicy = new BookingSlotPolicy
            {
                SlotDurationMinutes = 90,
                StartIncrementMinutes = 90,
                TimeZoneId = "UTC",
                AllowMultiSlot = false,
            },
        };
        _resourceRepo.GetByIdAsync(targetResourceId, Arg.Any<CancellationToken>())
            .Returns(targetResource90);

        var handler = new ChangeReservationResourceCommandHandler(
            _reservationRepo, _resourceRepo, _idempotencyRepo, _historyRepo,
            _ledgerRepo, _availabilityProjectionResolver, _transfer, _ids, _uow,
            _l, _currentUser, NullLogger<ChangeReservationResourceCommandHandler>.Instance,
            VenueOperationalScopeGuardTestDouble.Allow(), _priceSnapshots, _slotValidator);

        var startUtc = new DateTime(2026, 10, 10, 13, 0, 0, DateTimeKind.Utc);
        var endUtc = new DateTime(2026, 10, 10, 14, 0, 0, DateTimeKind.Utc);

        // Attempting to move a 60-min booking to a 90-min resource
        var command = new ChangeReservationResourceCommand(
            "resv-confirmed", "res-target-90", startUtc, endUtc, "change-key-1", null);
        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("booking.slotDurationInvalid", result.Error.Message);
    }
}
