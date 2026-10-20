using Core.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Venue.Application;
using Venue.Application.Services;
using Xunit;

namespace Venue.Application.Tests;

public class ResourceSchedulingBookingEntityTypeCatalogTests
{
    [Fact]
    [Obsolete]
    public void Register_AddsSchedulableResource_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ResourceSchedulingBookingEntityTypeCatalog().Register(registry);

        var item = registry.Get("resourceschedulingbooking.schedulable-resource");
        Assert.NotNull(item);
        Assert.Equal("ResourceSchedulingBooking", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    [Obsolete]
    public void Register_AddsReservation_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ResourceSchedulingBookingEntityTypeCatalog().Register(registry);

        var item = registry.Get("resourceschedulingbooking.reservation");
        Assert.NotNull(item);
        Assert.Equal("ResourceSchedulingBooking", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    [Obsolete]
    public void Register_AddsBlackout_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ResourceSchedulingBookingEntityTypeCatalog().Register(registry);

        var item = registry.Get("resourceschedulingbooking.blackout");
        Assert.NotNull(item);
        Assert.Equal("ResourceSchedulingBooking", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    [Obsolete]
    public void Register_AddsMaintenanceBlock_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new ResourceSchedulingBookingEntityTypeCatalog().Register(registry);

        var item = registry.Get("resourceschedulingbooking.maintenance-block");
        Assert.NotNull(item);
        Assert.Equal("ResourceSchedulingBooking", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new ResourceSchedulingBookingEntityExistenceChecker(null!, null!, null!, null!, null!, null!);
        Assert.Equal(
            [
                "venue.schedulable-resource",
                "venue.reservation",
                "venue.blackout",
                "venue.maintenance-block",
                "venue.availability-calendar",
                "venue.availability-exception",
                "resourceschedulingbooking.schedulable-resource",
                "resourceschedulingbooking.reservation",
                "resourceschedulingbooking.blackout",
                "resourceschedulingbooking.maintenance-block",
                "resourceschedulingbooking.availability-calendar",
                "resourceschedulingbooking.availability-exception",
            ],
            checker.HandledKeys
        );
    }
}
