using System.Text.Json;
using AstraFlow.Assertions;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Infrastructure.Database;
using Core.Infrastructure.Services;
using Identity.Application.Abstractions;
using Identity.Application.Commands.User;
using Identity.Application.Commands.CustomerAccount;
using Identity.Application.Commands.IdentityContext;
using Identity.Application.Commands.IdentityProvider;
using Identity.Application.Commands.Menu;
using Identity.Application.Commands.RecycleBin;
using Identity.Application.Commands.Role;
using Identity.Application.Commands.Tenant;
using Identity.Application.Commands.TenantDomain;
using Identity.Application.Commands.UserGroup;
using Identity.Application.DTOs.User;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.User;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace Identity.Application.Tests.Security;

/// <summary>
/// Wave-2 regression tests covering TransferProtection, Role/Permission bounds, ScopeGrants,
/// DataScopeService, AdminPermissionCache, AdminSecurityService, Cross-Tenant/RecycleBin guards,
/// UserGroup/BulkUsers isolation, and Identity repository soft-delete/delegation filters.
/// </summary>
public sealed class RbacScopeTenantMediaSecurityTests
{
    private static ILocalizer CreateLocalizer()
    {
        var loc = Substitute.For<ILocalizer>();
        loc[Arg.Any<string>()].Returns(ci => ci.ArgAt<string>(0));
        loc[Arg.Any<string>(), Arg.Any<object[]>()].Returns(ci => ci.ArgAt<string>(0));
        return loc;
    }

    private static SqlServerIdentityDbContext CreateInMemoryIdentityDb(
        ICurrentUser? currentUser = null
    )
    {
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseInMemoryDatabase($"identity-sec-{Guid.NewGuid()}")
            .Options;
        return new SqlServerIdentityDbContext(options, new DatabaseOptions(), currentUser);
    }

    [Fact]
    public async Task TransferProtection_RejectsNonOwnerNonProtectedCaller_EvenIfHoldingAdminsUpdate()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var fromAdminId = Guid.NewGuid();
        var toAdminId = Guid.NewGuid();

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetProtectedAdminAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = fromAdminId,
                    Username = "owner",
                    Email = "owner@test.com",
                    TenantId = tenantId,
                    IsProtected = true,
                    IsActive = true,
                }
            );
        adminRepo
            .GetByIdIgnoreFiltersAsync(toAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = toAdminId,
                    Username = "attacker",
                    Email = "attacker@test.com",
                    TenantId = tenantId,
                    IsActive = true,
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-to").Returns(toAdminId);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(callerId)
            .WithPermissions("admins.update", "admins.assign_roles");

        var handler = new TransferProtectionCommandHandler(
            adminRepo,
            Substitute.For<IRoleRepository>(),
            Substitute.For<ITenantGuardianService>(),
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            caller,
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer()
        );

        var result = await handler.Handle(
            new TransferProtectionCommand("enc-to"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task UpdateRole_AndDeleteRole_RejectHigherPriorityAndPrivilegedFallback()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var fallbackId = Guid.NewGuid();

        var existingRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "HighRole",
            NameAr = "HighRole",
            Code = "HIGH_ROLE",
            Priority = 1,
        };
        var fallbackSuperRole = new Role
        {
            Id = fallbackId,
            TenantId = tenantId,
            NameEn = "Super",
            NameAr = "Super",
            Code = "SUPER_ADMIN",
            Priority = 0,
            IsTenantSuperAdmin = true,
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns((Role?)null);
        roleRepo
            .GetByIdIgnoringFiltersAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(existingRole);
        roleRepo
            .GetByIdIgnoringFiltersAsync(fallbackId, Arg.Any<CancellationToken>())
            .Returns(fallbackSuperRole);
        roleRepo.CountAdminsWithRoleAsync(roleId, Arg.Any<CancellationToken>()).Returns(2);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetWithRolesAsync(callerId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = callerId,
                    Username = "caller",
                    Email = "caller@test.com",
                    TenantId = tenantId,
                    AdminRoles =
                    [
                        new UserRole
                        {
                            AdminId = callerId,
                            RoleId = Guid.NewGuid(),
                            TenantId = tenantId,
                            IsActive = true,
                            Role = new Role
                            {
                                NameEn = "Mid",
                                NameAr = "Mid",
                                Code = "MID",
                                Priority = 10,
                            },
                        },
                    ],
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-role").Returns(roleId);
        idEncryption.TryDecrypt("enc-fallback").Returns(fallbackId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(callerId)
            .WithPermissions("roles.update", "roles.delete", "admins.assign_roles");

        var updateHandler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            caller,
            CreateLocalizer()
        );
        var updateResult = await updateHandler.Handle(
            new UpdateRoleCommand("enc-role", "New", "New", null, null, 20),
            CancellationToken.None
        );
        updateResult.IsSuccess.Should().BeFalse();
        updateResult.Error.Type.Should().Be(ErrorType.Forbidden);

        var deletableRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Low",
            NameAr = "Low",
            Code = "LOW",
            Priority = 20,
            IsDeletable = true,
        };
        roleRepo
            .GetByIdIgnoringFiltersAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(deletableRole);
        var guardian = Substitute.For<ITenantGuardianService>();
        guardian
            .ValidateRoleDeletion(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        var deleteHandler = new DeleteRoleCommandHandler(
            roleRepo,
            adminRepo,
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITenantQuotaService>(),
            CreateLocalizer(),
            caller
        );

        var deleteResult = await deleteHandler.Handle(
            new DeleteRoleCommand("enc-role", "enc-fallback"),
            CancellationToken.None
        );
        deleteResult.IsSuccess.Should().BeFalse();
        deleteResult.Error.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task RemovePermissionFromRole_AndCloneRole_EnforceLockedAndPriorityQuotaBounds()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var lockedRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Locked",
            NameAr = "Locked",
            Code = "LOCKED",
            IsPermissionLocked = true,
            Priority = 20,
            RolePermissions =
            [
                new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = permId,
                    Permission = new Permission
                    {
                        Id = permId,
                        Resource = "bookings",
                        Action = "view",
                    },
                },
            ],
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(lockedRole);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-role").Returns(roleId);
        idEncryption.TryDecrypt("enc-perm").Returns(permId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(callerId)
            .WithPermissions("roles.update", "roles.create");

        var removePermHandler = new RemovePermissionFromRoleCommandHandler(
            roleRepo,
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            Substitute.For<IAdminPermissionCache>(),
            CreateLocalizer(),
            caller,
            Substitute.For<ITenantGuardianService>(),
            Substitute.For<IUserRepository>()
        );
        var removeResult = await removePermHandler.Handle(
            new RemovePermissionFromRoleCommand("enc-role", "enc-perm"),
            CancellationToken.None
        );
        removeResult.IsSuccess.Should().BeFalse();

        // CloneRole enforces quota denial before cloning
        var quotaService = Substitute.For<ITenantQuotaService>();
        quotaService
            .CanCreateRoleAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(Result.Failure(Error.Validation("quota", "Role quota reached")));
        var sourceRole = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "Src",
            NameAr = "Src",
            Code = "SRC",
            Priority = 5,
            RolePermissions = [],
        };
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(sourceRole);

        var cloneHandler = new CloneRoleCommandHandler(
            roleRepo,
            caller,
            CreateLocalizer(),
            Substitute.For<IUserRepository>(),
            quotaService,
            dataScope
        );
        var cloneResult = await cloneHandler.Handle(
            new CloneRoleCommand(roleId, "Clone", "Clone", null, null),
            CancellationToken.None
        );
        cloneResult.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task GrantScopedAccess_AndDataScopeService_BlockSelfGrantAndPlatformElevation()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var permRepo = Substitute.For<IPermissionRepository>();
        permRepo
            .GetByCodeAsync("bookings", "view", Arg.Any<CancellationToken>())
            .Returns(
                new Permission
                {
                    Id = permId,
                    Resource = "bookings",
                    Action = "view",
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-self").Returns(callerId);
        idEncryption.TryDecrypt("enc-foreign").Returns(targetAdminId);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetByIdIgnoreFiltersAsync(targetAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = targetAdminId,
                    Username = "foreign",
                    Email = "foreign@test.com",
                    TenantId = tenantB,
                    IsActive = true,
                }
            );

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantA)
            .WithId(callerId)
            .WithPermissions("admins.update", "bookings.view");

        var grantHandler = new GrantScopedAccessCommandHandler(
            Substitute.For<IScopeGrantRepository>(),
            permRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            caller,
            idEncryption,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<IPublisher>(),
            CreateLocalizer(),
            adminRepo,
            dataScope
        );

        var selfGrant = await grantHandler.Handle(
            new GrantScopedAccessCommand(
                "enc-self",
                "bookings",
                "view",
                "own_tenant",
                "test",
                null
            ),
            CancellationToken.None
        );
        selfGrant.IsSuccess.Should().BeFalse();
        selfGrant.Error.Type.Should().Be(ErrorType.Forbidden);

        var crossTenantGrant = await grantHandler.Handle(
            new GrantScopedAccessCommand(
                "enc-foreign",
                "bookings",
                "view",
                "own_tenant",
                "test",
                null
            ),
            CancellationToken.None
        );
        crossTenantGrant.IsSuccess.Should().BeFalse();
        crossTenantGrant.Error.Type.Should().Be(ErrorType.NotFound);

        // DataScopeService must reject ScopeGrant when caller does not hold the permission
        // and must return false for CanAccessScope(OwnTenant) on tenantless non-protected callers.
        var tenantlessNonProtected = FakeCurrentUser.Authenticated().WithId(callerId);
        var grantResolver = Substitute.For<IScopeGrantResolver>();
        grantResolver
            .GetActiveGrantAsync(callerId, "bookings.view", Arg.Any<CancellationToken>())
            .Returns(new ActiveScopeGrant(DataScope.AllTenants, DateTime.UtcNow.AddHours(1)));

        var realDataScope = new DataScopeService(tenantlessNonProtected, null, grantResolver);
        var scope = await realDataScope.GetEffectiveScopeAsync("bookings.view");
        scope.Should().NotBe(DataScope.AllTenants);
        realDataScope.CanAccessScope(DataScope.OwnTenant).Should().BeFalse();
    }

    [Fact]
    public async Task CrossTenantAndTenantlessGuards_FailClosedAcrossQueriesRecycleBinSettingsAndMenus()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var foreignAdminId = Guid.NewGuid();
        var foreignRoleId = Guid.NewGuid();

        // 1. GetAdminRoles fails closed when accessibleTenantIds is empty
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetWithRolesAsync(foreignAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = foreignAdminId,
                    Username = "fa",
                    Email = "fa@test.com",
                    TenantId = tenantB,
                    AdminRoles =
                    [
                        new UserRole
                        {
                            AdminId = foreignAdminId,
                            RoleId = foreignRoleId,
                            TenantId = tenantB,
                            IsActive = true,
                            Role = new Role
                            {
                                Id = foreignRoleId,
                                NameEn = "R",
                                NameAr = "R",
                                Code = "R",
                            },
                        },
                    ],
                }
            );

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-fa").Returns(foreignAdminId);
        var emptyScope = Substitute.For<IDataScopeService>();
        emptyScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Guid>());

        var getRolesHandler = new GetUserRolesQueryHandler(
            adminRepo,
            idEncryption,
            emptyScope,
            Substitute.For<IMapper>(),
            CreateLocalizer()
        );
        var getRolesResult = await getRolesHandler.Handle(
            new GetUserRolesQuery("enc-fa"),
            CancellationToken.None
        );
        getRolesResult.IsSuccess.Should().BeFalse();
        getRolesResult.Error.Type.Should().Be(ErrorType.NotFound);

        // 2. IdentityProviderScope rejects tenantless non-protected callers for cross-tenant targets
        var nonProtectedPlatform = FakeCurrentUser.Authenticated().WithId(callerId);
        IdentityProviderScope.IsPlatformPrincipal(nonProtectedPlatform).Should().BeFalse();
        IdentityProviderScope.Resolve(nonProtectedPlatform, tenantB).Allowed.Should().BeFalse();
        IdentityProviderScope.Resolve(nonProtectedPlatform, null).Allowed.Should().BeFalse();

        // 3. ToggleSafeMode rejects non-protected admin
        var tenantlessCaller = FakeCurrentUser
            .Authenticated()
            .WithId(callerId)
            .WithPermissions("system_settings.update", "tenants.update");
        var safeModeHandler = new ToggleSafeModeCommandHandler(
            Substitute.For<ITenantRepository>(),
            Substitute.For<ICustomizationRepository>(),
            idEncryption,
            Substitute.For<IIdentityUnitOfWork>(),
            tenantlessCaller,
            CreateLocalizer()
        );
        var safeModeResult = await safeModeHandler.Handle(
            new ToggleSafeModeCommand("enc-fa", true),
            CancellationToken.None
        );
        safeModeResult.IsSuccess.Should().BeFalse();
        safeModeResult.Error.Type.Should().Be(ErrorType.Forbidden);

        // 4. RestoreDeletedItem blocks tenant entity restore unless IsSystemProtectedAdmin
        var restoreHandler = new RestoreDeletedItemCommandHandler(
            Substitute.For<IRecycleBinRepository>(),
            idEncryption,
            Substitute.For<IAdminPermissionCache>(),
            tenantlessCaller,
            CreateLocalizer(),
            emptyScope
        );
        var restoreTenant = await restoreHandler.Handle(
            new RestoreDeletedItemCommand("Tenant", "enc-fa"),
            CancellationToken.None
        );
        restoreTenant.IsSuccess.Should().BeFalse();
        restoreTenant.Error.Type.Should().Be(ErrorType.Forbidden);

        // 5. SetRoleMenuVisibility blocks cross-tenant or system role mutation
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetByIdIgnoringFiltersAsync(foreignRoleId, Arg.Any<CancellationToken>())
            .Returns(
                new Role
                {
                    Id = foreignRoleId,
                    TenantId = tenantB,
                    NameEn = "Sys",
                    NameAr = "Sys",
                    Code = "SYS",
                    IsSystem = true,
                }
            );
        var menuCaller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantA)
            .WithId(callerId)
            .WithPermissions("menus.update", "roles.update");
        var menuHandler = new SetRoleMenuVisibilityCommandHandler(
            Substitute.For<IRoleMenuItemRepository>(),
            roleRepo,
            menuCaller,
            emptyScope,
            CreateLocalizer()
        );
        var menuResult = await menuHandler.Handle(
            new SetRoleMenuVisibilityCommand(foreignRoleId, Guid.NewGuid(), true),
            CancellationToken.None
        );
        menuResult.IsSuccess.Should().BeFalse();
        menuResult.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task UserGroupAndBulkUsers_BlockSelfRemovalOfRestrictionGroupAndEmptyBulkIds()
    {
        var tenantId = Guid.NewGuid();
        var callerId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        var group = new UserGroup
        {
            Id = groupId,
            TenantId = tenantId,
            NameEn = "Restricted",
            NameAr = "Restricted",
            Code = "RESTRICTED",
            UserGroupRestrictions =
            [
                new UserGroupRestriction
                {
                    UserGroupId = groupId,
                    PermissionCode = "admins",
                    RestrictedFieldsJson = "[\"salary\"]",
                },
            ],
        };

        var groupRepo = Substitute.For<IUserGroupRepository>();
        groupRepo.GetByIdAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        groupRepo.GetByIdWithDetailsAsync(groupId, Arg.Any<CancellationToken>()).Returns(group);
        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo
            .GetExistingIdsIgnoreFiltersAsync(
                Arg.Any<IReadOnlyCollection<Guid>>(),
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([callerId]);
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-group").Returns(groupId);
        idEncryption.TryDecrypt("enc-self").Returns(callerId);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithId(callerId)
            .WithPermissions("user_groups.update", "customer-accounts.delete");

        var removeMemberHandler = new RemoveMemberFromGroupCommandHandler(
            groupRepo,
            adminRepo,
            caller,
            idEncryption,
            CreateLocalizer(),
            Substitute.For<IAdminPermissionCache>()
        );

        var selfRemoval = await removeMemberHandler.Handle(
            new RemoveMemberFromGroupCommand("enc-group", "enc-self"),
            CancellationToken.None
        );
        selfRemoval.IsSuccess.Should().BeFalse();
        selfRemoval.Error.Type.Should().Be(ErrorType.Forbidden);

        // BulkDeleteUsers rejects empty non-null Id list cleanly without deleting users
        var userRepo = Substitute.For<ICustomerAccountRepository>();
        var featureChecker = Substitute.For<IFeatureChecker>();
        featureChecker
            .IsEnabledAsync(
                tenantId,
                "Identity.BulkOperations.Enabled",
                Arg.Any<CancellationToken>()
            )
            .Returns(true);
        var bulkDeleteHandler = new BulkDeleteCustomerAccountsCommandHandler(
            userRepo,
            Substitute.For<IUserRepository>(),
            Substitute.For<ITenantRepository>(),
            caller,
            CreateLocalizer(),
            Substitute.For<IDataScopeService>(),
            featureChecker
        );

        var emptyResult = await bulkDeleteHandler.Handle(
            new BulkDeleteCustomerAccountsCommand(Array.Empty<Guid>()),
            CancellationToken.None
        );
        emptyResult.IsSuccess.Should().BeTrue();
        emptyResult.Value.Should().Be(0);
        await userRepo
            .DidNotReceiveWithAnyArgs()
            .BulkDeleteAsync(default!, default, default, default, default);
    }

    [Fact]
    public async Task AdminSecurityService_AndAdminPermissionCache_IntersectTenantEntitlementsAndDeactivation()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var allowedPermId = Guid.NewGuid();
        var disallowedPermId = Guid.NewGuid();

        await using var db = CreateInMemoryIdentityDb();

        var tenant = new Tenant
        {
            Id = tenantId,
            Name = "ActiveClub",
            Code = "ACTIVE_CLUB",
            IsActive = true,
            IsSuspended = false,
            TenantPermissions =
            [
                new TenantPermission
                {
                    TenantId = tenantId,
                    PermissionId = allowedPermId,
                    IsActive = true,
                    Permission = new Permission
                    {
                        Id = allowedPermId,
                        Resource = "bookings",
                        Action = "view",
                    },
                },
            ],
        };
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Staff",
            NameAr = "Staff",
            Code = "STAFF",
            Priority = 10,
            RolePermissions =
            [
                new RolePermission
                {
                    PermissionId = allowedPermId,
                    ScopeOverride = "own_tenant",
                    Permission = new Permission
                    {
                        Id = allowedPermId,
                        Resource = "bookings",
                        Action = "view",
                    },
                },
                new RolePermission
                {
                    PermissionId = disallowedPermId,
                    ScopeOverride = "own_tenant",
                    Permission = new Permission
                    {
                        Id = disallowedPermId,
                        Resource = "finance",
                        Action = "manage",
                    },
                },
            ],
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "active-staff",
            Email = "staff@test.com",
            TenantId = tenantId,
            Tenant = tenant,
            IsActive = true,
            AdminRoles =
            [
                new UserRole
                {
                    AdminId = adminId,
                    RoleId = role.Id,
                    TenantId = tenantId,
                    IsActive = true,
                    Role = role,
                },
            ],
            ActiveDelegatedPermissions = ["bookings.view", "finance.manage"],
            NearestDelegationBoundaryUtc = DateTime.UtcNow.AddMinutes(30),
        };

        var securityService = new AdminSecurityService();
        var model = securityService.ExtractTokenData(admin);
        model.Permissions.Should().Contain("bookings.view");
        model.Permissions.Should().NotContain("finance.manage");

        // AdminPermissionCache must return empty permissions when tenant is suspended/inactive
        var suspendedTenant = new Tenant
        {
            Id = Guid.NewGuid(),
            Name = "Suspended",
            Code = "SUSP",
            IsActive = false,
            IsSuspended = true,
        };
        var suspendedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "susp",
            Email = "susp@test.com",
            TenantId = suspendedTenant.Id,
            Tenant = suspendedTenant,
            IsActive = true,
        };

        var repoMock = Substitute.For<IUserRepository>();
        repoMock
            .GetWithRolesAsync(suspendedAdmin.Id, Arg.Any<CancellationToken>())
            .Returns(suspendedAdmin);

        var sp = new ServiceCollection()
            .AddScoped(_ => repoMock)
            .AddScoped<IAdminSecurityService>(_ => securityService)
            .BuildServiceProvider();
        var memCache = new MemoryCache(new MemoryCacheOptions());
        var cache = new AdminPermissionCache(
            memCache,
            sp,
            NullLogger<AdminPermissionCache>.Instance
        );

        var cachedPerms = await cache.GetPermissionsAsync(suspendedAdmin.Id);
        cachedPerms.Should().BeEmpty();
    }

    [Fact]
    public async Task Repositories_ExcludeSoftDeletedRecordsFromRoleGraphAndUsers()
    {
        var tenantId = Guid.NewGuid();
        await using var db = CreateInMemoryIdentityDb();

        var deletedAdmin = new global::Identity.Domain.Entities.User
        {
            Id = Guid.NewGuid(),
            Username = "deleted-admin",
            Email = "del@test.com",
            PasswordHash = "hash",
            TenantId = tenantId,
            IsDeleted = true,
            IsActive = true,
        };
        var deletedUser = new CustomerAccount
        {
            Id = Guid.NewGuid(),
            Username = "deleted-user",
            Email = "deluser@test.com",
            PasswordHash = "hash",
            TenantId = tenantId,
            IsDeleted = true,
            IsActive = true,
        };
        db.Users.Add(deletedAdmin);
        db.CustomerAccounts.Add(deletedUser);
        await db.SaveChangesAsync();

        var adminRepo = new UserRepository(db, FakeCurrentUser.SystemProtectedAdmin());
        var userRepo = new CustomerAccountRepository(db);

        (await adminRepo.GetWithRolesAsync(deletedAdmin.Id)).Should().BeNull();
        (await userRepo.GetByIdIgnoreFiltersAsync(deletedUser.Id)).Should().BeNull();
        (await userRepo.UsernameExistsAsync("deleted-user")).Should().BeFalse();
        (await userRepo.EmailExistsAsync("deluser@test.com")).Should().BeFalse();
    }
}
