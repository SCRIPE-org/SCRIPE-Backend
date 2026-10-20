using Core.Application.Abstractions;
using Venue.Application.Services;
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
        Assert.False(venueProfile.HasFrontendScreen);

        var facility = registry.Get("venue.facility");
        Assert.NotNull(facility);
        Assert.Equal("Venue", facility!.OwningModule);
        Assert.False(facility.HasFrontendScreen);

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

    [Fact]
    public void Register_RegistersAllLegacyAliases_WithVenueOwnershipAndCurrentScreenFlags()
    {
        var registry = new Core.Application.Services.EntityTypeRegistry();

        new Venue.Application.VenueEntityTypeCatalog().Register(registry);

        var expectedScreenFlags = new Dictionary<string, bool>
        {
            ["facilityoperations.venue-profile"] = true,
            ["facilityoperations.facility"] = true,
            ["facilityoperations.facility-resource-profile"] = false,
            ["resourceschedulingbooking.schedulable-resource"] = false,
            ["resourceschedulingbooking.reservation"] = false,
            ["resourceschedulingbooking.blackout"] = false,
            ["resourceschedulingbooking.maintenance-block"] = false,
            ["resourceschedulingbooking.availability-calendar"] = false,
            ["resourceschedulingbooking.availability-exception"] = false,
        };

        foreach (var (key, hasFrontendScreen) in expectedScreenFlags)
        {
            var item = registry.Get(key);

            Assert.NotNull(item);
            Assert.Equal("Venue", item!.OwningModule);
            Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
            Assert.Equal(hasFrontendScreen, item.HasFrontendScreen);
        }
    }

    [Fact]
    public void AddVenueApplication_RegistersUnifiedCatalogAndRetainsLegacyExistenceCheckers()
    {
        var services = new ServiceCollection();

        services.AddVenueApplication();

        var catalogTypes = services
            .Where(descriptor => descriptor.ServiceType == typeof(IEntityTypeCatalog))
            .Select(descriptor => descriptor.ImplementationType)
            .ToArray();
        var checkerTypes = services
            .Where(descriptor => descriptor.ServiceType == typeof(IEntityExistenceChecker))
            .Select(descriptor => descriptor.ImplementationType)
            .ToArray();

        Assert.Equal([typeof(VenueEntityTypeCatalog)], catalogTypes);
        Assert.Contains(typeof(FacilityOperationsEntityExistenceChecker), checkerTypes);
        Assert.Contains(typeof(ResourceSchedulingBookingEntityExistenceChecker), checkerTypes);
    }
}
