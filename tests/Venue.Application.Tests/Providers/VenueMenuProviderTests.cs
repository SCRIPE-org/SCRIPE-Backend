using AstraFlow.Assertions;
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

        // 5 Groups exist
        items.Should().HaveCount(5);
        items.Should().Contain(i => i.Slug == "venue-group-operations");
        items.Should().Contain(i => i.Slug == "venue-group-spaces");
        items.Should().Contain(i => i.Slug == "venue-group-commercial");
        items.Should().Contain(i => i.Slug == "venue-group-analytics");
        items.Should().Contain(i => i.Slug == "venue-group-settings");

        var allChildren = items
            .SelectMany(i => i.Children ?? Array.Empty<MenuItemDefinition>())
            .ToList();
        allChildren.Should().HaveCount(13);

        // Core operational routes
        allChildren.Should().Contain(i => i.Route == "/venue" && i.Slug == "venue-dashboard");
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/calendar" && i.Slug == "venue-calendar");
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/bookings/new" && i.Slug == "venue-booking-create");
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/attention" && i.Slug == "venue-attention");
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/customers" && i.Slug == "venue-customers");

        // Spaces routes
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/resources" && i.Slug == "venue-resources");
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/facilities" && i.Slug == "venue-facilities");

        // Retired routes removed in Phase 2 consolidation
        allChildren.Should().NotContain(i => i.Slug == "venue-availability");
        allChildren.Should().NotContain(i => i.Slug == "venue-resource-profiles");
        allChildren.Should().NotContain(i => i.Slug == "venue-resource-builder");
        allChildren.Should().NotContain(i => i.Slug == "venue-setup");
        allChildren.Should().NotContain(i => i.Slug == "venue-sites");

        // Commercial items must map to their real permission resources
        allChildren
            .First(i => i.Slug == "venue-pricing")
            .Resource.Should()
            .Be("catalog-pricing.view-commercials");
        allChildren
            .First(i => i.Slug == "venue-receivables")
            .Resource.Should()
            .Be("finance.receivables");
        allChildren.First(i => i.Slug == "venue-payments").Resource.Should().Be("finance.payments");
        allChildren.First(i => i.Slug == "venue-money").Resource.Should().Be("finance.receivables");

        // Analytics & Reports
        allChildren.First(i => i.Slug == "venue-reports").Resource.Should().Be("venue-reports");
        allChildren.Should().Contain(i => i.Route == "/venue/reports" && i.Slug == "venue-reports");

        // Settings
        allChildren
            .Should()
            .Contain(i => i.Route == "/venue/settings" && i.Slug == "venue-settings");
    }
}
