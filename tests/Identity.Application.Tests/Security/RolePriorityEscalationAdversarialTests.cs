using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Commands;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Adversarial tests proving <see cref="RoleAssignabilityGuard"/> refuses higher-priority,
/// equal-priority, permission-superset, and PAT/Membership protected-bypass escalation attempts.
/// </summary>
public sealed class RolePriorityEscalationAdversarialTests
{
    [Fact]
    public async Task PriorityAndPrivilegeEscalation_RoleAssignabilityGuard_RefusesHigherEqualSupersetAndPatMembership()
    {
        var tenantId = Guid.NewGuid();
        var permCrm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
        };
        var permRefund = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "finance.refunds",
            Action = "approve",
        };

        var callerRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "T_SCRIPE_CRM_MANAGER",
            Priority = 40,
            TenantId = tenantId,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permCrm }],
        };
        var higherPriorityRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "T_SCRIPE_IT_SEC",
            Priority = 20,
            TenantId = tenantId,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permCrm }],
        };
        var equalPriorityRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "T_SCRIPE_PEER",
            Priority = 40,
            TenantId = tenantId,
            IsActive = true,
            RolePermissions = [new RolePermission { Permission = permCrm }],
        };
        var lowerPrioritySupersetRole = new Role
        {
            Id = Guid.NewGuid(),
            Code = "T_SCRIPE_FIN_CTRL",
            Priority = 42,
            TenantId = tenantId,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission { Permission = permCrm },
                new RolePermission { Permission = permRefund },
            ],
        };

        var caller = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            AdminRoles = [new UserRole { IsActive = true, Role = callerRole }],
        };

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(higherPriorityRole.Id, Arg.Any<CancellationToken>())
            .Returns(higherPriorityRole);
        roleRepo
            .GetWithPermissionsAsync(equalPriorityRole.Id, Arg.Any<CancellationToken>())
            .Returns(equalPriorityRole);
        roleRepo
            .GetWithPermissionsAsync(lowerPrioritySupersetRole.Id, Arg.Any<CancellationToken>())
            .Returns(lowerPrioritySupersetRole);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(caller.Id);
        currentUser.TenantId.Returns(tenantId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        // 1. Higher-priority role (20 < 40) -> RoleInsufficientPriority
        var higherRes = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roleRepo,
            adminRepo,
            currentUser,
            [higherPriorityRole],
            localizer,
            CancellationToken.None
        );
        higherRes.IsFailure.Should().BeTrue();
        higherRes.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);

        // 2. Equal-priority peer role (40 == 40) -> RoleInsufficientPriority
        var equalRes = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roleRepo,
            adminRepo,
            currentUser,
            [equalPriorityRole],
            localizer,
            CancellationToken.None
        );
        equalRes.IsFailure.Should().BeTrue();
        equalRes.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);

        // 3. Lower-priority role (42 > 40) holding permission caller lacks -> PermissionEscalation
        var supersetRes = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roleRepo,
            adminRepo,
            currentUser,
            [lowerPrioritySupersetRole],
            localizer,
            CancellationToken.None
        );
        supersetRes.IsFailure.Should().BeTrue();
        supersetRes.Error.Code.Should().Be(ErrorCodes.PermissionEscalation);

        // 4. Protected admin under PAT cannot bypass priority/permission checks
        var protectedPat = Substitute.For<ICurrentUser>();
        protectedPat.Id.Returns(caller.Id);
        protectedPat.TenantId.Returns(tenantId);
        protectedPat.EffectiveTenantId.Returns(tenantId);
        protectedPat.IsSystemProtectedAdmin.Returns(true);
        protectedPat.IsPersonalAccessToken.Returns(true);
        protectedPat.Permissions.Returns(new HashSet<string>(["crm.leads.view"]));

        var patRes = await RoleAssignabilityGuard.ValidateAgainstCallerPrivilegeAsync(
            roleRepo,
            adminRepo,
            protectedPat,
            [higherPriorityRole],
            localizer,
            CancellationToken.None
        );
        patRes.IsFailure.Should().BeTrue();
        patRes.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
    }
}
