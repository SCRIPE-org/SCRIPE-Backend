using Core.Application.Abstractions;
using FluentAssertions;
using Identity.Application;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests;

public class IdentityEntityTypeCatalogTests
{
    [Fact]
    public void Register_AddsAdmin_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.admin");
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

        var item = registry.Get("identity.user");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void Register_AddsTenant_WithNonEmptyPermissionResource()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEntityTypeRegistry, Core.Application.Services.EntityTypeRegistry>();
        var provider = services.BuildServiceProvider();
        var registry = provider.GetRequiredService<IEntityTypeRegistry>();

        new IdentityEntityTypeCatalog().Register(registry);

        var item = registry.Get("identity.tenant");
        Assert.NotNull(item);
        Assert.Equal("Identity", item!.OwningModule);
        Assert.False(string.IsNullOrWhiteSpace(item.PermissionResource));
    }

    [Fact]
    public void HandledKeys_MatchesCatalogRegistration()
    {
        var checker = new IdentityEntityExistenceChecker(null!, null!, null!);
        Assert.Equal(
            ["identity.admin", "identity.user", "identity.tenant"],
            checker.HandledKeys
        );
    }

    /// <summary>
    /// Documents the one structural difference in this checker: unlike Admin/User (whose
    /// tenant scoping comes from the ambient EF query filter that BaseDbContext installs by
    /// reflecting for a "TenantId" property), Tenant has no TenantId property at all, so no
    /// such filter is ever installed on the Tenant DbSet. The lookup below passes a tenantId
    /// completely unrelated to the tenant being looked up and it still resolves -- proving the
    /// existence check has no tenant-filter dependency to fall back on for this key, not merely
    /// that it happens to ignore the parameter the way the Admin/User arms do.
    /// </summary>
    [Fact]
    public async Task ExistsAsync_ForTenant_HasNoTenantScopingDependency()
    {
        var tenantRowId = Guid.NewGuid();
        var unrelatedTenantId = Guid.NewGuid();
        var tenants = Substitute.For<ITenantRepository>();
        tenants.GetByIdAsync(tenantRowId, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Name = "Acme", Code = "ACME" });

        var checker = new IdentityEntityExistenceChecker(
            Substitute.For<IAdminRepository>(),
            Substitute.For<IUserRepository>(),
            tenants
        );

        var result = await checker.ExistsAsync("identity.tenant", tenantRowId, unrelatedTenantId, CancellationToken.None);

        result.Should().BeTrue();
        await tenants.Received(1).GetByIdAsync(tenantRowId, Arg.Any<CancellationToken>());
    }
}
