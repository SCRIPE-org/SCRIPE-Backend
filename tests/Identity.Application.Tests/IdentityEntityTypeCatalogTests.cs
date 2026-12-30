using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application;
using Identity.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Application.Tests;

public class IdentityEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsCustomerAccount_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.customer-account");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsUser_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        // Operational users and customer accounts have distinct CRUD and field restrictions.
        var item = registry.Get("identity.user");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.Equal("users", item.PermissionResource);
    }

    [Fact]
    public void Register_DoesNotRegisterTenant_PlatformInfraNotTenantBusinessData()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        // Tenant is platform/identity infrastructure (the container every
        // tenant's data lives inside) -- exactly one row per tenant, not a
        // collection a tenant creates many of. Fails D7 the same way
        // Entitlements.Edition/Feature do. Unlike User, this exclusion was
        // never reversed.
        registry.Get("identity.tenant").Should().BeNull();
    }

    [Fact]
    public void Register_AddsUserGroup_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.user-group");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.Equal("user_groups", item.PermissionResource);
    }

    [Fact]
    public void Register_DoesNotRegisterTheme_RetiredMarketplaceCatalog()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        registry.Get("identity.theme").Should().BeNull();
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new IdentityEntityExistenceChecker(null!, null!, null!);
        Assert.Equal(
            ["identity.customer-account", "identity.user-group", "identity.user"],
            checker.HandledKeys
        );
    }
}
