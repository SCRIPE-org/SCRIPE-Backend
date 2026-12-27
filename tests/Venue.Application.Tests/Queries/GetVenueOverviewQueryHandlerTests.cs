using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using NSubstitute;
using Venue.Application.DTOs;
using Venue.Application.Queries;
using Venue.Application.Tests.Authorization;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Xunit;

namespace Venue.Application.Tests.Queries;

public sealed class GetVenueOverviewQueryHandlerTests
{
    private readonly IFacilityRepository _facilities = Substitute.For<IFacilityRepository>();
    private readonly IFacilityResourceProfileRepository _profiles =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly GetVenueOverviewQueryHandler _handler;

    private readonly Guid _facilityId = Guid.NewGuid();
    private readonly Guid _profileId = Guid.NewGuid();
    private readonly Guid _resourceId = Guid.NewGuid();

    public GetVenueOverviewQueryHandlerTests()
    {
        _currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _clock.UtcNow.Returns(new DateTime(2026, 9, 12, 10, 0, 0, DateTimeKind.Utc));

        _ids.Encrypt(Arg.Any<Guid>()).Returns(callInfo => $"enc_{callInfo.Arg<Guid>()}");
        _ids.TryDecrypt(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var str = callInfo.Arg<string>();
                if (str.StartsWith("enc_") && Guid.TryParse(str[4..], out var g))
                    return g;
                if (Guid.TryParse(str, out var directG))
                    return directG;
                return null;
            });

        var facility = new Facility
        {
            Id = _facilityId,
            Name = "Downtown Sports Club",
            VenueProfileId = Guid.NewGuid(),
            Code = "DSC",
        };

        _facilities.GetByIdAsync(_facilityId, Arg.Any<CancellationToken>()).Returns(facility);
        _facilities
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Facility>)[facility], 1));

        var profile = new FacilityResourceProfile
        {
            Id = _profileId,
            FacilityId = _facilityId,
            Name = "Padel Courts",
            Code = "PADEL",
            OperatingPolicy = new OperatingPolicy { TimeZoneId = "UTC" },
        };
        _profiles
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<Guid?>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<FacilityResourceProfile>)[profile], 1));

        var resource = new SchedulableResource
        {
            Id = _resourceId,
            Name = "Padel Court 1",
            FacilityResourceProfileId = _profileId,
            PublicationStatus = PublicationStatus.Published,
            IsComposite = false,
        };
        _resources
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<SchedulableResource>)[resource], 1));

        var reservation = new Reservation
        {
            Id = Guid.NewGuid(),
            ReservationNumber = "RES-001",
            ResourceId = _resourceId,
            RequestedStartUtc = new DateTime(2026, 9, 12, 12, 0, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 9, 12, 13, 0, 0, DateTimeKind.Utc),
            CustomerContactId = Guid.NewGuid(),
        };
        reservation.TransitionTo(ReservationStatus.Held);
        reservation.TransitionTo(ReservationStatus.Confirmed);

        var allocation = new OperationsCalendarAllocation(reservation, null);
        _reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OperationsCalendarAllocationPage([allocation], false));

        _handler = new GetVenueOverviewQueryHandler(
            _facilities,
            _profiles,
            _resources,
            _reservations,
            _ids,
            _currentUser,
            _clock,
            _localizer,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );
    }

    [Fact]
    public async Task Handle_ReturnsAggregatedOverview_InSingleExecution()
    {
        var result = await _handler.Handle(
            new GetVenueOverviewQuery(_facilityId.ToString(), "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;
        dto.Stage.Should().Be("ready");
        dto.FacilityName.Should().Be("Downtown Sports Club");
        dto.TimeZoneId.Should().Be("UTC");
        dto.LocalDate.Should().Be("2026-09-12");

        dto.Kpis.TodayReservationsCount.Should().Be(1);
        dto.Kpis.TodayReservationsConfirmedCount.Should().Be(1);
        dto.HourlyLoad.Should().HaveCount(24);
        dto.HourlyLoad[12].Confirmed.Should().Be(1);
        dto.AtAGlance.Should().Contain(x => x.Status == "Confirmed" && x.Count == 1);
        dto.UpNext.Should().HaveCount(1);
        dto.UpNext[0].ReservationNumber.Should().Be("RES-001");
        dto.ResourceActivity.Should().HaveCount(1);
        dto.ResourceActivity[0].StatusLabel.Should().Be("nextBooking");

        dto.TimelineDay.Should().NotBeNull();
        dto.TimelineDay!.Blocks.Should().HaveCount(1);
        dto.TimelineDay.Blocks[0].ReservationNumber.Should().Be("RES-001");
        dto.TimelineResources.Should().NotBeNull();
        dto.TimelineResources.Should().HaveCount(1);
        dto.TimelineResources![0].Name.Should().Be("Padel Court 1");
    }

    [Fact]
    public async Task Handle_WhenNoFacilitiesExist_ReturnsCleanEmptyState()
    {
        _facilities
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(((IReadOnlyList<Facility>)Array.Empty<Facility>(), 0));

        var result = await _handler.Handle(
            new GetVenueOverviewQuery(null, "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Stage.Should().Be("empty");
        result.Value.FacilityId.Should().BeEmpty();
        result.Value.Kpis.TodayReservationsCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WhenReservationSpansAsOfUtc_IdentifiesCourtAsCheckedIn()
    {
        var activeRes = new Reservation
        {
            Id = Guid.NewGuid(),
            ReservationNumber = "RES-ACTIVE-01",
            ResourceId = _resourceId,
            RequestedStartUtc = new DateTime(2026, 9, 12, 9, 30, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 9, 12, 11, 0, 0, DateTimeKind.Utc),
            CustomerContactId = Guid.NewGuid(),
        };
        activeRes.TransitionTo(ReservationStatus.Held);
        activeRes.TransitionTo(ReservationStatus.Confirmed);

        var allocation = new OperationsCalendarAllocation(activeRes, null);
        _reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OperationsCalendarAllocationPage([allocation], false));

        var result = await _handler.Handle(
            new GetVenueOverviewQuery(_facilityId.ToString(), "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;
        dto.Kpis.CheckedInNowCount.Should().Be(1);
        dto.ResourceActivity.Should().HaveCount(1);
        dto.ResourceActivity[0].StatusLabel.Should().Be("checkedIn");
        dto.ResourceActivity[0].CurrentOrNextEndUtc.Should().Be(activeRes.RequestedEndUtc);
        dto.ResourceActivity[0].ReservationNumber.Should().Be("RES-ACTIVE-01");
        dto.ResourceActivity[0].ActiveReservationId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Handle_WhenContactReaderConfigured_EnrichesResourceActivityWithCustomerName()
    {
        var contactReader = Substitute.For<IContactReader>();
        var customerId = Guid.NewGuid();
        contactReader
            .GetByIdAsync(Arg.Any<Guid>(), customerId, Arg.Any<CancellationToken>())
            .Returns(
                Result<ContactSummary>.Success(
                    new ContactSummary(customerId, Guid.NewGuid(), "Mohamed Salah")
                )
            );
        contactReader
            .GetDisplayNamesByIdsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new Dictionary<Guid, string> { [customerId] = "Mohamed Salah" });

        var handlerWithContact = new GetVenueOverviewQueryHandler(
            _facilities,
            _profiles,
            _resources,
            _reservations,
            _ids,
            _currentUser,
            _clock,
            _localizer,
            FacilityOperationalScopeGuardTestDouble.Allow(),
            contactReader
        );

        var activeRes = new Reservation
        {
            Id = Guid.NewGuid(),
            ReservationNumber = "RES-ACTIVE-SALAH",
            ResourceId = _resourceId,
            RequestedStartUtc = new DateTime(2026, 9, 12, 9, 30, 0, DateTimeKind.Utc),
            RequestedEndUtc = new DateTime(2026, 9, 12, 11, 0, 0, DateTimeKind.Utc),
            CustomerContactId = customerId,
        };
        activeRes.TransitionTo(ReservationStatus.Held);
        activeRes.TransitionTo(ReservationStatus.Confirmed);

        var allocation = new OperationsCalendarAllocation(activeRes, null);
        _reservations
            .GetOperationsCalendarAllocationsAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<DateTime>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new OperationsCalendarAllocationPage([allocation], false));

        var result = await handlerWithContact.Handle(
            new GetVenueOverviewQuery(_facilityId.ToString(), "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var dto = result.Value;
        dto.ResourceActivity.Should().HaveCount(1);
        dto.ResourceActivity[0].CustomerDisplayName.Should().Be("Mohamed Salah");
        dto.ResourceActivity[0].ReservationNumber.Should().Be("RES-ACTIVE-SALAH");
    }

    [Fact]
    public async Task Handle_ShouldRejectRawFacilityGuid_WhenDecryptionFails()
    {
        var strictIds = Substitute.For<IIdEncryptionService>();
        strictIds.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        var strictHandler = new GetVenueOverviewQueryHandler(
            _facilities,
            _profiles,
            _resources,
            _reservations,
            strictIds,
            _currentUser,
            _clock,
            _localizer,
            FacilityOperationalScopeGuardTestDouble.Allow()
        );

        var result = await strictHandler.Handle(
            new GetVenueOverviewQuery(_facilityId.ToString(), "2026-09-12"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _facilities
            .DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
