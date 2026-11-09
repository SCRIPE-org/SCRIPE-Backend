using AwesomeAssertions;
using Core.Application.Localization;
using NSubstitute;
using Venue.Domain.Entities;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.CrossModule;

namespace Venue.Application.Tests.CrossModule;

public sealed class FacilityResourceProfileReaderTests
{
    private readonly IFacilityResourceProfileRepository _profiles =
        Substitute.For<IFacilityResourceProfileRepository>();
    private readonly IFacilityRepository _facilities = Substitute.For<IFacilityRepository>();
    private readonly IVenueProfileRepository _venueProfiles =
        Substitute.For<IVenueProfileRepository>();
    private readonly FacilityResourceProfileReader _reader;

    public FacilityResourceProfileReaderTests()
    {
        // The tests below exercise the existing single-profile path only. That path remains
        // repository-based; the scoped batch projection owns the DbContext dependency.
        _reader = new FacilityResourceProfileReader(_profiles, _facilities, _venueProfiles, null!);
    }

    private (Guid tenantId, Guid facilityId, Guid venueId, Guid profileId) FullyReadyChain(
        bool profileActive = true,
        bool facilityActive = true,
        bool venueActive = true
    )
    {
        var tenantId = Guid.NewGuid();
        var venueId = Guid.NewGuid();
        var facilityId = Guid.NewGuid();
        var profileId = Guid.NewGuid();

        var venue = new VenueProfile
        {
            Id = venueId,
            TenantId = tenantId,
            IsActive = venueActive,
        };
        var facility = new Facility
        {
            Id = facilityId,
            TenantId = tenantId,
            VenueProfileId = venueId,
            IsActive = facilityActive,
        };
        var profile = new FacilityResourceProfile
        {
            Id = profileId,
            TenantId = tenantId,
            FacilityId = facilityId,
            Name = "Pitch 1",
            IsActive = profileActive,
        };

        _profiles.GetByIdAsync(profileId, Arg.Any<CancellationToken>()).Returns(profile);
        _facilities.GetByIdAsync(facilityId, Arg.Any<CancellationToken>()).Returns(facility);
        _venueProfiles.GetByIdAsync(venueId, Arg.Any<CancellationToken>()).Returns(venue);

        return (tenantId, facilityId, venueId, profileId);
    }

    [Fact]
    public async Task GetByIdAsync_FullyActiveChain_IsOperationallyReady()
    {
        var (tenantId, _, _, profileId) = FullyReadyChain();

        var result = await _reader.GetByIdAsync(tenantId, profileId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsOperationallyReady.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public async Task GetByIdAsync_IsNotOperationallyReady_WhenAnyLinkInTheChainIsInactive(
        bool profileActive,
        bool facilityActive,
        bool venueActive
    )
    {
        var (tenantId, _, _, profileId) = FullyReadyChain(
            profileActive,
            facilityActive,
            venueActive
        );

        var result = await _reader.GetByIdAsync(tenantId, profileId, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.IsOperationallyReady.Should().BeFalse();
    }

    [Fact]
    public async Task GetByIdAsync_NonExistentProfile_ReturnsNotFound()
    {
        var tenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        _profiles
            .GetByIdAsync(profileId, Arg.Any<CancellationToken>())
            .Returns((FacilityResourceProfile?)null);

        var result = await _reader.GetByIdAsync(tenantId, profileId, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task GetByIdAsync_ProfileBelongsToAnotherTenant_ReturnsTheIdenticalNotFoundOutcomeAsAbsent()
    {
        var callerTenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();
        var profileId = Guid.NewGuid();
        var foreignProfile = new FacilityResourceProfile
        {
            Id = profileId,
            TenantId = foreignTenantId,
            Name = "Foreign",
        };

        _profiles.GetByIdAsync(profileId, Arg.Any<CancellationToken>()).Returns(foreignProfile);
        _profiles
            .GetByIdAsync(Guid.Empty, Arg.Any<CancellationToken>())
            .Returns((FacilityResourceProfile?)null);

        var foreignResult = await _reader.GetByIdAsync(
            callerTenantId,
            profileId,
            CancellationToken.None
        );
        var absentResult = await _reader.GetByIdAsync(
            callerTenantId,
            Guid.Empty,
            CancellationToken.None
        );

        foreignResult.IsSuccess.Should().BeFalse();
        foreignResult
            .Error.Should()
            .Be(
                absentResult.Error,
                "a foreign resource profile and a non-existent one must be enumeration-safe: identical to the caller"
            );
    }

    [Fact]
    public async Task GetByIdAsync_ReportsUsageTypeCountAndOperatingPolicyPresence()
    {
        var (tenantId, _, _, profileId) = FullyReadyChain();
        var profile = await _profiles.GetByIdAsync(profileId, CancellationToken.None);
        profile!.OperatingPolicy = new OperatingPolicy { TimeZoneId = "Africa/Cairo" };
        profile.UsageTypes.Add(
            new FacilityResourceUsageType { Code = "football-5aside", Label = "5-a-side" }
        );

        var result = await _reader.GetByIdAsync(tenantId, profileId, CancellationToken.None);

        result.Value.HasOperatingPolicy.Should().BeTrue();
        result.Value.UsageTypeCount.Should().Be(1);
    }
}
