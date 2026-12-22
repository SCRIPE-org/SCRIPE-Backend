using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class AdminRoleMutationScopeGuardTests
{
    [Fact]
    public void CanMutateRoleTenant_ShouldAllowAccessibleTenantWithinPermissionScope()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.CanAccessTenant(tenantId).Returns(true);

        AdminMutationScopeGuard
            .CanMutateRoleTenant(currentUser, tenantId, [tenantId])
            .Should()
            .BeTrue();
    }

    [Fact]
    public void CanMutateRoleTenant_ShouldDenyForeignTenantEvenWithUnrestrictedPermissionScope()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.CanAccessTenant(tenantId).Returns(false);

        AdminMutationScopeGuard.CanMutateRoleTenant(currentUser, tenantId, null).Should().BeFalse();
    }

    [Fact]
    public void CanMutateRoleTenant_ShouldDenyTenantOutsideFinitePermissionScope()
    {
        var accessibleTenant = Guid.NewGuid();
        var foreignTenant = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.CanAccessTenant(foreignTenant).Returns(true);

        AdminMutationScopeGuard
            .CanMutateRoleTenant(currentUser, foreignTenant, [accessibleTenant])
            .Should()
            .BeFalse();
    }

    [Fact]
    public void CanMutateRoleTenant_ShouldDenyGlobalRoleScopeToTenantUser()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.CanAccessTenant((Guid?)null).Returns(false);

        AdminMutationScopeGuard.CanMutateRoleTenant(currentUser, null, null).Should().BeFalse();
    }

    [Fact]
    public async Task AssignRole_ShouldDenyTenantOutsidePermissionScopeBeforeSaving()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(tenantA);
        currentUser.IsSystemProtectedAdmin.Returns(false);
        currentUser.CanAccessTenant(tenantB).Returns(true);

        var target = new global::Identity.Domain.Entities.User
        {
            Id = targetId,
            Username = "target",
            Email = "target@example.test",
            TenantId = tenantA,
        };
        var callerRole = new Role { Id = Guid.NewGuid(), Priority = 1 };
        var caller = new global::Identity.Domain.Entities.User
        {
            Id = callerId,
            Username = "caller",
            Email = "caller@example.test",
            TenantId = tenantA,
            AdminRoles = [new UserRole { Role = callerRole, IsActive = true }],
        };
        var role = new Role { Id = roleId, Priority = 10 };

        var adminRepository = Substitute.For<IUserRepository>();
        adminRepository.GetByIdAsync(targetId, Arg.Any<CancellationToken>()).Returns(target);
        adminRepository.GetWithRolesAsync(callerId, Arg.Any<CancellationToken>()).Returns(caller);
        var roleRepository = Substitute.For<IRoleRepository>();
        roleRepository.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        roleRepository.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        var tenantRepository = Substitute.For<ITenantRepository>();
        tenantRepository
            .GetByIdAsync(tenantB, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = tenantB });
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("admins.assign_roles", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>?>([tenantA]));
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("target").Returns(targetId);
        encryption.TryDecrypt("role").Returns(roleId);
        encryption.TryDecrypt("tenant-b").Returns(tenantB);

        var handler = new AssignRoleToUserCommandHandler(
            adminRepository,
            roleRepository,
            tenantRepository,
            encryption,
            currentUser,
            dataScope,
            unitOfWork,
            Substitute.For<IRoleAuditService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new AssignRoleToUserCommand("target", "role", "tenant-b"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
