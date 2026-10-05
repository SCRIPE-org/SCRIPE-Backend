using AwesomeAssertions;
using Core.Application.Abstractions.Seeding;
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
        var allItems = items.SelectMany(i => (i.Children ?? (IReadOnlyList<MenuItemDefinition>)Array.Empty<MenuItemDefinition>()).Prepend(i)).ToList();


        // Groups exist
        items.Should().Contain(i => i.Slug == "venue-group-operations");
        items.Should().Contain(i => i.Slug == "venue-group-facilities");
        items.Should().Contain(i => i.Slug == "venue-group-commercial");
        items.Should().Contain(i => i.Slug == "venue-group-settings");

        var allChildren = items.SelectMany(i => i.Children ?? Array.Empty<MenuItemDefinition>()).ToList();
        allChildren.Should().Contain(i => i.Route == "/venue" && i.Slug == "venue-dashboard");

        // Commercial items must map to their real permission resources, not venue-dashboard
        allChildren.First(i => i.Slug == "venue-pricing").Resource.Should().Be("catalog-pricing.view-commercials");
        allChildren.First(i => i.Slug == "venue-receivables").Resource.Should().Be("finance.receivables");
        allChildren.First(i => i.Slug == "venue-payments").Resource.Should().Be("finance.payments");
        allChildren.First(i => i.Slug == "venue-resource-profiles").Resource.Should().Be("facility-resource-profiles");
    }
}
