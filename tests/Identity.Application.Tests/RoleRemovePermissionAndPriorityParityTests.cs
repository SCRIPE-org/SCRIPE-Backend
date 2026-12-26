using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Behaviors;
using Identity.Application.Commands.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Events;
using Identity.Domain.Interfaces;
using NSubstitute;
using AdminEntity = Identity.Domain.Entities.User;
using RoleEntity = Identity.Domain.Entities.Role;

namespace Identity.Application.Tests;

/// <summary>
/// Verifies <see cref="RemovePermissionFromRoleCommand"/> Sudo elevation, fail-closed encrypted IDs,
/// audit logging, and cache/navigation invalidation parity alongside strict priority inequality
/// enforcement in <see cref="RolePriorityPolicyHelper.ValidateRequestedPriorityAsync"/>.
/// </summary>
public sealed class RoleRemovePermissionAndPriorityParityTests
{
    private static readonly Guid TenantId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid CallerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        return l;
    }

    [Fact]
    public void RemovePermissionFromRoleCommand_RequiresStrictSovereignSudoStepUp()
    {
        var command = new RemovePermissionFromRoleCommand("role-1", "perm-1")
        {
            StepUpToken = "sudo-ticket-xyz",
        };

        command.Should().BeAssignableTo<ISovereignSudoProtectedCommand>();
        var sudoProtected = (ISovereignSudoProtectedCommand)command;
        sudoProtected.EnforceStrictStepUp.Should().BeTrue();
        sudoProtected.StepUpToken.Should().Be("sudo-ticket-xyz");
    }

    [Fact]
    public async Task RemovePermissionFromRoleHandler_RejectsRawGuid_WhenDecryptionFails()
    {
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt(Arg.Any<string>()).Returns((Guid?)null);

        var handler = new RemovePermissionFromRoleCommandHandler(
            roleRepo,
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IDataScopeService>(),
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer(),
            Substitute.For<ICurrentUser>()
        );

        var result = await handler.Handle(
            new RemovePermissionFromRoleCommand(roleId.ToString(), permissionId.ToString()),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await roleRepo
            .DidNotReceive()
            .GetWithPermissionsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemovePermissionFromRoleHandler_AcceptsEncryptedIds_LogsAudit_AndInvalidatesCachesAndNavigation()
    {
        var roleId = Guid.NewGuid();
        var permissionId = Guid.NewGuid();

        var role = new RoleEntity
        {
            Id = roleId,
            TenantId = TenantId,
            Code = "CUSTOM_ROLE",
            NameEn = "Custom Role",
            NameAr = "دور مخصص",
            Priority = 50,
            IsActive = true,
            RolePermissions = [new RolePermission { RoleId = roleId, PermissionId = permissionId }],
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-role-id").Returns(roleId);
        idEncryption.TryDecrypt("enc-perm-id").Returns(permissionId);

        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.manage_permissions", Arg.Any<CancellationToken>())
            .Returns((List<Guid>?)null);

        var permCache = Substitute.For<IAdminPermissionCache>();
        var roleAudit = Substitute.For<IRoleAuditService>();
        var cacheService = Substitute.For<ICacheService>();
        var navStamp = Substitute.For<INavigationCacheStampService>();

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.IsSystemProtectedAdmin.Returns(true);
        currentUser.HasPermissionForTenant("roles.manage_permissions", TenantId).Returns(true);

        var handler = new RemovePermissionFromRoleCommandHandler(
            roleRepo,
            idEncryption,
            uow,
            dataScope,
            permCache,
            CreateLocalizer(),
            currentUser,
            guardianService: null,
            adminRepository: null,
            roleAuditService: roleAudit,
            cacheService: cacheService,
            navCacheStampService: navStamp
        );

        var result = await handler.Handle(
            new RemovePermissionFromRoleCommand("enc-role-id", "enc-perm-id"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        role.RolePermissions.Should().BeEmpty();
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await roleAudit
            .Received(1)
            .LogPermissionsChangeAsync(
                Arg.Is<RolePermissionsAuditEvent>(e =>
                    e.RoleId == roleId
                    && e.AddedPermissionIds.Count == 0
                    && e.RemovedPermissionIds.Count == 1
                    && e.RemovedPermissionIds[0] == permissionId
                    && e.ModifiedBy == CallerId
                ),
                Arg.Any<CancellationToken>()
            );
        permCache.Received(1).InvalidateByRole(roleId);
        await cacheService
            .Received(1)
            .RemoveByPrefixAsync($"t={TenantId:N}:Roles:", Arg.Any<CancellationToken>());
        await cacheService
            .Received(1)
            .RemoveByPrefixAsync($"t={TenantId:N}:Permissions:", Arg.Any<CancellationToken>());
        await navStamp.Received(1).BumpTenantAsync(TenantId, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(50, 50, false)]
    [InlineData(50, 49, false)]
    [InlineData(50, 51, true)]
    [InlineData(0, 1, true)]
    [InlineData(0, 0, false)]
    public async Task ValidateRequestedPriorityAsync_EnforcesStrictLowerAuthorityParity(
        int callerMinPriority,
        int requestedPriority,
        bool expectedSuccess
    )
    {
        var adminRepo = Substitute.For<IUserRepository>();
        var roleRepo = Substitute.For<IRoleRepository>();
        var caller = new AdminEntity
        {
            Id = CallerId,
            TenantId = TenantId,
            Username = "delegator",
            Email = "delegator@scripe.test",
            UserRoles =
            [
                new UserRole
                {
                    Id = Guid.NewGuid(),
                    UserId = CallerId,
                    TenantId = TenantId,
                    IsActive = true,
                    Role = new RoleEntity
                    {
                        Id = Guid.NewGuid(),
                        TenantId = TenantId,
                        Priority = callerMinPriority,
                        IsActive = true,
                    },
                },
            ],
        };
        adminRepo.GetWithRolesAsync(CallerId, Arg.Any<CancellationToken>()).Returns(caller);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(CallerId);
        currentUser.TenantId.Returns(TenantId);
        currentUser.EffectiveTenantId.Returns(TenantId);
        currentUser.IsSystemProtectedAdmin.Returns(false);

        object? capturedArgs = null;
        var localizer = CreateLocalizer();
        localizer["role.insufficientPriority", Arg.Any<object>()]
            .Returns(ci =>
            {
                capturedArgs = ci.ArgAt<object>(1);
                return "role.insufficientPriority";
            });

        var result = await RolePriorityPolicyHelper.ValidateRequestedPriorityAsync(
            adminRepo,
            roleRepo,
            currentUser,
            requestedPriority,
            existingRolePriority: null,
            localizer,
            CancellationToken.None
        );

        result.IsSuccess.Should().Be(expectedSuccess);
        if (!expectedSuccess)
        {
            result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
            capturedArgs.Should().NotBeNull();
            var minPriorityProp = capturedArgs!.GetType().GetProperty("minPriority");
            minPriorityProp.Should().NotBeNull();
            var expectedMin = requestedPriority <= 0 ? 1 : callerMinPriority + 1;
            minPriorityProp!.GetValue(capturedArgs).Should().Be(expectedMin);
        }
    }
}
