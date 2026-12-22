using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class RoleAssignabilityGuardTests
{
    [Fact]
    public async Task ExpiredRolePermissionsDoNotAuthorizeAssigningThosePermissions()
    {
        var permission = new Permission { Resource = "finance", Action = "approve" };
        var expiredRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 10,
            RolePermissions = [new RolePermission { Permission = permission }],
        };
        var activeRole = new Role { Id = Guid.NewGuid(), Priority = 30 };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 40,
            RolePermissions = [new RolePermission { Permission = permission }],
        };
        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            AdminRoles =
            [
                new UserRole
                {
                    IsActive = true,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
                    Role = expiredRole,
                },
                new UserRole { IsActive = true, Role = activeRole },
            ],
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(targetRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task InactiveRolePriorityAndSoftDeletedPermissions_DoNotAuthorizeAssigningHigherRole()
    {
        var permission = new Permission { Resource = "finance", Action = "approve" };
        var inactiveHighRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 1,
            IsActive = false,
            RolePermissions = [new RolePermission { Permission = permission }],
        };
        var activeLowRoleWithDeletedPerm = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 30,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permission, IsDeleted = true }],
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 10,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permission }],
        };

        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            AdminRoles =
            [
                new UserRole { IsActive = true, Role = inactiveHighRole },
                new UserRole { IsActive = true, Role = activeLowRoleWithDeletedPerm },
            ],
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(targetRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
    }

    [Fact]
    public async Task SoftDeletedRolePermission_OnCallerActiveRole_DoesNotAuthorizeGrantingPermission()
    {
        var permission = new Permission { Resource = "finance", Action = "refund" };
        var callerRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 5,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permission, IsDeleted = true }],
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 20,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permission }],
        };

        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            AdminRoles = [new UserRole { IsActive = true, Role = callerRole }],
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(targetRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task MembershipMode_IsolatesPermissionsAndPriorityToTargetTenant_IgnoringHomeAdminRoles()
    {
        var homeTenant = Guid.NewGuid();
        var targetTenant = Guid.NewGuid();
        var viewPerm = new Permission { Resource = "roles", Action = "view" };
        var deletePerm = new Permission { Resource = "roles", Action = "delete" };

        var homeHighRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenant,
            Priority = 1,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission { Permission = viewPerm },
                new RolePermission { Permission = deletePerm },
            ],
        };
        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenant,
            AdminRoles =
            [
                new UserRole
                {
                    TenantId = homeTenant,
                    IsActive = true,
                    Role = homeHighRole,
                },
            ],
        };

        var targetScopedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenant,
            Code = "TENANT_OP",
            Priority = 50,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = viewPerm }],
        };
        var requestedTargetRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenant,
            Code = "PRIV_ROLE",
            Priority = 20,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = viewPerm }],
        };

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.TenantId.Returns(targetTenant);
        currentUser.EffectiveTenantId.Returns(targetTenant);
        currentUser.ClaimTenantId.Returns(homeTenant);
        currentUser.Roles.Returns(["TENANT_OP"]);
        currentUser.Permissions.Returns(["roles.view"]);

        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);

        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByCodeForTenantOrSystemAsync(
                "TENANT_OP",
                targetTenant,
                Arg.Any<CancellationToken>()
            )
            .Returns(targetScopedRole);
        roles
            .GetWithPermissionsAsync(targetScopedRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetScopedRole);
        roles
            .GetWithPermissionsAsync(requestedTargetRole.Id, Arg.Any<CancellationToken>())
            .Returns(requestedTargetRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [requestedTargetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await admins
            .DidNotReceive()
            .GetWithRolesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MembershipMode_ExcludesPlatformRoleCodes_EvenWhenPresentInContextRoles()
    {
        var targetTenant = Guid.NewGuid();
        var viewPerm = new Permission { Resource = "roles", Action = "view" };
        var requestedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenant,
            Priority = 80,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = viewPerm }],
        };

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.TenantId.Returns(targetTenant);
        currentUser.EffectiveTenantId.Returns(targetTenant);
        currentUser.Roles.Returns(["SUPER_ADMIN", "SYSTEM_SUPER_ADMIN", "PLATFORM_SUPER_ADMIN"]);
        currentUser.Permissions.Returns(["roles.view"]);

        var admins = Substitute.For<IUserRepository>();
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(requestedRole.Id, Arg.Any<CancellationToken>())
            .Returns(requestedRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [requestedRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await roles
            .DidNotReceive()
            .GetByCodeForTenantOrSystemAsync(
                Arg.Any<string>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ScopedPersonalAccessToken_IntersectsRolePermissionsWithPatScopes()
    {
        var viewPerm = new Permission { Resource = "roles", Action = "view" };
        var deletePerm = new Permission { Resource = "roles", Action = "delete" };
        var callerRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 5,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission { Permission = viewPerm },
                new RolePermission { Permission = deletePerm },
            ],
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 50,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = deletePerm }],
        };
        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            AdminRoles = [new UserRole { IsActive = true, Role = callerRole }],
        };

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.IsMembershipContext.Returns(false);
        currentUser.IsPersonalAccessToken.Returns(true);
        currentUser.Permissions.Returns(["roles.view"]);

        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(targetRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetRole);

        var result = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            currentUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);
    }

    [Fact]
    public async Task SystemProtectedAdminFlag_IsIgnored_ForMembershipAndPersonalAccessTokenContexts()
    {
        var permission = new Permission { Resource = "roles", Action = "delete" };
        var callerRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 5,
            IsActive = true,
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            Priority = 10,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permission }],
        };
        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            AdminRoles = [new UserRole { IsActive = true, Role = callerRole }],
        };

        var admins = Substitute.For<IUserRepository>();
        admins.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(targetRole.Id, Arg.Any<CancellationToken>())
            .Returns(targetRole);
        roles.GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>()).Returns([]);

        // Baseline: native SystemProtectedAdmin (neither membership nor PAT) is allowed.
        var nativeUser = Substitute.For<ICurrentUser>();
        nativeUser.IsSystemProtectedAdmin.Returns(true);
        nativeUser.IsMembershipContext.Returns(false);
        nativeUser.IsPersonalAccessToken.Returns(false);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(nativeUser).Should().BeTrue();

        // Membership context cannot ride SystemProtectedAdmin bypass.
        var membershipUser = Substitute.For<ICurrentUser>();
        membershipUser.Id.Returns(caller.Id);
        membershipUser.IsSystemProtectedAdmin.Returns(true);
        membershipUser.IsMembershipContext.Returns(true);
        membershipUser.IsPersonalAccessToken.Returns(false);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(membershipUser).Should().BeFalse();

        var membershipResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            membershipUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );
        membershipResult.IsFailure.Should().BeTrue();
        (
            membershipResult.Error.Code
            is ErrorCodes.PermissionEscalation
                or ErrorCodes.RoleInsufficientPriority
        )
            .Should()
            .BeTrue();

        // Personal access token cannot ride SystemProtectedAdmin bypass.
        var patUser = Substitute.For<ICurrentUser>();
        patUser.Id.Returns(caller.Id);
        patUser.IsSystemProtectedAdmin.Returns(true);
        patUser.IsMembershipContext.Returns(false);
        patUser.IsPersonalAccessToken.Returns(true);
        AccountScopePolicyHelper.IsSystemProtectedAdmin(patUser).Should().BeFalse();

        var patResult = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roles,
            admins,
            patUser,
            [targetRole],
            Substitute.For<ILocalizer>(),
            CancellationToken.None
        );
        patResult.IsFailure.Should().BeTrue();
        (
            patResult.Error.Code
            is ErrorCodes.PermissionEscalation
                or ErrorCodes.RoleInsufficientPriority
        )
            .Should()
            .BeTrue();
    }
}
