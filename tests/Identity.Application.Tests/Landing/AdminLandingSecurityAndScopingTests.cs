using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Admin;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Admin;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Models;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Identity.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Admin landing security, OWASP oracle elimination, diagnostic scoping, drill-down immunity,
/// single-query role summary loading, and static catalog memory cache tests.
/// </summary>
public sealed class AdminLandingSecurityAndScopingTests
{
    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.Arg<string>()}");
        l.Entity(Arg.Any<string>()).Returns(ci => ci.Arg<string>());
        return l;
    }

    [Fact]
    public async Task UpdateRole_CrossTenantOrPlatformStaleRowVersion_ReturnsNotFoundInsteadOfConflictOracle()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var foreignRoleId = Guid.NewGuid();
        var platformRoleId = Guid.NewGuid();

        var foreignRole = new Role
        {
            Id = foreignRoleId,
            TenantId = tenantB,
            NameEn = "Foreign",
            NameAr = "أجنبي",
            Code = "FOREIGN",
            Priority = 10,
        };
        var platformRole = new Role
        {
            Id = platformRoleId,
            TenantId = null,
            NameEn = "Platform",
            NameAr = "منصة",
            Code = "PLATFORM",
            Priority = 10,
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var dataScope = Substitute.For<IDataScopeService>();

        encryption.TryDecrypt("enc-foreign").Returns(foreignRoleId);
        encryption.TryDecrypt("enc-platform").Returns(platformRoleId);
        roleRepo.GetByIdAsync(foreignRoleId, Arg.Any<CancellationToken>()).Returns(foreignRole);
        roleRepo.GetByIdAsync(platformRoleId, Arg.Any<CancellationToken>()).Returns(platformRole);
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantA]);

        var callerId = Guid.NewGuid();
        var tenantCaller = FakeCurrentUser
            .Authenticated()
            .WithId(callerId)
            .ForTenant(tenantA)
            .WithPermissions("roles.update");

        var handler = new UpdateRoleCommandHandler(
            roleRepo,
            adminRepo,
            encryption,
            uow,
            dataScope,
            tenantCaller,
            CreateLocalizer()
        );

        // Stale RowVersion sent by tenant A caller against tenant B role -> MUST be 404 (not 409)
        var foreignRes = await handler.Handle(
            new UpdateRoleCommand("enc-foreign", "X", "X", null, null, 20)
            {
                RowVersion = [99, 99, 99, 99],
            },
            CancellationToken.None
        );
        foreignRes.IsFailure.Should().BeTrue();
        foreignRes.Error.Type.Should().Be(ErrorType.NotFound);

        // Stale RowVersion sent by tenant A caller against platform role -> MUST be 404 (not 409)
        var platformRes = await handler.Handle(
            new UpdateRoleCommand("enc-platform", "X", "X", null, null, 20)
            {
                RowVersion = [99, 99, 99, 99],
            },
            CancellationToken.None
        );
        platformRes.IsFailure.Should().BeTrue();
        platformRes.Error.Type.Should().Be(ErrorType.NotFound);

        // Authorized in-scope role with valid priority & stale RowVersion -> DOES return 409 Conflict
        var ownRoleId = Guid.NewGuid();
        var ownRole = new Role
        {
            Id = ownRoleId,
            TenantId = tenantA,
            NameEn = "Own",
            NameAr = "محلي",
            Code = "OWN",
            Priority = 50,
        };
        encryption.TryDecrypt("enc-own").Returns(ownRoleId);
        roleRepo.GetByIdAsync(ownRoleId, Arg.Any<CancellationToken>()).Returns(ownRole);
        adminRepo
            .GetWithRolesAsync(callerId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = callerId,
                    TenantId = tenantA,
                    Username = "caller",
                    Email = "caller@test.com",
                    PasswordHash = "H",
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            AdminId = callerId,
                            RoleId = Guid.NewGuid(),
                            TenantId = tenantA,
                            IsActive = true,
                            Role = new Role
                            {
                                Id = Guid.NewGuid(),
                                TenantId = tenantA,
                                NameEn = "Mgr",
                                NameAr = "مدير",
                                Code = "MGR",
                                Priority = 1,
                            },
                        },
                    ],
                }
            );

        var ownRes = await handler.Handle(
            new UpdateRoleCommand("enc-own", "Own", "Own", null, null, 50)
            {
                RowVersion = [9, 9, 9, 9],
            },
            CancellationToken.None
        );
        ownRes.IsFailure.Should().BeTrue();
        ownRes.Error.Type.Should().Be(ErrorType.Conflict);
    }

    [Fact]
    public async Task CreateRole_WithZeroPermissions_EnforcesWorkspaceRequiredPermission()
    {
        var tenantId = Guid.NewGuid();
        var roleRepo = Substitute.For<IRoleRepository>();
        var adminRepo = Substitute.For<IAdminRepository>();
        var tenantRepo = Substitute.For<ITenantRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var quota = Substitute.For<ITenantQuotaService>();
        var dataScope = Substitute.For<IDataScopeService>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var menuRepo = Substitute.For<IMenuItemRepository>();

        roleRepo.CodeExistsAsync("NEW_ROLE", tenantId, Arg.Any<CancellationToken>()).Returns(false);
        encryption.TryDecrypt("enc-tenant").Returns(tenantId);
        tenantRepo
            .GetByIdAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(
                new Tenant
                {
                    Id = tenantId,
                    Code = "T1",
                    Name = "T1",
                }
            );
        quota.CanCreateRoleAsync(tenantId, Arg.Any<CancellationToken>()).Returns(Result.Success());
        dataScope
            .GetAccessibleTenantIdsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([tenantId]);
        wsRepo
            .GetByKeyAsync("crm", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    RequiredPermission = "crm.view",
                }
            );

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(tenantId)
            .WithPermissions("roles.create");

        var handler = new CreateRoleCommandHandler(
            roleRepo,
            adminRepo,
            tenantRepo,
            encryption,
            uow,
            quota,
            dataScope,
            caller,
            CreateLocalizer(),
            validator
        );

        var res = await handler.Handle(
            new CreateRoleCommand(
                "No Perm Role",
                "دور",
                "NEW_ROLE",
                null,
                null,
                "enc-tenant",
                10,
                "workspace:crm",
                true
            ),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
    }

    [Fact]
    public async Task AssignPermissionsToRole_WhenStrippingLandingPermission_LogsWarningAndAuditsStalePolicy()
    {
        var roleId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var role = new Role
        {
            Id = roleId,
            TenantId = null,
            NameEn = "Custom",
            NameAr = "مخصص",
            Code = "CUSTOM_EXEC",
            DefaultLandingTarget = "overview",
            IsLandingEnforced = true,
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        var encryption = Substitute.For<IIdEncryptionService>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var auditRole = Substitute.For<IRoleAuditService>();
        var guardian = Substitute.For<ITenantGuardianService>();
        var permCache = Substitute.For<IAdminPermissionCache>();
        var cache = Substitute.For<ICacheService>();
        var reqFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var logger = Substitute.For<ILogger<AssignPermissionsToRoleCommandHandler>>();
        var auditSvc = Substitute.For<IAuditService>();

        encryption.TryDecrypt("enc-role").Returns(roleId);
        encryption.TryDecrypt("enc-perm").Returns(permId);
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        guardian
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var leadsPerm = new Permission
        {
            Id = permId,
            Resource = "leads",
            Action = "view",
            NameEn = "Leads View",
            NameAr = "عرض العملاء",
        };
        permRepo
            .GetByIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([leadsPerm]);
        permRepo.GetAllAsync(Arg.Any<CancellationToken>()).Returns([leadsPerm]);
        rolePermRepo
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(new List<RolePermission>());
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(CancellationToken.None)
            );

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var caller = FakeCurrentUser
            .SystemProtectedAdmin()
            .WithPermissions("roles.manage_permissions", "leads.view");

        var handler = new AssignPermissionsToRoleCommandHandler(
            roleRepo,
            permRepo,
            rolePermRepo,
            tenantPermRepo,
            encryption,
            uow,
            caller,
            auditRole,
            guardian,
            permCache,
            cache,
            CreateLocalizer(),
            reqFields,
            landingTargetValidator: validator,
            logger: logger,
            auditService: auditSvc
        );

        var res = await handler.Handle(
            new AssignPermissionsToRoleCommand(
                "enc-role",
                [new PermissionAssignment("enc-perm", null, null)]
            ),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        await auditSvc
            .Received(1)
            .LogSecurityEventAsync(
                "role.stale_landing_policy",
                Arg.Is<string>(s => s.Contains("Target=overview") && s.Contains("Enforced=True")),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task LandingTargetValidator_TenantRoleProbingPlatformOrForeignTargets_ReturnsOpaqueIdenticalError()
    {
        var tenantId = Guid.NewGuid();
        var foreignTenantId = Guid.NewGuid();

        var menuRepo = Substitute.For<IMenuItemRepository>();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        var permRepo = Substitute.For<IPermissionRepository>();

        var platformWsId = Guid.NewGuid();
        var sharedWsId = Guid.NewGuid();
        var platformOnlyParentId = Guid.NewGuid();

        wsRepo
            .GetByKeyAsync("platform-ops", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = platformWsId,
                    Key = "platform-ops",
                    NameEn = "Platform Ops",
                    NameAr = "عمليات المنصة",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.PlatformOnly,
                }
            );
        wsRepo
            .GetByKeyAsync("nonexistent-ws", Arg.Any<CancellationToken>())
            .Returns((Workspace?)null);

        var sharedWs = new Workspace
        {
            Id = sharedWsId,
            Key = "shared",
            NameEn = "Shared",
            NameAr = "مشترك",
            IsEnabled = true,
            ContextScope = WorkspaceContextScope.Both,
        };

        var foreignTenantSlugItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "foreign-tenant-item",
            NameEn = "Foreign Item",
            NameAr = "عنصر أجنبي",
            Order = 1,
            IsActive = true,
            WorkspaceId = sharedWsId,
            Resource = "leads",
            TenantScopeJson = $"[\"{foreignTenantId:D}\"]",
        };
        var platformOnlySlugItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "billing-admin",
            NameEn = "Billing Admin",
            NameAr = "إدارة الفوترة",
            Order = 2,
            IsActive = true,
            WorkspaceId = sharedWsId,
            Resource = "platform_billing",
        };
        var platformParent = new MenuItem
        {
            Id = platformOnlyParentId,
            Slug = "platform-root",
            NameEn = "Platform Root",
            NameAr = "جذر المنصة",
            Order = 1,
            IsActive = true,
            WorkspaceId = sharedWsId,
            RequiresPlatformContext = true,
        };
        var childUnderPlatformParent = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "child-under-platform",
            NameEn = "Child",
            NameAr = "فرع",
            Order = 2,
            IsActive = true,
            WorkspaceId = sharedWsId,
            ParentMenuItemId = platformOnlyParentId,
            Resource = "leads",
        };

        menuRepo
            .GetBySlugAsync("foreign-tenant-item", Arg.Any<CancellationToken>())
            .Returns(foreignTenantSlugItem);
        menuRepo
            .GetBySlugAsync("billing-admin", Arg.Any<CancellationToken>())
            .Returns(platformOnlySlugItem);
        menuRepo
            .GetBySlugAsync("child-under-platform", Arg.Any<CancellationToken>())
            .Returns(childUnderPlatformParent);
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                foreignTenantSlugItem,
                platformOnlySlugItem,
                platformParent,
                childUnderPlatformParent,
            ]);
        wsRepo.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([sharedWs]);
        permRepo
            .GetPlatformOnlyCodesAsync(Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<string>)["platform_billing.view"]);

        var validator = new LandingTargetValidator(
            menuRepo,
            wsRepo,
            CreateLocalizer(),
            permissionCache: null,
            permissionRepository: permRepo
        );

        var allPerms = new HashSet<string>(
            ["platform_billing.view", "leads.view"],
            StringComparer.OrdinalIgnoreCase
        );

        var missingWs = await validator.ValidateForRoleAsync(
            "workspace:nonexistent-ws",
            false,
            tenantId,
            allPerms,
            false
        );
        var platformWs = await validator.ValidateForRoleAsync(
            "workspace:platform-ops",
            false,
            tenantId,
            allPerms,
            false
        );
        var foreignMenu = await validator.ValidateForRoleAsync(
            "menu:foreign-tenant-item",
            false,
            tenantId,
            allPerms,
            false
        );
        var platformOnlyPermMenu = await validator.ValidateForRoleAsync(
            "menu:billing-admin",
            false,
            tenantId,
            allPerms,
            false
        );
        var ancestorPlatformMenu = await validator.ValidateForRoleAsync(
            "menu:child-under-platform",
            false,
            tenantId,
            allPerms,
            false
        );

        var errors = new[]
        {
            missingWs,
            platformWs,
            foreignMenu,
            platformOnlyPermMenu,
            ancestorPlatformMenu,
        };
        foreach (var err in errors)
        {
            err.IsFailure.Should().BeTrue();
            err.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        }

        // All 5 error messages MUST be identical so tenant callers cannot distinguish existence/context
        errors.Select(e => e.Error.Message).Distinct().Should().HaveCount(1);
    }

    [Fact]
    public async Task GetAdminEffectiveLanding_TenantAdminCaller_FiltersPlatformAndAncestorRoleCandidates_AndRedactsOutOfScopeEnforcer()
    {
        var platformAdminRoleTenant = (Guid?)null;
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();

        var platformRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = platformAdminRoleTenant,
            NameEn = "Secret Platform Policy",
            NameAr = "منصة",
            Code = "PLAT_POL",
            Priority = 1,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };
        var ancestorRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = parentTenant,
            NameEn = "Parent Holding Policy",
            NameAr = "القابضة",
            Code = "PARENT_POL",
            Priority = 2,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };
        var childRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = childTenant,
            NameEn = "Child Club Analyst",
            NameAr = "محلل النادي",
            Code = "CHILD_POL",
            Priority = 10,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };

        var admin = new Admin
        {
            Id = targetAdminId,
            TenantId = childTenant,
            Username = "multi_admin",
            Email = "multi@club.test",
            PasswordHash = "HASH",
            IsActive = true,
            AdminRoles =
            [
                new AdminRole
                {
                    AdminId = targetAdminId,
                    RoleId = platformRole.Id,
                    TenantId = null,
                    IsActive = true,
                    Role = platformRole,
                },
                new AdminRole
                {
                    AdminId = targetAdminId,
                    RoleId = ancestorRole.Id,
                    TenantId = parentTenant,
                    InheritToChildren = true,
                    IsActive = true,
                    Role = ancestorRole,
                },
                new AdminRole
                {
                    AdminId = targetAdminId,
                    RoleId = childRole.Id,
                    TenantId = childTenant,
                    IsActive = true,
                    Role = childRole,
                },
            ],
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetWithRolesAsync(targetAdminId, Arg.Any<CancellationToken>()).Returns(admin);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("enc-admin").Returns(targetAdminId);
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));

        var dataScope = Substitute.For<IDataScopeService>();
        var adminSec = Substitute.For<IAdminSecurityService>();
        adminSec
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["PLAT_POL", "PARENT_POL", "CHILD_POL"],
                    ["crm.view"],
                    childTenant,
                    null,
                    [],
                    [],
                    false
                )
            );

        var crmWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 1,
            IsEnabled = true,
        };
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    Order = 1,
                    WorkspaceId = crmWs.Id,
                    IsActive = true,
                },
            ]);
        var roleMenuRepo = Substitute.For<IRoleMenuItemRepository>();
        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        overrideRepo
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TenantMenuOverride>());
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        wsRepo.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var sovereignRepo = Substitute.For<ISovereignAccountRepository>();

        var hierarchySvc = Substitute.For<ITenantHierarchyService>();
        hierarchySvc
            .IsDescendantOrSameAsync(parentTenant, childTenant, Arg.Any<CancellationToken>())
            .Returns(true);

        var handler = new GetAdminEffectiveLandingQueryHandler(
            adminRepo,
            idEncryption,
            dataScope,
            adminSec,
            menuRepo,
            roleMenuRepo,
            overrideRepo,
            wsRepo,
            features,
            sovereignRepo,
            CreateLocalizer(),
            tenantHierarchyService: hierarchySvc
        );

        // 1. Tenant Admin caller (only childTenant accessible) -> MUST NOT see platformRole or ancestorRole or platform EnforcingRoleName!
        dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([childTenant]);
        var tenantRes = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-admin"),
            CancellationToken.None
        );
        tenantRes.IsSuccess.Should().BeTrue();
        tenantRes.Value.RoleCandidates.Should().ContainSingle(c => c.RoleCode == "CHILD_POL");
        tenantRes
            .Value.RoleCandidates.Should()
            .NotContain(c => c.RoleCode == "PLAT_POL" || c.RoleCode == "PARENT_POL");
        tenantRes.Value.Landing.EnforcingRoleName.Should().BeNull();

        // 2. Platform Super Admin caller (accessibleTenantIds == null) -> sees all candidates and full EnforcingRoleName
        dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        var platformRes = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-admin"),
            CancellationToken.None
        );
        platformRes.IsSuccess.Should().BeTrue();
        platformRes
            .Value.RoleCandidates.Select(c => c.RoleCode)
            .Should()
            .Contain(["PLAT_POL", "PARENT_POL", "CHILD_POL"]);
        platformRes.Value.Landing.EnforcingRoleName.Should().Be("Parent Holding Policy");
    }

    [Fact]
    public async Task AdminLandingResolution_TenantSuperAdminDrillDown_RemainsImmuneToEnforcedSecondaryRole()
    {
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();
        var resolver = new AdminLandingResolutionService(
            NullLogger<AdminLandingResolutionService>.Instance
        );

        var crmWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 1,
            IsEnabled = true,
        };
        var crmLeadItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            Order = 1,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };

        var evalItem = new EvaluatedMenuItem(
            Item: crmLeadItem,
            OwningWorkspace: crmWs,
            OwningWorkspaceKey: "crm",
            NormalizedRoute: "/crm/leads",
            AccessState: MenuAccessState.Authorized,
            RequiredFeature: null,
            EffectiveRequiresTenantContext: true,
            EffectiveRequiresPlatformContext: false,
            IsHiddenInSidebar: false,
            Actions: ["view"]
        );

        var crmEvalWs = new EvaluatedWorkspace(
            Workspace: crmWs,
            IsIncludedInRail: true,
            IsLocked: false,
            LockReason: null,
            EffectivePlatformHomeRoute: "/crm/leads",
            AccessibleVisibleItemCount: 1,
            SidebarVisibleItems: [evalItem],
            AllEvaluatedItems: [evalItem]
        );

        var eval = new MenuAccessEvaluationResult(
            Workspaces: [crmEvalWs],
            WorkspaceById: new Dictionary<Guid, EvaluatedWorkspace> { [crmWs.Id] = crmEvalWs },
            AllEvaluatedItems: [evalItem],
            AuthorizedRoutes: ["/crm/leads"],
            WorkspaceRouteMap: new Dictionary<string, IReadOnlyList<string>>
            {
                ["crm"] = ["/crm/leads"],
            },
            RouteDescriptors:
            [
                new AuthorizedRouteDescriptor("/crm/leads", "accessible", "crm", null, true),
            ],
            UnlockedFeatureFlags: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
            ScopedRoles:
            [
                new Role
                {
                    Id = Guid.NewGuid(),
                    TenantId = childTenant,
                    NameEn = "Enforced CRM Policy",
                    NameAr = "CRM",
                    Code = "CRM_ENFORCED",
                    Priority = 1,
                    DefaultLandingTarget = "workspace:crm",
                    IsLandingEnforced = true,
                },
            ]
        );

        // Tenant Super Admin drilled into childTenant (claimTenantId != effectiveTenantId, IsMembershipContext == false)
        var drillDownOutcome = resolver.ResolveWithTrace(
            eval,
            preference: null,
            effectiveTenantId: childTenant,
            claimTenantId: parentTenant,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false,
            isMembershipContext: false,
            includeCandidateTrace: true
        );
        drillDownOutcome.IsTenantSuperAdmin.Should().BeTrue();
        drillDownOutcome.Landing.IsEnforced.Should().BeFalse();
        drillDownOutcome.Landing.SourceReason.Should().NotBe("RoleEnforced");

        // Multi-tenant member in MembershipMode (IsMembershipContext == true) IS governed by enforced role
        var membershipOutcome = resolver.ResolveWithTrace(
            eval,
            preference: null,
            effectiveTenantId: childTenant,
            claimTenantId: parentTenant,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            isMembershipContext: true,
            includeCandidateTrace: true
        );
        membershipOutcome.IsTenantSuperAdmin.Should().BeFalse();
        membershipOutcome.Landing.IsEnforced.Should().BeTrue();
        membershipOutcome.Landing.SourceReason.Should().Be("RoleEnforced");
        membershipOutcome.Landing.Route.Should().Be("/crm/leads");
    }

    [Fact]
    public async Task GetAuthorizedNavigationQueryHandler_BootstrapIncludesScopedRoles_WhileWorkspaceFetchSkipsThem()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        var role = new Role
        {
            Id = roleId,
            TenantId = tenantId,
            NameEn = "CRM Enforcer",
            NameAr = "CRM",
            Code = "CRM_ENF",
            Priority = 1,
            IsActive = true,
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "user_admin",
            Email = "u@test.com",
            PasswordHash = "H",
            IsActive = true,
            AdminRoles =
            [
                new AdminRole
                {
                    AdminId = adminId,
                    RoleId = roleId,
                    TenantId = tenantId,
                    Role = role,
                },
            ],
        };

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetActiveRoleSummariesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminActiveRoleSummariesLookup(true, admin));

        var crmWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 1,
            IsEnabled = true,
        };
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    Order = 1,
                    WorkspaceId = crmWs.Id,
                    IsActive = true,
                },
            ]);
        var roleMenuRepo = Substitute.For<IRoleMenuItemRepository>();
        roleMenuRepo
            .GetByRoleIdsAsync(Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<RoleMenuItem>());
        var overrideRepo = Substitute.For<ITenantMenuOverrideRepository>();
        overrideRepo
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TenantMenuOverride>());
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        wsRepo.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        var features = Substitute.For<IFeatureChecker>();
        features
            .GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        pinRepo
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.IsAuthenticated.Returns(true);
        currentUser.Id.Returns(adminId);
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.TenantId.Returns(tenantId);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(false);
        currentUser.IsAdmin.Returns(true);
        currentUser.Permissions.Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

        var handler = new GetAuthorizedNavigationQueryHandler(
            menuRepo,
            roleMenuRepo,
            overrideRepo,
            adminRepo,
            wsRepo,
            currentUser,
            features,
            idEncryption,
            pinRepo
        );

        // Bootstrap (WorkspaceKey == null) -> calls GetActiveRoleSummariesAsync + resolves RoleEnforced
        var bootstrapRes = await handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );
        bootstrapRes.IsSuccess.Should().BeTrue();
        bootstrapRes.Value.Landing!.SourceReason.Should().Be("RoleEnforced");
        bootstrapRes.Value.Landing.WorkspaceKey.Should().Be("crm");
        await adminRepo
            .Received(1)
            .GetActiveRoleSummariesAsync(adminId, Arg.Any<CancellationToken>());

        // Platform Super Admin: Bootstrap (WorkspaceKey == null) sets includeScopedRoles=true (matches GetAdminEffectiveLanding),
        // while JIT workspace fetch (WorkspaceKey != null) sets includeScopedRoles=false and skips the scoped role DB call.
        var platformAdminId = Guid.NewGuid();
        var platformUser = FakeCurrentUser.SuperAdmin().WithId(platformAdminId).ForTenant(null);
        adminRepo
            .GetActiveRoleSummariesAsync(platformAdminId, Arg.Any<CancellationToken>())
            .Returns(
                new AdminActiveRoleSummariesLookup(
                    true,
                    new Admin
                    {
                        Id = platformAdminId,
                        TenantId = null,
                        Username = "plat",
                        Email = "plat@test.com",
                        PasswordHash = "H",
                        IsActive = true,
                        IsSuperAdmin = true,
                    }
                )
            );
        var platformHandler = new GetAuthorizedNavigationQueryHandler(
            menuRepo,
            roleMenuRepo,
            overrideRepo,
            adminRepo,
            wsRepo,
            platformUser,
            features,
            idEncryption,
            pinRepo
        );

        adminRepo.ClearReceivedCalls();
        await platformHandler.Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
        await adminRepo
            .Received(1)
            .GetActiveRoleSummariesAsync(platformAdminId, Arg.Any<CancellationToken>());

        adminRepo.ClearReceivedCalls();
        await platformHandler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: "crm"),
            CancellationToken.None
        );
        await adminRepo
            .DidNotReceive()
            .GetActiveRoleSummariesAsync(platformAdminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminRepository_GetActiveRoleSummariesAsync_AndStaticCatalogs_ServeCachedReadsEfficiently()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var directRoleId = Guid.NewGuid();
        var groupRoleId = Guid.NewGuid();
        var groupId = Guid.NewGuid();

        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (
            var seedDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "Club",
                    Code = "CLUB",
                }
            );
            var rDirect = new Role
            {
                Id = directRoleId,
                TenantId = tenantId,
                NameEn = "Direct",
                NameAr = "مباشر",
                Code = "DIRECT",
                Priority = 2,
                IsActive = true,
                DefaultLandingTarget = "overview",
            };
            var rGroup = new Role
            {
                Id = groupRoleId,
                TenantId = tenantId,
                NameEn = "Group",
                NameAr = "مجموعة",
                Code = "GRP",
                Priority = 1,
                IsActive = true,
                DefaultLandingTarget = "workspace:crm",
                IsLandingEnforced = true,
            };
            var group = new UserGroup
            {
                Id = groupId,
                TenantId = tenantId,
                NameEn = "Staff",
                NameAr = "طاقم",
                Code = "STAFF",
                IsActive = true,
            };
            var admin = new Admin
            {
                Id = adminId,
                TenantId = tenantId,
                Username = "summary_admin",
                Email = "sum@club.test",
                PasswordHash = "H",
                IsActive = true,
                MustChangePassword = true,
            };

            seedDb.Roles.AddRange(rDirect, rGroup);
            seedDb.UserGroups.Add(group);
            seedDb.Admins.Add(admin);
            seedDb.AdminRoles.Add(
                new AdminRole
                {
                    AdminId = adminId,
                    RoleId = directRoleId,
                    TenantId = tenantId,
                }
            );
            seedDb.AdminUserGroups.Add(
                new AdminUserGroup { AdminId = adminId, UserGroupId = groupId }
            );
            seedDb.UserGroupRoles.Add(
                new UserGroupRole { UserGroupId = groupId, RoleId = groupRoleId }
            );
            seedDb.Workspaces.Add(
                new Workspace
                {
                    Id = Guid.NewGuid(),
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    SortOrder = 1,
                    IsEnabled = true,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new StaticNavigationCatalogInvalidator();

        await using var db = new SqlServerIdentityDbContext(
            options,
            new DatabaseOptions { Provider = "SqlServer" },
            currentUser
        );

        var adminRepo = new AdminRepository(db, currentUser);
        var summaryLookup = await adminRepo.GetActiveRoleSummariesAsync(adminId);
        summaryLookup.Handled.Should().BeTrue();
        summaryLookup.Admin.Should().NotBeNull();
        summaryLookup.Admin!.MustChangePassword.Should().BeTrue();
        summaryLookup
            .Admin.AdminRoles.Select(ar => ar.Role.Code)
            .Should()
            .BeEquivalentTo(["DIRECT", "GRP"]);

        // Static catalog caching + cancellation token invalidation on WorkspaceRepository
        var wsRepo = new WorkspaceRepository(db, memCache, invalidator);
        var ws1 = await wsRepo.GetAllEnabledAsync();
        ws1.Should().ContainSingle(w => w.Key == "crm");

        db.Workspaces.Add(
            new Workspace
            {
                Id = Guid.NewGuid(),
                Key = "venue",
                NameEn = "Venue",
                NameAr = "الملاعب",
                Type = WorkspaceType.Module,
                ContextScope = WorkspaceContextScope.TenantOnly,
                SortOrder = 2,
                IsEnabled = true,
            }
        );
        await db.SaveChangesAsync();

        // Still cached before invalidation signal
        var wsCached = await wsRepo.GetAllEnabledAsync();
        wsCached.Should().HaveCount(1);

        // Invalidation immediately drops cache
        invalidator.InvalidateWorkspaces();
        var wsRefreshed = await wsRepo.GetAllEnabledAsync();
        wsRefreshed.Should().HaveCount(2);

        // TenantHierarchyService.IsDescendantOrSameAsync caches IsActiveTenantAsync
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);
        var hierarchySvc = new TenantHierarchyService(tenantRepo, memCache, invalidator);

        (await hierarchySvc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        (await hierarchySvc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        await tenantRepo.Received(1).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());

        invalidator.InvalidateTenantActivity();
        (await hierarchySvc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        await tenantRepo.Received(2).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());

        // Concurrency race guard: token captured BEFORE InvalidateWorkspaces() must still allow
        // RegisterChangeCallback without throwing ObjectDisposedException (#160 security/DoS guard).
        var preInvalidateToken = invalidator.GetWorkspacesChangeToken();
        invalidator.InvalidateWorkspaces();
        using var reg = preInvalidateToken.RegisterChangeCallback(_ => { }, null);
        preInvalidateToken.HasChanged.Should().BeTrue();
    }

    [Fact]
    public async Task TenantHierarchyService_CachesDescendantsHierarchyAndParent_AndEvictsOnTenantActivityInvalidation()
    {
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new StaticNavigationCatalogInvalidator();
        var parentId = Guid.NewGuid();
        var child1Id = Guid.NewGuid();
        var child2Id = Guid.NewGuid();

        var parentTenant = new Tenant
        {
            Id = parentId,
            Name = "AHLY",
            Code = "AHLY",
            HierarchyPath = $"/{parentId}/",
            IsActive = true,
        };
        var child1 = new Tenant
        {
            Id = child1Id,
            Name = "AHLY U21",
            Code = "AHLYU21",
            ParentTenantId = parentId,
            HierarchyPath = $"/{parentId}/{child1Id}/",
            IsActive = true,
        };
        var child2 = new Tenant
        {
            Id = child2Id,
            Name = "AHLY WOMEN",
            Code = "AHLYW",
            ParentTenantId = parentId,
            HierarchyPath = $"/{parentId}/{child2Id}/",
            IsActive = true,
        };

        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.GetByIdAsync(parentId, Arg.Any<CancellationToken>()).Returns(parentTenant);
        tenantRepo.GetByIdAsync(child1Id, Arg.Any<CancellationToken>()).Returns(child1);
        tenantRepo
            .GetDescendantIdsAsync(parentId, Arg.Any<CancellationToken>())
            .Returns([child1Id], [child1Id, child2Id]);

        var svc = new TenantHierarchyService(tenantRepo, memCache, invalidator);

        var desc1 = await svc.GetDescendantIdsAsync(parentId);
        desc1.Should().ContainSingle(id => id == child1Id);
        (await svc.GetHierarchyPathAsync(parentId)).Should().Be($"/{parentId}/");
        (await svc.GetParentTenantIdAsync(child1Id)).Should().Be(parentId);

        // Cached before invalidation
        var descCached = await svc.GetDescendantIdsAsync(parentId);
        descCached.Should().ContainSingle(id => id == child1Id);
        await tenantRepo.Received(1).GetDescendantIdsAsync(parentId, Arg.Any<CancellationToken>());

        // Creating/updating/deleting a child tenant invalidates activity/hierarchy caches immediately
        invalidator.InvalidateTenantActivity();

        var desc2 = await svc.GetDescendantIdsAsync(parentId);
        desc2.Should().BeEquivalentTo([child1Id, child2Id]);
        await tenantRepo.Received(2).GetDescendantIdsAsync(parentId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantHierarchyService_RootTenantWithDefaultSlashHierarchyPath_DoesNotLeakSiblingRootDescendants()
    {
        await using var db =
            Identity.Application.Tests.TestSupport.IdentityTestDbContextFactory.Create(null);
        var rootAId = Guid.NewGuid();
        var childAId = Guid.NewGuid();
        var rootBId = Guid.NewGuid();
        var childBId = Guid.NewGuid();

        db.Tenants.AddRange(
            new Tenant
            {
                Id = rootAId,
                Name = "Root A",
                Code = "ROOTA",
                HierarchyLevel = 0,
                HierarchyPath = "/",
                IsActive = true,
            },
            new Tenant
            {
                Id = childAId,
                Name = "Child A",
                Code = "CHILDA",
                ParentTenantId = rootAId,
                HierarchyLevel = 1,
                HierarchyPath = $"/{rootAId}/",
                IsActive = true,
            },
            new Tenant
            {
                Id = rootBId,
                Name = "Root B",
                Code = "ROOTB",
                HierarchyLevel = 0,
                HierarchyPath = "/",
                IsActive = true,
            },
            new Tenant
            {
                Id = childBId,
                Name = "Child B",
                Code = "CHILDB",
                ParentTenantId = rootBId,
                HierarchyLevel = 1,
                HierarchyPath = $"/{rootBId}/",
                IsActive = true,
            }
        );
        await db.SaveChangesAsync();

        var repo = new TenantRepository(db);
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var distCache = new WarmDictionaryCacheStub();
        var invalidator = new StaticNavigationCatalogInvalidator();

        var memSvc = new TenantHierarchyService(repo, memCache, invalidator);
        var distSvc = new TenantHierarchyService(repo, memCache, invalidator, distCache);

        var memDescA = await memSvc.GetDescendantIdsAsync(rootAId);
        memDescA.Should().Equal([childAId]);
        memDescA.Should().NotContain(childBId);

        var distDescA = await distSvc.GetDescendantIdsAsync(rootAId);
        distDescA.Should().Equal([childAId]);
        distDescA.Should().NotContain(childBId);
    }

    [Fact]
    public async Task TenantHierarchyService_UsesDistributedCacheWhenProvided()
    {
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new StaticNavigationCatalogInvalidator();
        var distCache = Substitute.For<ICacheService>();
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var svc = new TenantHierarchyService(tenantRepo, memCache, invalidator, distCache);

        (await svc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        await distCache
            .Received(1)
            .SetAsync(
                Arg.Is<string>(k =>
                    k.StartsWith("Tenant:hierarchy:active:", StringComparison.Ordinal)
                    && k.EndsWith($":{tenantId:N}", StringComparison.Ordinal)
                ),
                Arg.Any<object>(),
                Arg.Any<TimeSpan?>(),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task TenantHierarchyService_FallsBackToRepositoryOnDistributedCacheFailure()
    {
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new StaticNavigationCatalogInvalidator();
        var failingCache = Substitute.For<ICacheService>();
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();

        failingCache
            .GetAsync<object>(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<object?>(_ => throw new InvalidOperationException("Redis unavailable"));
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true);

        var svc = new TenantHierarchyService(tenantRepo, memCache, invalidator, failingCache);

        // Redis outage does not fail tenant drill-down while repository is healthy
        (await svc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        await tenantRepo.Received(1).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TenantHierarchyService_InvalidatesWarmDistributedCacheEntryImmediatelyOnLocalActivityBump()
    {
        using var memCache = new MemoryCache(new MemoryCacheOptions());
        var invalidator = new StaticNavigationCatalogInvalidator();
        var cachingStub = new WarmDictionaryCacheStub();
        var tenantId = Guid.NewGuid();
        var tenantRepo = Substitute.For<ITenantRepository>();
        tenantRepo.IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>()).Returns(true, false);

        var svc = new TenantHierarchyService(tenantRepo, memCache, invalidator, cachingStub);

        // First call warms distributed cache with active = true
        (await svc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        // Second call hits warm distributed cache without querying repo again (still returns true)
        (await svc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeTrue();
        await tenantRepo.Received(1).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());

        // Local activity invalidation rotates TenantActivityStamp so the warm entry is bypassed immediately
        invalidator.InvalidateTenantActivity();
        (await svc.IsDescendantOrSameAsync(tenantId, tenantId)).Should().BeFalse();
        await tenantRepo.Received(2).IsActiveTenantAsync(tenantId, Arg.Any<CancellationToken>());
        cachingStub.EntryCount.Should().BeGreaterThanOrEqualTo(2);
    }

    private sealed class WarmDictionaryCacheStub : ICacheService
    {
        private readonly System.Collections.Concurrent.ConcurrentDictionary<
            string,
            object?
        > _store = new();
        public int EntryCount => _store.Count;

        public Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
            where T : class =>
            Task.FromResult(_store.TryGetValue(key, out var val) ? val as T : null);

        public Task SetAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            _store[key] = value;
            return Task.CompletedTask;
        }

        public Task<bool> TryAddAsync<T>(
            string key,
            T value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class => Task.FromResult(_store.TryAdd(key, value));

        public Task<long> SetMaxAsync(
            string key,
            long value,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
        {
            var next =
                _store.TryGetValue(key, out var cur) && cur is long l ? Math.Max(l, value) : value;
            _store[key] = next;
            return Task.FromResult(next);
        }

        public Task<long?> GetLongAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(
                _store.TryGetValue(key, out var val) && val is long l ? (long?)l : null
            );

        public Task RemoveAsync(string key, CancellationToken ct = default)
        {
            _store.TryRemove(key, out _);
            return Task.CompletedTask;
        }

        public Task RemoveByPrefixAsync(string prefix, CancellationToken ct = default)
        {
            foreach (
                var key in _store
                    .Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal))
                    .ToList()
            )
            {
                _store.TryRemove(key, out _);
            }

            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string key, CancellationToken ct = default) =>
            Task.FromResult(_store.ContainsKey(key));

        public async Task<T> GetOrCreateAsync<T>(
            string key,
            Func<Task<T>> factory,
            TimeSpan? expiration = null,
            CancellationToken ct = default
        )
            where T : class
        {
            if (_store.TryGetValue(key, out var existing) && existing is T typed)
                return typed;
            var created = await factory();
            _store[key] = created;
            return created;
        }
    }

    [Fact]
    public async Task DeleteAdminCommandHandler_MultiRoleSameTenant_DeletesCleanlyWithoutTenantTrackingConflict()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var roleAId = Guid.NewGuid();
        var roleBId = Guid.NewGuid();
        var permId = Guid.NewGuid();

        var currentUser = FakeCurrentUser.Authenticated().ForTenant(tenantId);
        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (
            var seedDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = tenantId,
                    Name = "SC5",
                    Code = "SC5",
                    HierarchyPath = $"/{tenantId}/",
                    IsActive = true,
                }
            );
            seedDb.Permissions.Add(
                new Permission
                {
                    Id = permId,
                    Resource = "leads",
                    Action = "view",
                    NameEn = "Leads View",
                    NameAr = "عرض العملاء",
                }
            );
            seedDb.TenantPermissions.Add(
                new TenantPermission
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PermissionId = permId,
                    IsActive = true,
                }
            );
            seedDb.Roles.AddRange(
                new Role
                {
                    Id = roleAId,
                    TenantId = tenantId,
                    NameEn = "Role A",
                    NameAr = "دور أ",
                    Code = "ROLE_A",
                    Priority = 1,
                    IsActive = true,
                },
                new Role
                {
                    Id = roleBId,
                    TenantId = tenantId,
                    NameEn = "Role B",
                    NameAr = "دور ب",
                    Code = "ROLE_B",
                    Priority = 2,
                    IsActive = true,
                }
            );
            seedDb.RolePermissions.AddRange(
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleAId,
                    PermissionId = permId,
                },
                new RolePermission
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleBId,
                    PermissionId = permId,
                }
            );
            seedDb.Admins.Add(
                new Admin
                {
                    Id = adminId,
                    TenantId = tenantId,
                    Username = "sc5_sa",
                    Email = "sc5_sa@sc5.test",
                    PasswordHash = "H",
                    IsActive = true,
                }
            );
            seedDb.AdminRoles.AddRange(
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleAId,
                    TenantId = tenantId,
                    IsActive = true,
                },
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleBId,
                    TenantId = tenantId,
                    IsActive = true,
                }
            );

            await seedDb.SaveChangesAsync();
        }

        // 1. Verify GetWithRolesAsync deduplicates shared Tenant and Permission instances across roles
        await using (
            var readDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            var readRepo = new AdminRepository(readDb, currentUser);
            var loaded = await readRepo.GetWithRolesAsync(adminId);
            loaded.Should().NotBeNull();
            var adminRoles = loaded!.AdminRoles.ToList();
            adminRoles.Should().HaveCount(2);
            ReferenceEquals(loaded.Tenant, adminRoles[0].Tenant).Should().BeTrue();
            ReferenceEquals(adminRoles[0].Tenant, adminRoles[1].Tenant).Should().BeTrue();
            ReferenceEquals(
                    loaded.Tenant!.TenantPermissions.Single().Permission,
                    adminRoles[0].Role.RolePermissions.Single().Permission
                )
                .Should()
                .BeTrue();
            ReferenceEquals(
                    adminRoles[0].Role.RolePermissions.Single().Permission,
                    adminRoles[1].Role.RolePermissions.Single().Permission
                )
                .Should()
                .BeTrue();
        }

        // 2. Verify DeleteAdminCommandHandler deletes cleanly without EF Core duplicate-Tenant tracking conflict
        await using (
            var deleteDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            var adminRepo = new AdminRepository(deleteDb, currentUser);
            var idEncryption = Substitute.For<IIdEncryptionService>();
            idEncryption.TryDecrypt("enc-sc5-sa").Returns(adminId);
            var uow = new IdentityUnitOfWork(deleteDb);
            var dataScope = Substitute.For<IDataScopeService>();
            dataScope
                .GetAccessibleTenantIdsAsync("admins.delete", Arg.Any<CancellationToken>())
                .Returns(new List<Guid> { tenantId });
            var guardian = Substitute.For<ITenantGuardianService>();
            guardian
                .ValidateAdminDeletion(adminId, Arg.Any<CancellationToken>())
                .Returns(Result.Success());
            var permCache = Substitute.For<IAdminPermissionCache>();
            var quota = Substitute.For<ITenantQuotaService>();

            var handler = new DeleteAdminCommandHandler(
                adminRepo,
                idEncryption,
                uow,
                dataScope,
                guardian,
                permCache,
                quota,
                CreateLocalizer()
            );

            var result = await handler.Handle(
                new DeleteAdminCommand("enc-sc5-sa"),
                CancellationToken.None
            );

            result.IsSuccess.Should().BeTrue();
        }

        await using (
            var verifyDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                currentUser
            )
        )
        {
            var deleted = await verifyDb
                .Admins.IgnoreQueryFilters()
                .SingleOrDefaultAsync(a => a.Id == adminId);
            deleted.Should().NotBeNull();
            deleted!.IsDeleted.Should().BeTrue();
        }
    }
}
