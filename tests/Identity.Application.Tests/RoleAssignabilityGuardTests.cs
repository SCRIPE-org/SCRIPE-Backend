using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands;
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
        var caller = new Admin
        {
            Id = Guid.NewGuid(),
            AdminRoles =
            [
                new AdminRole
                {
                    IsActive = true,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(-1),
                    Role = expiredRole,
                },
                new AdminRole { IsActive = true, Role = activeRole },
            ],
        };
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        var admins = Substitute.For<IAdminRepository>();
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
}
