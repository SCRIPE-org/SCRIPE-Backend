using System.Linq.Expressions;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using NSubstitute;
using Venue.Application.Services;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;

namespace Venue.Application.Tests.Security;

/// <summary>
/// ORG-NART-08 regression tests verifying <see cref="FacilityOperationsEntityExistenceChecker"/>
/// and <see cref="ResourceSchedulingBookingEntityExistenceChecker"/> fail closed on missing
/// security dependencies, foreign tenants, deleted records, and out-of-scope Sites/Facilities/Resources.
/// </summary>
public sealed class VenueExistenceScopeRefusalTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _allowedSiteId = Guid.NewGuid();
    private readonly Guid _deniedSiteId = Guid.NewGuid();
    private readonly Guid _allowedFacilityId = Guid.NewGuid();
    private readonly Guid _deniedFacilityId = Guid.NewGuid();
    private readonly Guid _allowedProfileId = Guid.NewGuid();
    private readonly Guid _deniedProfileId = Guid.NewGuid();
    private readonly Guid _allowedResourceId = Guid.NewGuid();
    private readonly Guid _deniedResourceId = Guid.NewGuid();

    private readonly IVenueProfileRepository _venueProfiles =
        Substitute.For<IVenueProfileRepository>();
    private readonly IFacilityRepository _facilities = Substitute.For<IFacilityRepository>();
    private readonly IFacilityResourceProfileRepository _profiles =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly ISchedulableResourceRepository _resources =
        Substitute.For<ISchedulableResourceRepository>();
    private readonly IReservationRepository _reservations =
        Substitute.For<IReservationRepository>();
    private readonly IBlackoutRepository _blackouts = Substitute.For<IBlackoutRepository>();
    private readonly IMaintenanceBlockRepository _maintenance =
        Substitute.For<IMaintenanceBlockRepository>();
    private readonly IAvailabilityCalendarRepository _calendars =
        Substitute.For<IAvailabilityCalendarRepository>();
    private readonly IAvailabilityExceptionRepository _exceptions =
        Substitute.For<IAvailabilityExceptionRepository>();
    private readonly IFacilityResourceProfileReader _profileReader =
        Substitute.For<IFacilityResourceProfileReader>();
    private readonly IOperationalScopeAccessResolver _scopeResolver =
        Substitute.For<IOperationalScopeAccessResolver>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();

    public VenueExistenceScopeRefusalTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.TenantId.Returns(_tenantId);
        _currentUser.CanAccessTenant(_tenantId).Returns(true);

        _scopeResolver
            .GetAccessibleSiteIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([_allowedSiteId]));
        _scopeResolver
            .GetAccessibleFacilityIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([_allowedFacilityId]));
        _scopeResolver
            .GetAccessibleResourceIdsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<OperationalScopeTarget>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(Task.FromResult<IReadOnlyCollection<Guid>>([_allowedResourceId]));
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t =>
                    t.SiteId == _allowedSiteId
                    && (t.FacilityId == Guid.Empty || t.FacilityId == _allowedFacilityId)
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        _scopeResolver
            .CanAccessAsync(
                _tenantId,
                Arg.Is<OperationalScopeTarget>(t => t.FacilityId == _deniedFacilityId),
                Arg.Any<CancellationToken>()
            )
            .Returns(false);

        _profileReader
            .GetByIdAsync(_tenantId, _allowedProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    _allowedProfileId,
                    _tenantId,
                    "Allowed Pitch",
                    true,
                    true,
                    1,
                    _allowedFacilityId,
                    _allowedSiteId
                )
            );
        _profileReader
            .GetByIdAsync(_tenantId, _deniedProfileId, Arg.Any<CancellationToken>())
            .Returns(
                new FacilityResourceProfileSummary(
                    _deniedProfileId,
                    _tenantId,
                    "Denied Pitch",
                    true,
                    true,
                    1,
                    _deniedFacilityId,
                    _deniedSiteId
                )
            );
        _profileReader
            .GetOperationalScopeTargetsAsync(
                _tenantId,
                Arg.Any<IReadOnlyCollection<Guid>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new FacilityResourceProfileScopeTarget(
                    _allowedProfileId,
                    _allowedFacilityId,
                    _allowedSiteId
                ),
                new FacilityResourceProfileScopeTarget(
                    _deniedProfileId,
                    _deniedFacilityId,
                    _deniedSiteId
                ),
            ]);
    }

    [Fact]
    public async Task FacilityOperationsChecker_ShouldEnforceScopeAndFailClosed()
    {
        var allowedVenue = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SiteId = _allowedSiteId,
        };
        var deniedVenue = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            SiteId = _deniedSiteId,
        };
        var foreignVenue = new VenueProfile
        {
            Id = Guid.NewGuid(),
            TenantId = Guid.NewGuid(),
            SiteId = _allowedSiteId,
        };
        _venueProfiles
            .GetByIdAsync(allowedVenue.Id, Arg.Any<CancellationToken>())
            .Returns(allowedVenue);
        _venueProfiles
            .GetByIdAsync(deniedVenue.Id, Arg.Any<CancellationToken>())
            .Returns(deniedVenue);
        _venueProfiles
            .GetByIdAsync(foreignVenue.Id, Arg.Any<CancellationToken>())
            .Returns(foreignVenue);

        var allowedFacility = new Facility
        {
            Id = _allowedFacilityId,
            TenantId = _tenantId,
            VenueProfileId = allowedVenue.Id,
            VenueProfile = allowedVenue,
        };
        var deniedFacility = new Facility
        {
            Id = _deniedFacilityId,
            TenantId = _tenantId,
            VenueProfileId = deniedVenue.Id,
            VenueProfile = deniedVenue,
        };
        _facilities
            .GetByIdAsync(_allowedFacilityId, Arg.Any<CancellationToken>())
            .Returns(allowedFacility);
        _facilities
            .GetByIdAsync(_deniedFacilityId, Arg.Any<CancellationToken>())
            .Returns(deniedFacility);

        var failClosedChecker = new FacilityOperationsEntityExistenceChecker(
            _venueProfiles,
            _facilities,
            _profiles
        );
        (
            await failClosedChecker.ExistsAsync(
                "venue.facility",
                _allowedFacilityId,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();

        var checker = new FacilityOperationsEntityExistenceChecker(
            _venueProfiles,
            _facilities,
            _profiles,
            _currentUser,
            _scopeResolver
        );
        (
            await checker.ExistsAsync(
                "venue.venue-profile",
                allowedVenue.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                "venue.venue-profile",
                deniedVenue.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "venue.venue-profile",
                foreignVenue.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "facilityoperations.facility",
                _allowedFacilityId,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                "facilityoperations.facility",
                _deniedFacilityId,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
    }

    [Fact]
    public async Task ResourceSchedulingChecker_ShouldRefuseOutOfScopeResourceAndReservation()
    {
        var allowedResource = new SchedulableResource
        {
            Id = _allowedResourceId,
            TenantId = _tenantId,
            FacilityResourceProfileId = _allowedProfileId,
        };
        var deniedResource = new SchedulableResource
        {
            Id = _deniedResourceId,
            TenantId = _tenantId,
            FacilityResourceProfileId = _deniedProfileId,
        };
        _resources
            .GetByIdAsync(_allowedResourceId, Arg.Any<CancellationToken>())
            .Returns(allowedResource);
        _resources
            .GetByIdAsync(_deniedResourceId, Arg.Any<CancellationToken>())
            .Returns(deniedResource);

        var allowedResv = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _allowedResourceId,
        };
        var deniedResv = new Reservation
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantId,
            ResourceId = _deniedResourceId,
        };
        _reservations
            .GetByIdAsync(allowedResv.Id, Arg.Any<CancellationToken>())
            .Returns(allowedResv);
        _reservations.GetByIdAsync(deniedResv.Id, Arg.Any<CancellationToken>()).Returns(deniedResv);
        _reservations
            .FindAsync(Arg.Any<Expression<Func<Reservation, bool>>>(), Arg.Any<CancellationToken>())
            .Returns([allowedResv, deniedResv]);
        _resources
            .FindAsync(
                Arg.Any<Expression<Func<SchedulableResource, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([allowedResource, deniedResource]);

        var failClosedChecker = new ResourceSchedulingBookingEntityExistenceChecker(
            _resources,
            _reservations,
            _blackouts,
            _maintenance,
            _calendars,
            _exceptions,
            _currentUser,
            _scopeResolver,
            resourceProfileReader: null
        );
        (
            await failClosedChecker.ExistsAsync(
                "venue.reservation",
                allowedResv.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();

        var checker = new ResourceSchedulingBookingEntityExistenceChecker(
            _resources,
            _reservations,
            _blackouts,
            _maintenance,
            _calendars,
            _exceptions,
            _currentUser,
            _scopeResolver,
            _profileReader
        );

        (
            await checker.ExistsAsync(
                "venue.schedulable-resource",
                _allowedResourceId,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                "venue.schedulable-resource",
                _deniedResourceId,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();
        (
            await checker.ExistsAsync(
                "resourceschedulingbooking.reservation",
                allowedResv.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeTrue();
        (
            await checker.ExistsAsync(
                "resourceschedulingbooking.reservation",
                deniedResv.Id,
                _tenantId,
                CancellationToken.None
            )
        )
            .Should()
            .BeFalse();

        var batchAllowed = await checker.ExistsBatchAsync(
            "venue.reservation",
            [allowedResv.Id, deniedResv.Id],
            _tenantId,
            CancellationToken.None
        );
        batchAllowed.Should().BeEquivalentTo([allowedResv.Id]);
    }
}
