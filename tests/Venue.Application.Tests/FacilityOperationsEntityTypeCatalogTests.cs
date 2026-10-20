using Core.Application.Abstractions;
using Venue.Application;
using Venue.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Venue.Application.Tests;

public class FacilityOperationsEntityTypeCatalogTests
{
    [Fact]
    [Obsolete]
    public void Register_AddsVenueProfile_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new FacilityOperationsEntityTypeCatalog().Register(registry);

        var item = registry.Get("facilityoperations.venue-profile");
        Assert.NotNull(item);
        Assert.Equal("FacilityOperations", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
        Assert.True(item.HasFrontendScreen);
    }

    [Fact]
    [Obsolete]
    public void Register_AddsFacility_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new FacilityOperationsEntityTypeCatalog().Register(registry);

        var item = registry.Get("facilityoperations.facility");
        Assert.NotNull(item);
        Assert.Equal("FacilityOperations", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
        Assert.True(item.HasFrontendScreen);
    }

    [Fact]
    [Obsolete]
    public void Register_AddsFacilityResourceProfile_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new FacilityOperationsEntityTypeCatalog().Register(registry);

        var item = registry.Get("facilityoperations.facility-resource-profile");
        Assert.NotNull(item);
        Assert.Equal("FacilityOperations", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new FacilityOperationsEntityExistenceChecker(null!, null!, null!);
        Assert.Equal(
            ["venue.venue-profile", "venue.facility", "venue.facility-resource-profile", "facilityoperations.venue-profile", "facilityoperations.facility", "facilityoperations.facility-resource-profile"],
            checker.HandledKeys
        );
    }
}
