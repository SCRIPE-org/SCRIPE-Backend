using AstraFlow.Assertions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Xunit;

namespace Identity.Application.Tests;

public sealed class UserMutationScopeGuardTests
{
    [Fact]
    public void CanMutateAccount_ShouldAllowUnrestrictedPlatformScope()
    {
        var admin = CreateAdmin(Guid.NewGuid(), Guid.NewGuid());

        AdminMutationScopeGuard.CanMutateAccount(admin, null).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowWhenEveryMembershipIsAccessible()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = CreateAdmin(tenantA, tenantB);

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantA, tenantB]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowSingleTenantAccountWithinScope()
    {
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(tenantId);

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantId]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowRoleFreeTenantAccountInItsHomeTenant()
    {
        var tenantId = Guid.NewGuid();
        var admin = new global::Identity.Domain.Entities.User
        {
            TenantId = tenantId,
            UserRoles = [],
        };

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantId]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectSharedAccountWithForeignTenantMembership()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = CreateAdmin(tenantA, tenantB);

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantA]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectGlobalRoleForTenantScopedCaller()
    {
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(tenantId);
        admin.TenantId = tenantId;
        admin.UserRoles.Add(new UserRole { TenantId = null });

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantId]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectPlatformAccountForTenantScopedCaller()
    {
        var tenantId = Guid.NewGuid();
        var admin = CreateAdmin(tenantId);
        admin.TenantId = null;

        AdminMutationScopeGuard.CanMutateAccount(admin, [tenantId]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectEmptyScope()
    {
        var admin = CreateAdmin(Guid.NewGuid());

        AdminMutationScopeGuard.CanMutateAccount(admin, []).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldIncludeTheAccountsHomeTenant()
    {
        var membershipTenant = Guid.NewGuid();
        var homeTenant = Guid.NewGuid();
        var admin = CreateAdmin(membershipTenant);
        admin.TenantId = homeTenant;

        AdminMutationScopeGuard.CanMutateAccount(admin, [membershipTenant]).Should().BeFalse();
    }

    private static global::Identity.Domain.Entities.User CreateAdmin(params Guid[] tenantIds)
    {
        return new global::Identity.Domain.Entities.User
        {
            TenantId = tenantIds.Length > 0 ? tenantIds[0] : null,
            UserRoles = tenantIds.Select(tenantId => new UserRole { TenantId = tenantId }).ToList(),
        };
    }
}
