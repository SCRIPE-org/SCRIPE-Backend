using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class TransferAdminTenantAccessTests
{
    private static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceTenantId = Guid.Parse(
        "22222222-2222-2222-2222-222222222222"
    );
    private static readonly Guid TargetTenantId = Guid.Parse(
        "33333333-3333-3333-3333-333333333333"
    );

    [Fact]
    public async Task Transfer_DeniesTargetTenantOutsideCallerScopeBeforeLoadingTenantOrRole()
    {
        var admins = Substitute.For<IUserRepository>();
        admins
            .GetByIdIgnoreFiltersAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = AdminId,
                    TenantId = SourceTenantId,
                }
            );
        var tenants = Substitute.For<ITenantRepository>();
        var roles = Substitute.For<IRoleRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("admin").Returns(AdminId);
        encryption.TryDecrypt("target").Returns(TargetTenantId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(SourceTenantId);
        currentUser.HasPermissionForTenant("users.transfer", SourceTenantId).Returns(true);
        currentUser.HasPermissionForTenant("users.transfer", TargetTenantId).Returns(false);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("users.transfer", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)[SourceTenantId]);
        var localizer = Substitute.For<ILocalizer>();
        localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");

        var handler = new TransferUserCommandHandler(
            admins,
            tenants,
            roles,
            encryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            currentUser,
            dataScope,
            Substitute.For<ITenantGuardianService>(),
            Substitute.For<IAdminPermissionCache>(),
            localizer
        );

        var result = await handler.Handle(
            new TransferUserCommand("admin", "target", "target-role"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await tenants.DidNotReceive().GetByIdAsync(TargetTenantId, Arg.Any<CancellationToken>());
        await roles.DidNotReceive().GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Transfer_DeniesSystemSuperAdminRoleForOrdinaryTargetAdmin()
    {
        var admins = Substitute.For<IUserRepository>();
        admins
            .GetByIdIgnoreFiltersAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = AdminId,
                    TenantId = SourceTenantId,
                    IsProtected = false,
                }
            );
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(TargetTenantId, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = TargetTenantId });
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = null,
                    Code = "SYSTEM_SUPER_ADMIN",
                }
            );
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("admin").Returns(AdminId);
        encryption.TryDecrypt("target").Returns(TargetTenantId);
        encryption.TryDecrypt("role").Returns(RoleId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns(SourceTenantId);
        currentUser.HasPermissionForTenant("users.transfer", SourceTenantId).Returns(true);
        currentUser.HasPermissionForTenant("users.transfer", TargetTenantId).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("users.transfer", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)[SourceTenantId, TargetTenantId]);
        var localizer = Substitute.For<ILocalizer>();
        localizer["role.protectedRoleExclusive"].Returns("Protected role is exclusive");

        var handler = new TransferUserCommandHandler(
            admins,
            tenants,
            roles,
            encryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            currentUser,
            dataScope,
            Substitute.For<ITenantGuardianService>(),
            Substitute.For<IAdminPermissionCache>(),
            localizer
        );

        var result = await handler.Handle(
            new TransferUserCommand("admin", "target", "role"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await admins.DidNotReceive().RemoveAllRolesAsync(AdminId, Arg.Any<CancellationToken>());
        await admins
            .DidNotReceive()
            .UpdateDirectAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<bool>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Transfer_DeniesRoleAtOrAboveCallerPrivilegeBeforeWrites()
    {
        var callerId = Guid.NewGuid();
        var admins = Substitute.For<IUserRepository>();
        admins
            .GetByIdIgnoreFiltersAsync(AdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = AdminId,
                    TenantId = SourceTenantId,
                    IsProtected = false,
                }
            );
        admins
            .GetWithRolesAsync(callerId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerId,
                    UserRoles =
                    [
                        new UserRole
                        {
                            IsActive = true,
                            Role = new Role { Priority = 10 },
                        },
                    ],
                }
            );
        var tenants = Substitute.For<ITenantRepository>();
        tenants
            .GetByIdAsync(TargetTenantId, Arg.Any<CancellationToken>())
            .Returns(new Tenant { Id = TargetTenantId });
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = TargetTenantId,
                    Code = "TENANT_ADMIN",
                    Priority = 5,
                }
            );
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("admin").Returns(AdminId);
        encryption.TryDecrypt("target").Returns(TargetTenantId);
        encryption.TryDecrypt("role").Returns(RoleId);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(callerId);
        currentUser.TenantId.Returns(SourceTenantId);
        currentUser.HasPermissionForTenant("users.transfer", SourceTenantId).Returns(true);
        currentUser.HasPermissionForTenant("users.transfer", TargetTenantId).Returns(true);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("users.transfer", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>)[SourceTenantId, TargetTenantId]);

        var handler = new TransferUserCommandHandler(
            admins,
            tenants,
            roles,
            encryption,
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IAuditService>(),
            currentUser,
            dataScope,
            Substitute.For<ITenantGuardianService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ILocalizer>()
        );

        var result = await handler.Handle(
            new TransferUserCommand("admin", "target", "role"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
        await admins.DidNotReceive().RemoveAllRolesAsync(AdminId, Arg.Any<CancellationToken>());
        await admins
            .DidNotReceive()
            .UpdateDirectAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<bool>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static readonly Guid RoleId = Guid.Parse("44444444-4444-4444-4444-444444444444");
}
