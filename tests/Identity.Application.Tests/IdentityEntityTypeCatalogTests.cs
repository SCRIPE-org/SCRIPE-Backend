using Core.Application.Abstractions;
using FluentAssertions;
using Identity.Application;
using Identity.Application.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Application.Tests;

public class IdentityEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsUser_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.user");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_DoesNotRegisterAdminOrTenant_PlatformInfraNotTenantBusinessData()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        // Admin/Tenant are platform/identity infrastructure, not tenant-owned business
        // data -- registering them let a no-tenant platform admin pick them in the Custom
        // Fields entity-type dropdown with no sane per-tenant quota to check against (the
        // reported bug: 422 "Maximum custom fields limit reached (0)").
        registry.Get("identity.admin").Should().BeNull();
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
    public void Register_AddsTheme_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.theme");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.Equal("themes", item.PermissionResource);
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new IdentityEntityExistenceChecker(null!, null!, null!);
        Assert.Equal(["identity.user", "identity.user-group", "identity.theme"], checker.HandledKeys);
    }
}
