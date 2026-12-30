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
        var user = CreateUser(Guid.NewGuid(), Guid.NewGuid());

        UserMutationScopeGuard.CanMutateAccount(user, null).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowWhenEveryMembershipIsAccessible()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var user = CreateUser(tenantA, tenantB);

        UserMutationScopeGuard.CanMutateAccount(user, [tenantA, tenantB]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowSingleTenantAccountWithinScope()
    {
        var tenantId = Guid.NewGuid();
        var user = CreateUser(tenantId);

        UserMutationScopeGuard.CanMutateAccount(user, [tenantId]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldAllowRoleFreeTenantAccountInItsHomeTenant()
    {
        var tenantId = Guid.NewGuid();
        var user = new global::Identity.Domain.Entities.User
        {
            TenantId = tenantId,
            UserRoles = [],
        };

        UserMutationScopeGuard.CanMutateAccount(user, [tenantId]).Should().BeTrue();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectSharedAccountWithForeignTenantMembership()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var user = CreateUser(tenantA, tenantB);

        UserMutationScopeGuard.CanMutateAccount(user, [tenantA]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectGlobalRoleForTenantScopedCaller()
    {
        var tenantId = Guid.NewGuid();
        var user = CreateUser(tenantId);
        user.TenantId = tenantId;
        user.UserRoles.Add(new UserRole { TenantId = null });

        UserMutationScopeGuard.CanMutateAccount(user, [tenantId]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectPlatformAccountForTenantScopedCaller()
    {
        var tenantId = Guid.NewGuid();
        var user = CreateUser(tenantId);
        user.TenantId = null;

        UserMutationScopeGuard.CanMutateAccount(user, [tenantId]).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldRejectEmptyScope()
    {
        var user = CreateUser(Guid.NewGuid());

        UserMutationScopeGuard.CanMutateAccount(user, []).Should().BeFalse();
    }

    [Fact]
    public void CanMutateAccount_ShouldIncludeTheAccountsHomeTenant()
    {
        var membershipTenant = Guid.NewGuid();
        var homeTenant = Guid.NewGuid();
        var user = CreateUser(membershipTenant);
        user.TenantId = homeTenant;

        UserMutationScopeGuard.CanMutateAccount(user, [membershipTenant]).Should().BeFalse();
    }

    private static global::Identity.Domain.Entities.User CreateUser(params Guid[] tenantIds)
    {
        return new global::Identity.Domain.Entities.User
        {
            TenantId = tenantIds.Length > 0 ? tenantIds[0] : null,
            UserRoles = tenantIds.Select(tenantId => new UserRole { TenantId = tenantId }).ToList(),
        };
    }
}
