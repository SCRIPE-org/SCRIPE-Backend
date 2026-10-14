using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Venue.Application.Tests;

public class VenueEntityTypeCatalogTests
{
    [Fact]
    public void Register_RegistersAllVenueEntities_WithOwningModuleVenue()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new VenueEntityTypeCatalog().Register(registry);

        var venueProfile = registry.Get("venue.venue-profile");
        Assert.NotNull(venueProfile);
        Assert.Equal("Venue", venueProfile!.OwningModule);

        var facility = registry.Get("venue.facility");
        Assert.NotNull(facility);
        Assert.Equal("Venue", facility!.OwningModule);

        var resourceProfile = registry.Get("venue.facility-resource-profile");
        Assert.NotNull(resourceProfile);
        Assert.Equal("Venue", resourceProfile!.OwningModule);

        var schedulableResource = registry.Get("venue.schedulable-resource");
        Assert.NotNull(schedulableResource);
        Assert.Equal("Venue", schedulableResource!.OwningModule);

        var reservation = registry.Get("venue.reservation");
        Assert.NotNull(reservation);
        Assert.Equal("Venue", reservation!.OwningModule);
    }

    [Fact]
    public void Register_RegistersLegacyAliases_ForBackwardCompatibility()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new VenueEntityTypeCatalog().Register(registry);

        var legacyFacility = registry.Get("facilityoperations.facility");
        Assert.NotNull(legacyFacility);

        var legacyReservation = registry.Get("resourceschedulingbooking.reservation");
        Assert.NotNull(legacyReservation);
    }
}
