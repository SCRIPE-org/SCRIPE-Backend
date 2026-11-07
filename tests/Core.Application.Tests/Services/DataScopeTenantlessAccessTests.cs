using AwesomeAssertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Infrastructure.Services;
using NSubstitute;

namespace Core.Application.Tests.Services;

public sealed class DataScopeTenantlessAccessTests
{
    [Fact]
    public async Task TenantlessNonProtectedPrincipalGetsNoTenantIdsEvenWithAllTenantsPermissionScope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(false);
        user.ClaimTenantId.Returns((Guid?)null);
        user.TenantId.Returns((Guid?)null);
        user.PermissionScopes.Returns(new Dictionary<string, string>
        {
            ["admins.view"] = DataScope.AllTenants,
        });
        var service = new DataScopeService(user);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("admins.view");

        tenantIds.Should().NotBeNull();
        tenantIds.Should().BeEmpty();
        service.CanAccessScope(DataScope.AllTenants).Should().BeFalse();
    }

    [Fact]
    public async Task SystemProtectedPrincipalRetainsUnrestrictedTenantScope()
    {
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(true);
        user.ClaimTenantId.Returns((Guid?)null);
        user.TenantId.Returns((Guid?)null);
        var service = new DataScopeService(user);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("admins.view");

        tenantIds.Should().BeNull();
        service.CanAccessScope(DataScope.AllTenants).Should().BeTrue();
    }

    [Fact]
    public async Task TenantlessNonProtectedPrincipalCannotUseUnverifiedTenantContext()
    {
        var contextTenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(false);
        user.ClaimTenantId.Returns((Guid?)null);
        user.TenantId.Returns((Guid?)null);
        user.ContextTenantId.Returns(contextTenantId);
        user.HasPermissionForTenant("admins.view", contextTenantId).Returns(false);
        var service = new DataScopeService(user);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("admins.view");

        tenantIds.Should().NotBeNull();
        tenantIds.Should().BeEmpty();
    }

    [Fact]
    public async Task TenantPrincipalWithAuthorizedContextResolvesOnlyContextTenantWhenHierarchyServiceIsUnavailable()
    {
        var contextTenantId = Guid.NewGuid();
        var user = Substitute.For<ICurrentUser>();
        user.IsSystemProtectedAdmin.Returns(false);
        user.ClaimTenantId.Returns(contextTenantId);
        user.TenantId.Returns(contextTenantId);
        user.ContextTenantId.Returns(contextTenantId);
        user.HasPermissionForTenant("admins.view", contextTenantId).Returns(true);
        var service = new DataScopeService(user);

        var tenantIds = await service.GetAccessibleTenantIdsAsync("admins.view");

        tenantIds.Should().BeEquivalentTo([contextTenantId]);
    }
}
