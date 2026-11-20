using AstraFlow.Assertions;
using Venue.Infrastructure.Providers;

namespace Venue.Application.Tests.Providers;

public sealed class VenuePermissionProviderTests
{
    private readonly VenuePermissionProvider _sut = new();

    [Fact]
    public void ModuleName_IsVenue()
    {
        _sut.ModuleName.Should().Be("Venue");
    }

    [Fact]
    public void AllPermissions_RequireVenueModule()
    {
        var permissions = _sut.GetPermissions();
        permissions.Should().NotBeEmpty();
        permissions.Should().AllSatisfy(p => p.RequiredModule.Should().Be("Venue"));
    }

    [Fact]
    public void CoreResources_HaveExpectedPermissions()
    {
        var permissions = _sut.GetPermissions();
        var resources = permissions.Select(p => p.Resource).Distinct().ToHashSet();

        resources.Should().Contain("facilities");
        resources.Should().Contain("venue-profiles");
        resources.Should().Contain("facility-resource-profiles");
        resources.Should().Contain("schedulable-resources");
        resources.Should().Contain("reservations");
        resources.Should().Contain("booking-requests");
        resources.Should().Contain("booking-holds");
        resources.Should().Contain("blackouts");
        resources.Should().Contain("maintenance-blocks");
        resources.Should().Contain("venue-attention");
    }
}
