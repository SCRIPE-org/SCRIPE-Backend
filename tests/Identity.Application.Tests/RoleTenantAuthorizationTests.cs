using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.Queries.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class RoleTenantAuthorizationTests
{
    private static readonly Guid RoleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid TenantId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task RoleDetails_DeniesCallerOutsideTargetTenant()
    {
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = TenantId,
                    Code = "TENANT_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.view", TenantId).Returns(false);
        var encryption = CreateEncryption();
        var mapper = Substitute.For<AstraFlow.Mapper.IMapper>();
        var handler = new GetRoleByIdQueryHandler(
            roles,
            encryption,
            mapper,
            CreateLocalizer(),
            currentUser
        );

        var result = await handler.Handle(new GetRoleByIdQuery("role"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        mapper.DidNotReceive().Map<Identity.Application.DTOs.Role.RoleResponse>(Arg.Any<Role>());
    }

    [Fact]
    public async Task RoleAdminCount_DeniesCallerOutsideTargetTenantBeforeCounting()
    {
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByIdIgnoringFiltersAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = TenantId,
                    Code = "TENANT_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.view", TenantId).Returns(false);
        var handler = new GetRoleAdminCountQueryHandler(
            roles,
            CreateEncryption(),
            CreateLocalizer(),
            currentUser
        );

        var result = await handler.Handle(
            new GetRoleAdminCountQuery("role"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await roles.DidNotReceive().CountAdminsWithRoleAsync(RoleId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RoleList_DeniesTenantlessNonProtectedCallerFromPlatformRoles()
    {
        var roles = Substitute.For<IRoleRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermission("roles.view").Returns(true);
        var handler = new GetRolesQueryHandler(
            roles,
            CreateEncryption(),
            Substitute.For<IDataScopeService>(),
            currentUser,
            Substitute.For<AstraFlow.Mapper.IMapper>()
        );

        var result = await handler.Handle(new GetRolesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await roles
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CurrentTenantRoleList_DeniesTenantlessNonProtectedCallerFromPlatformRoles()
    {
        var roles = Substitute.For<IRoleRepository>();
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.TenantId.Returns((Guid?)null);
        currentUser.HasPermissionForTenant("roles.view", (Guid?)null).Returns(false);
        var handler = new GetCurrentTenantRolesQueryHandler(
            roles,
            currentUser,
            Substitute.For<AstraFlow.Mapper.IMapper>()
        );

        var result = await handler.Handle(new GetCurrentTenantRolesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await roles
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CreateRole_DeniesGlobalRoleToNonProtectedCaller()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.create", (Guid?)null).Returns(false);
        var handler = new CreateRoleCommandHandler(
            Substitute.For<IRoleRepository>(),
            Substitute.For<IAdminRepository>(),
            Substitute.For<ITenantRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<ITenantQuotaService>(),
            Substitute.For<IDataScopeService>(),
            currentUser,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new CreateRoleCommand("Name", "Name", "CODE", null, null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateRole_DeniesSystemRoleToNonProtectedCaller()
    {
        var roles = Substitute.For<IRoleRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        roles
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = null,
                    Code = "GLOBAL_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.update", (Guid?)null).Returns(false);
        var handler = new UpdateRoleCommandHandler(
            roles,
            Substitute.For<IAdminRepository>(),
            CreateEncryption(),
            unitOfWork,
            Substitute.For<IDataScopeService>(),
            currentUser,
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new UpdateRoleCommand("role", "Name", "Name", null, null, 1),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteRole_DeniesSystemRoleBeforeGuardianOrDelete()
    {
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = null,
                    Code = "GLOBAL_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.delete", (Guid?)null).Returns(false);
        var guardian = Substitute.For<ITenantGuardianService>();
        var handler = new DeleteRoleCommandHandler(
            roles,
            Substitute.For<IAdminRepository>(),
            CreateEncryption(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IDataScopeService>(),
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITenantQuotaService>(),
            CreateLocalizer(),
            currentUser
        );

        var result = await handler.Handle(new DeleteRoleCommand("role"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await guardian.DidNotReceive().ValidateRoleDeletion(RoleId, Arg.Any<CancellationToken>());
        roles.DidNotReceive().Delete(Arg.Any<Role>());
    }

    [Fact]
    public async Task AssignPermissions_DeniesSystemRoleBeforePermissionMutation()
    {
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetByIdAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = null,
                    Code = "GLOBAL_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.manage_permissions", (Guid?)null).Returns(false);
        var guardian = Substitute.For<ITenantGuardianService>();
        var handler = new AssignPermissionsToRoleCommandHandler(
            roles,
            Substitute.For<IPermissionRepository>(),
            Substitute.For<IRolePermissionRepository>(),
            Substitute.For<ITenantPermissionRepository>(),
            Substitute.For<IIdEncryptionService>(),
            Substitute.For<IIdentityUnitOfWork>(),
            currentUser,
            Substitute.For<IRoleAuditService>(),
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ICacheService>(),
            CreateLocalizer(),
            Substitute.For<ICustomFieldRequiredFieldsQuery>()
        );

        var result = await handler.Handle(
            new AssignPermissionsToRoleCommand(RoleId.ToString(), []),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await guardian
            .DidNotReceive()
            .ValidateRolePermissionChange(RoleId, Arg.Any<CancellationToken>());
        await roles
            .DidNotReceive()
            .RemoveAllPermissionsDirectAsync(RoleId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemovePermission_DeniesSystemRoleBeforeMutation()
    {
        var roles = Substitute.For<IRoleRepository>();
        var unitOfWork = Substitute.For<IIdentityUnitOfWork>();
        roles
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = null,
                    Code = "GLOBAL_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.manage_permissions", (Guid?)null).Returns(false);
        var handler = new RemovePermissionFromRoleCommandHandler(
            roles,
            CreateEncryption(),
            unitOfWork,
            Substitute.For<IDataScopeService>(),
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer(),
            currentUser
        );

        var result = await handler.Handle(
            new RemovePermissionFromRoleCommand("role", "permission"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CloneRole_DeniesCallerOutsideSourceTenantBeforeCreatingCopy()
    {
        var roles = Substitute.For<IRoleRepository>();
        roles
            .GetWithPermissionsAsync(RoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = RoleId,
                    TenantId = TenantId,
                    Code = "TENANT_ROLE",
                }
            );
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.HasPermissionForTenant("roles.create", TenantId).Returns(false);
        var handler = new CloneRoleCommandHandler(roles, currentUser, CreateLocalizer());

        var result = await handler.Handle(
            new CloneRoleCommand(RoleId, "Copy", "Copy", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await roles.DidNotReceive().AddAsync(Arg.Any<Role>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkDeleteAll_DeniesTenantlessNonProtectedCallerBeforeBroadQuery()
    {
        var roles = Substitute.For<IRoleRepository>();
        var handler = new BulkDeleteAllRolesCommandHandler(
            roles,
            Substitute.For<ICurrentUser>(),
            Substitute.For<IFeatureChecker>(),
            CreateLocalizer(),
            Substitute.For<IDataScopeService>()
        );

        var result = await handler.Handle(
            new BulkDeleteAllRolesCommand(
                new Identity.Application.DTOs.Role.BulkRolesFilterRequest()
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await roles
            .DidNotReceive()
            .GetPagedAsync(
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<Guid?>(),
                Arg.Any<string?>(),
                Arg.Any<IReadOnlyList<Guid>?>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>()
            );
    }

    private static IIdEncryptionService CreateEncryption()
    {
        var encryption = Substitute.For<IIdEncryptionService>();
        encryption.TryDecrypt("role").Returns(RoleId);
        encryption.TryDecrypt("permission").Returns(Guid.NewGuid());
        return encryption;
    }

    private static ILocalizer CreateLocalizer()
    {
        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        localizer[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.ArgAt<string>(0));
        localizer.NotFound(Arg.Any<string>()).Returns(ci => $"{ci.Arg<string>()} not found");
        localizer.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return localizer;
    }
}
