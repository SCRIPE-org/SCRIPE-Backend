using AwesomeAssertions;
using Venue.Infrastructure.Providers;

namespace Venue.Application.Tests.Providers;

public sealed class VenueMenuProviderTests
{
    private readonly VenueMenuProvider _sut = new();

    [Fact]
    public void ModuleName_IsVenue()
    {
        _sut.ModuleName.Should().Be("Venue");
    }

    [Fact]
    public void Workspace_IsConfiguredProperly()
    {
        _sut.Workspace.Key.Should().Be("venue");
        _sut.Workspace.FeatureFlag.Should().Be("Venue.Enabled");
        _sut.Workspace.HomeRoute.Should().Be("/venue");
    }

    [Fact]
    public void GetMenuItems_ContainsAllCoreOperationalRoutes()
    {
        var items = _sut.GetMenuItems();

        // Root dashboard
        items.Should().Contain(i => i.Route == "/venue" && i.Slug == "venue-dashboard");

        // Groups exist
        items.Should().Contain(i => i.Slug == "venue-group-schedule");
        items.Should().Contain(i => i.Slug == "venue-group-facilities");
        items.Should().Contain(i => i.Slug == "venue-group-commercial");
        items.Should().Contain(i => i.Slug == "venue-group-settings");
    }
}
