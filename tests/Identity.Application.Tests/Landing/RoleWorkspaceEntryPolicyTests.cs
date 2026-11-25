using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Tests for role-level per-workspace start-page policies
/// (<see cref="GetRoleWorkspaceEntriesQueryHandler"/>, <see cref="UpsertRoleWorkspaceEntriesCommandHandler"/>,
/// <see cref="DeleteRoleWorkspaceEntryCommandHandler"/>, and <see cref="AssignPermissionsToRoleCommandHandler"/>),
/// covering OWASP cross-tenant 404/priority-403 ordering before RowVersion, 0-permission PBAC enforcement,
/// PlatformOnly opaque rejection, atomic SQLite replace/soft-delete/reactivation, audit diff with impersonation,
/// and tenant/global cache stamp invalidation.
/// </summary>
public sealed class RoleWorkspaceEntryPolicyTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.Arg<string>()}");
        return l;
    }

    [Fact]
    public async Task Upsert_CrossTenantOrPlatformWithStaleRowVersion_Returns404Before409Oracle()
    {
        var foreignRoleId = Guid.NewGuid();
        var platformRoleId = Guid.NewGuid();
        var foreignRole = new Role
        {
            Id = foreignRoleId,
            TenantId = TenantB,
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
        roleRepo
            .GetWithPermissionsAsync(foreignRoleId, Arg.Any<CancellationToken>())
            .Returns(foreignRole);
        roleRepo
            .GetWithPermissionsAsync(platformRoleId, Arg.Any<CancellationToken>())
            .Returns(platformRole);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-foreign").Returns(foreignRoleId);
        enc.TryDecrypt("enc-platform").Returns(platformRoleId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.update");
        var validator = new LandingTargetValidator(
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IWorkspaceRepository>(),
            CreateLocalizer()
        );

        var handler = new UpsertRoleWorkspaceEntriesCommandHandler(
            roleRepo,
            Substitute.For<IAdminRepository>(),
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            enc,
            caller,
            CreateLocalizer(),
            validator
        );

        var foreignRes = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand("enc-foreign", [], [9, 9, 9]),
            CancellationToken.None
        );
        var platformRes = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand("enc-platform", [], [9, 9, 9]),
            CancellationToken.None
        );

        foreignRes.IsFailure.Should().BeTrue();
        foreignRes.Error.Code.Should().Be(ErrorCodes.NotFound);
        platformRes.IsFailure.Should().BeTrue();
        platformRes.Error.Code.Should().Be(ErrorCodes.NotFound);
    }

    [Fact]
    public async Task Upsert_ZeroPermissionsAndPlatformOnlyTarget_EnforcesPbacAndReturnsOpaqueError()
    {
        var roleId = Guid.NewGuid();
        var zeroPermRole = new Role
        {
            Id = roleId,
            TenantId = TenantA,
            NameEn = "Zero",
            NameAr = "صفر",
            Code = "ZERO",
            Priority = 20,
        };

        var wsCrmId = Guid.NewGuid();
        var wsPlatformId = Guid.NewGuid();
        var wsRepo = Substitute.For<IWorkspaceRepository>();
        wsRepo
            .GetByKeyAsync("crm", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = wsCrmId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "المبيعات",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    RequiredPermission = "crm.view",
                }
            );
        wsRepo
            .GetByKeyAsync("platform-ops", Arg.Any<CancellationToken>())
            .Returns(
                new Workspace
                {
                    Id = wsPlatformId,
                    Key = "platform-ops",
                    NameEn = "Platform",
                    NameAr = "المنصة",
                    IsEnabled = true,
                    ContextScope = WorkspaceContextScope.PlatformOnly,
                }
            );

        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo
            .GetBySlugAsync("crm-leads", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    WorkspaceId = wsCrmId,
                    Resource = "crm_leads",
                    IsActive = true,
                }
            );
        menuRepo
            .GetBySlugAsync("tenants", Arg.Any<CancellationToken>())
            .Returns(
                new MenuItem
                {
                    Id = Guid.NewGuid(),
                    Slug = "tenants",
                    NameEn = "Tenants",
                    NameAr = "المستأجرون",
                    Href = "/platform/tenants",
                    WorkspaceId = wsPlatformId,
                    RequiresPlatformContext = true,
                    IsActive = true,
                }
            );

        var permCache = Substitute.For<IAdminPermissionCache>();
        permCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(["tenants.view"], StringComparer.OrdinalIgnoreCase));

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>())
            .Returns(zeroPermRole);
        var adminRepo = Substitute.For<IAdminRepository>();
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-zero").Returns(roleId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.update");
        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer(), permCache);

        var handler = new UpsertRoleWorkspaceEntriesCommandHandler(
            roleRepo,
            adminRepo,
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            enc,
            caller,
            CreateLocalizer(),
            validator
        );

        var zeroRes = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand(
                "enc-zero",
                [new RoleWorkspaceEntryPolicyItemRequest("crm", "menu:crm-leads", true)]
            ),
            CancellationToken.None
        );
        var platformProbeRes = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand(
                "enc-zero",
                [new RoleWorkspaceEntryPolicyItemRequest("platform-ops", "menu:tenants", false)]
            ),
            CancellationToken.None
        );
        var missingProbeRes = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand(
                "enc-zero",
                [new RoleWorkspaceEntryPolicyItemRequest("missing-ws", "menu:missing", false)]
            ),
            CancellationToken.None
        );

        zeroRes.IsFailure.Should().BeTrue();
        zeroRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        platformProbeRes.IsFailure.Should().BeTrue();
        platformProbeRes.Error.Code.Should().Be(missingProbeRes.Error.Code);
        platformProbeRes.Error.Message.Should().Be(missingProbeRes.Error.Message);
    }

    [Fact]
    public async Task Upsert_Get_Delete_SqliteLifecycle_ReactivatesInPlace_RecordsAuditWithImpersonator_AndBumpsTenantStamp()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var roleId = Guid.NewGuid();
        var permCrmId = Guid.NewGuid();
        var permAnalyticsId = Guid.NewGuid();
        var wsCrmId = Guid.NewGuid();
        var wsAnalyticsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var dealsId = Guid.NewGuid();
        var reportsId = Guid.NewGuid();
        var impersonatorId = Guid.NewGuid();

        var options = new DbContextOptionsBuilder<SqlServerIdentityDbContext>()
            .UseSqlite(conn)
            .Options;

        await using (
            var seedDb = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                FakeCurrentUser.SystemProtectedAdmin()
            )
        )
        {
            await seedDb.Database.EnsureCreatedAsync();

            seedDb.Tenants.Add(
                new Tenant
                {
                    Id = TenantA,
                    Name = "Ahly",
                    Code = "AHLY",
                }
            );
            seedDb.Permissions.AddRange(
                new Permission
                {
                    Id = permCrmId,
                    Resource = "crm",
                    Action = "view",
                    NameEn = "CRM",
                    NameAr = "CRM",
                },
                new Permission
                {
                    Id = permAnalyticsId,
                    Resource = "analytics",
                    Action = "view",
                    NameEn = "Analytics",
                    NameAr = "التحليلات",
                }
            );
            seedDb.Roles.Add(
                new Role
                {
                    Id = roleId,
                    TenantId = TenantA,
                    NameEn = "Sales",
                    NameAr = "مبيعات",
                    Code = "SALES",
                    Priority = 15,
                    IsActive = true,
                }
            );
            seedDb.RolePermissions.AddRange(
                new RolePermission { RoleId = roleId, PermissionId = permCrmId },
                new RolePermission { RoleId = roleId, PermissionId = permAnalyticsId }
            );
            seedDb.Workspaces.AddRange(
                new Workspace
                {
                    Id = wsCrmId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "CRM",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    RequiredPermission = "crm.view",
                    SortOrder = 1,
                    IsEnabled = true,
                },
                new Workspace
                {
                    Id = wsAnalyticsId,
                    Key = "analytics",
                    NameEn = "Analytics",
                    NameAr = "التحليلات",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.TenantOnly,
                    RequiredPermission = "analytics.view",
                    SortOrder = 2,
                    IsEnabled = true,
                }
            );
            seedDb.MenuItems.AddRange(
                new MenuItem
                {
                    Id = leadsId,
                    Slug = "crm-leads",
                    NameEn = "Leads",
                    NameAr = "العملاء",
                    Href = "/crm/leads",
                    WorkspaceId = wsCrmId,
                    Resource = "crm",
                    IsActive = true,
                    Order = 1,
                },
                new MenuItem
                {
                    Id = dealsId,
                    Slug = "crm-deals",
                    NameEn = "Deals",
                    NameAr = "الصفقات",
                    Href = "/crm/deals",
                    WorkspaceId = wsCrmId,
                    Resource = "crm",
                    IsActive = true,
                    Order = 2,
                },
                new MenuItem
                {
                    Id = reportsId,
                    Slug = "analytics-reports",
                    NameEn = "Reports",
                    NameAr = "التقارير",
                    Href = "/analytics/reports",
                    WorkspaceId = wsAnalyticsId,
                    Resource = "analytics",
                    IsActive = true,
                    Order = 1,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-sales").Returns(roleId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);
        dataScope
            .GetAccessibleTenantIdsAsync("roles.view", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(Guid.NewGuid());
        caller.TenantId.Returns(TenantA);
        caller.ClaimTenantId.Returns(TenantA);
        caller.IsSuperAdmin.Returns(true);
        caller.IsSystemProtectedAdmin.Returns(true);
        caller.ImpersonatorAdminId.Returns(impersonatorId);
        caller.HasPermissionForTenant(Arg.Any<string>(), TenantA).Returns(true);

        var auditSvc = Substitute.For<IAuditService>();
        var stampSvc = Substitute.For<INavigationCacheStampService>();
        var l = CreateLocalizer();

        // 1. Atomic insert of 2 workspace policies
        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                caller
            )
        )
        {
            var validator = new LandingTargetValidator(
                new MenuItemRepository(db),
                new WorkspaceRepository(db),
                l
            );
            var upsert = new UpsertRoleWorkspaceEntriesCommandHandler(
                new RoleRepository(db),
                new AdminRepository(db, caller),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                dataScope,
                enc,
                caller,
                l,
                validator,
                auditSvc,
                stampSvc
            );

            var res = await upsert.Handle(
                new UpsertRoleWorkspaceEntriesCommand(
                    "enc-sales",
                    [
                        new RoleWorkspaceEntryPolicyItemRequest("crm", "menu:crm-leads", true),
                        new RoleWorkspaceEntryPolicyItemRequest(
                            "analytics",
                            "menu:analytics-reports",
                            false
                        ),
                    ]
                ),
                CancellationToken.None
            );

            res.IsSuccess.Should().BeTrue();
            res.Value.Should().HaveCount(2);
            res.Value[0].WorkspaceKey.Should().Be("crm");
            res.Value[0].IsEnforced.Should().BeTrue();
            res.Value[1].WorkspaceKey.Should().Be("analytics");
            res.Value[1].IsEnforced.Should().BeFalse();
        }

        // 2. Empty policies array soft-deletes both, then re-adding reactivates without unique constraint violation
        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                caller
            )
        )
        {
            var validator = new LandingTargetValidator(
                new MenuItemRepository(db),
                new WorkspaceRepository(db),
                l
            );
            var upsert = new UpsertRoleWorkspaceEntriesCommandHandler(
                new RoleRepository(db),
                new AdminRepository(db, caller),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                dataScope,
                enc,
                caller,
                l,
                validator,
                auditSvc,
                stampSvc
            );

            var cleared = await upsert.Handle(
                new UpsertRoleWorkspaceEntriesCommand("enc-sales", []),
                CancellationToken.None
            );
            cleared.IsSuccess.Should().BeTrue();
            cleared.Value.Should().BeEmpty();
        }

        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                caller
            )
        )
        {
            var validator = new LandingTargetValidator(
                new MenuItemRepository(db),
                new WorkspaceRepository(db),
                l
            );
            var upsert = new UpsertRoleWorkspaceEntriesCommandHandler(
                new RoleRepository(db),
                new AdminRepository(db, caller),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                dataScope,
                enc,
                caller,
                l,
                validator,
                auditSvc,
                stampSvc
            );

            var reactivated = await upsert.Handle(
                new UpsertRoleWorkspaceEntriesCommand(
                    "enc-sales",
                    [new RoleWorkspaceEntryPolicyItemRequest("crm", "menu:crm-deals", false)]
                ),
                CancellationToken.None
            );
            reactivated.IsSuccess.Should().BeTrue();
            reactivated.Value.Should().ContainSingle(p => p.MenuItemSlug == "crm-deals");

            var del = new DeleteRoleWorkspaceEntryCommandHandler(
                new RoleRepository(db),
                new AdminRepository(db, caller),
                new WorkspaceRepository(db),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                dataScope,
                enc,
                caller,
                l,
                auditSvc,
                stampSvc
            );
            (
                await del.Handle(
                    new DeleteRoleWorkspaceEntryCommand("enc-sales", "crm"),
                    CancellationToken.None
                )
            )
                .IsSuccess.Should()
                .BeTrue();
            (
                await del.Handle(
                    new DeleteRoleWorkspaceEntryCommand("enc-sales", "crm"),
                    CancellationToken.None
                )
            )
                .IsSuccess.Should()
                .BeTrue();

            var count = await db
                .RoleWorkspaceEntryPolicies.IgnoreQueryFilters()
                .CountAsync(p => p.RoleId == roleId);
            count.Should().Be(2);
        }

        await auditSvc
            .Received()
            .LogEntityChangeAsync(
                "role.workspace_entries.updated",
                "RoleWorkspaceEntryPolicy",
                roleId.ToString("D"),
                Arg.Any<string?>(),
                Arg.Is<string?>(s => s != null && s.Contains(impersonatorId.ToString())),
                "WorkspaceEntryPolicies",
                Arg.Any<CancellationToken>()
            );
        await auditSvc
            .Received(1)
            .LogEntityChangeAsync(
                "role.workspace_entries.deleted",
                "RoleWorkspaceEntryPolicy",
                roleId.ToString("D"),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                "WorkspaceEntryPolicies",
                Arg.Any<CancellationToken>()
            );

        await stampSvc.Received().BumpTenantAsync(TenantA, Arg.Any<CancellationToken>());
        await stampSvc.DidNotReceive().BumpGlobalAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetRoleWorkspaceEntries_FlagsIsStaleWhenRoleLosesPermission_AndAssignPermissionsAuditsStalePolicy()
    {
        var roleId = Guid.NewGuid();
        var permId = Guid.NewGuid();
        var wsId = Guid.NewGuid();
        var menuId = Guid.NewGuid();

        var role = new Role
        {
            Id = roleId,
            TenantId = TenantA,
            NameEn = "Sales",
            NameAr = "مبيعات",
            Code = "SALES",
            Priority = 10,
        };
        var ws = new Workspace
        {
            Id = wsId,
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            IsEnabled = true,
            ContextScope = WorkspaceContextScope.TenantOnly,
            RequiredPermission = "crm.view",
        };
        var mi = new MenuItem
        {
            Id = menuId,
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            WorkspaceId = wsId,
            Resource = "crm",
            IsActive = true,
        };
        var policy = RoleWorkspaceEntryPolicy.Create(roleId, wsId, menuId, isEnforced: true);
        policy.Workspace = ws;
        policy.MenuItem = mi;

        var wsRepo = Substitute.For<IWorkspaceRepository>();
        wsRepo.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(ws);
        wsRepo.GetByIdAsync(wsId, Arg.Any<CancellationToken>()).Returns(ws);
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo.GetBySlugAsync("crm-leads", Arg.Any<CancellationToken>()).Returns(mi);

        var validator = new LandingTargetValidator(menuRepo, wsRepo, CreateLocalizer());
        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        roleRepo.GetByIdAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);

        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo.GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>()).Returns([policy]);

        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-role").Returns(roleId);

        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.view", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.view");
        var getHandler = new GetRoleWorkspaceEntriesQueryHandler(
            roleRepo,
            rolePolicyRepo,
            dataScope,
            enc,
            caller,
            CreateLocalizer(),
            validator
        );

        var getResult = await getHandler.Handle(
            new GetRoleWorkspaceEntriesQuery("enc-role"),
            CancellationToken.None
        );

        getResult.IsSuccess.Should().BeTrue();
        getResult.Value.Should().ContainSingle(p => p.IsStale && p.WorkspaceKey == "crm");

        // AssignPermissionsToRole stripping permission emits role.stale_landing_policy + bumps tenant nav cache stamp
        var permRepo = Substitute.For<IPermissionRepository>();
        var otherPermId = Guid.NewGuid();
        permRepo
            .GetFilteredAsync(Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns([
                new Permission
                {
                    Id = otherPermId,
                    Resource = "dashboard",
                    Action = "view",
                    NameEn = "Dash",
                    NameAr = "لوحة",
                },
            ]);
        var rolePermRepo = Substitute.For<IRolePermissionRepository>();
        rolePermRepo
            .GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>())
            .Returns([new RolePermission { RoleId = roleId, PermissionId = permId }]);

        var guardian = Substitute.For<ITenantGuardianService>();
        guardian
            .ValidateRolePermissionChange(roleId, Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        var reqFields = Substitute.For<ICustomFieldRequiredFieldsQuery>();
        reqFields
            .GetRequiredFieldKeysAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        var auditSvc = Substitute.For<IAuditService>();
        var stampSvc = Substitute.For<INavigationCacheStampService>();
        var assignCaller = Substitute.For<ICurrentUser>();
        assignCaller.Id.Returns(Guid.NewGuid());
        assignCaller.IsSystemProtectedAdmin.Returns(true);
        assignCaller.HasPermissionForTenant(Arg.Any<string>(), Arg.Any<Guid?>()).Returns(true);
        assignCaller.HasPermission(Arg.Any<string>()).Returns(true);

        var tenantPermRepo = Substitute.For<ITenantPermissionRepository>();
        tenantPermRepo
            .GetPermissionIdsForTenantAsync(TenantA, Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());

        var assignUnitOfWork = Substitute.For<IIdentityUnitOfWork>();
        assignUnitOfWork
            .ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<bool>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<bool>>>>()(CancellationToken.None)
            );

        var assignHandler = new AssignPermissionsToRoleCommandHandler(
            roleRepo,
            permRepo,
            rolePermRepo,
            tenantPermRepo,
            enc,
            assignUnitOfWork,
            assignCaller,
            Substitute.For<IRoleAuditService>(),
            guardian,
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ICacheService>(),
            CreateLocalizer(),
            reqFields,
            Substitute.For<IAdminRepository>(),
            validator,
            Substitute.For<ILogger<AssignPermissionsToRoleCommandHandler>>(),
            auditSvc,
            rolePolicyRepo,
            stampSvc
        );

        var assignRes = await assignHandler.Handle(
            new AssignPermissionsToRoleCommand("enc-role", []),
            CancellationToken.None
        );

        assignRes.IsSuccess.Should().BeTrue();
        await auditSvc
            .Received()
            .LogSecurityEventAsync(
                "role.stale_landing_policy",
                Arg.Is<string?>(s =>
                    s != null && s.Contains("Workspace=crm") && s.Contains("Target=menu:crm-leads")
                ),
                Arg.Any<CancellationToken>()
            );
        await stampSvc.Received(1).BumpTenantAsync(TenantA, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpsertValidator_NullPoliciesOrNullItem_FailsValidationWithoutNre_AndGetFlagsCrossWorkspaceDriftWithoutValidator()
    {
        var validator = new UpsertRoleWorkspaceEntriesCommandValidator();

        var nullListRes = validator.Validate(
            new UpsertRoleWorkspaceEntriesCommand("enc-role", null!)
        );
        nullListRes.IsValid.Should().BeFalse();

        var nullItemRes = validator.Validate(
            new UpsertRoleWorkspaceEntriesCommand("enc-role", [null!])
        );
        nullItemRes.IsValid.Should().BeFalse();

        var roleId = Guid.NewGuid();
        var wsCrmId = Guid.NewGuid();
        var wsOtherId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = TenantA,
            NameEn = "Sales",
            NameAr = "مبيعات",
            Code = "SALES",
            Priority = 10,
        };
        var wsCrm = new Workspace
        {
            Id = wsCrmId,
            Key = "crm",
            NameEn = "CRM",
            NameAr = "CRM",
            IsEnabled = true,
        };
        var driftedMenu = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "other-leaf",
            NameEn = "Other",
            NameAr = "آخر",
            Href = "/other/leaf",
            WorkspaceId = wsOtherId,
            IsActive = true,
        };
        var policy = RoleWorkspaceEntryPolicy.Create(
            roleId,
            wsCrmId,
            driftedMenu.Id,
            isEnforced: true
        );
        policy.Workspace = wsCrm;
        policy.MenuItem = driftedMenu;

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo.GetByRoleIdAsync(roleId, Arg.Any<CancellationToken>()).Returns([policy]);
        var enc = Substitute.For<IIdEncryptionService>();
        enc.TryDecrypt("enc-role").Returns(roleId);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.view", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var getHandler = new GetRoleWorkspaceEntriesQueryHandler(
            roleRepo,
            rolePolicyRepo,
            dataScope,
            enc,
            FakeCurrentUser.Authenticated().ForTenant(TenantA).WithPermissions("roles.view"),
            CreateLocalizer(),
            landingTargetValidator: null
        );

        var res = await getHandler.Handle(
            new GetRoleWorkspaceEntriesQuery("enc-role"),
            CancellationToken.None
        );
        res.IsSuccess.Should().BeTrue();
        res.Value.Should().ContainSingle(p => p.WorkspaceKey == "crm" && p.IsStale);
    }
}
