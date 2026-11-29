using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Infrastructure.Database;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.DTOs.Account;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Infrastructure.Persistence;
using Identity.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TestCommon.Authorization;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Tests for personal per-workspace start-page commands
/// (<see cref="SetAdminWorkspaceEntryCommandHandler"/> and <see cref="ResetAdminWorkspaceEntryCommandHandler"/>),
/// covering impersonation blocking, server-derived contextKey isolation, RBAC/rail/static-leaf validation,
/// role enforcement blocking (with Super Admin immunity), soft-delete reactivation, RowVersion conflicts,
/// and per-user cache stamp isolation.
/// </summary>
public sealed class AdminWorkspaceEntryCommandsTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ChildTenant = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static ILocalizer CreateLocalizer()
    {
        var l = Substitute.For<ILocalizer>();
        l[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        l[Arg.Any<string>(), Arg.Any<object>()].Returns(ci => ci.Arg<string>());
        l.NotFound(Arg.Any<string>()).Returns(ci => $"notFound:{ci.Arg<string>()}");
        return l;
    }

    private static MenuAccessEvaluationResult BuildEvaluation(
        Guid crmWsId,
        Guid leadsItemId,
        Guid analyticsWsId,
        Guid analyticsDynItemId,
        Guid hiddenItemId,
        Guid deniedItemId,
        bool lockAnalytics = false,
        IReadOnlyList<Role>? scopedRoles = null
    )
    {
        var crmWs = new Workspace
        {
            Id = crmWsId,
            Key = "crm",
            NameEn = "CRM",
            NameAr = "المبيعات",
            IsEnabled = true,
            ContextScope = WorkspaceContextScope.TenantOnly,
        };
        var analyticsWs = new Workspace
        {
            Id = analyticsWsId,
            Key = "analytics",
            NameEn = "Analytics",
            NameAr = "التحليلات",
            IsEnabled = true,
            ContextScope = WorkspaceContextScope.TenantOnly,
        };

        var leadsItem = new MenuItem
        {
            Id = leadsItemId,
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            WorkspaceId = crmWsId,
            IsActive = true,
            Order = 1,
        };
        var hiddenItem = new MenuItem
        {
            Id = hiddenItemId,
            Slug = "crm-hidden",
            NameEn = "Hidden",
            NameAr = "مخفي",
            Href = "/crm/hidden",
            WorkspaceId = crmWsId,
            IsActive = true,
            Order = 2,
        };
        var deniedItem = new MenuItem
        {
            Id = deniedItemId,
            Slug = "crm-billing",
            NameEn = "Billing",
            NameAr = "الفواتير",
            Href = "/crm/billing",
            WorkspaceId = crmWsId,
            IsActive = true,
            Order = 3,
        };
        var dynItem = new MenuItem
        {
            Id = analyticsDynItemId,
            Slug = "analytics-detail",
            NameEn = "Detail",
            NameAr = "تفاصيل",
            Href = "/analytics/reports/[id]",
            WorkspaceId = analyticsWsId,
            IsActive = true,
            Order = 1,
        };

        var evalLeads = new EvaluatedMenuItem(
            leadsItem,
            crmWs,
            "crm",
            "/crm/leads",
            MenuAccessState.Authorized,
            null,
            true,
            false,
            false,
            ["view"]
        );
        var evalHidden = new EvaluatedMenuItem(
            hiddenItem,
            crmWs,
            "crm",
            "/crm/hidden",
            MenuAccessState.Authorized,
            null,
            true,
            false,
            IsHiddenInSidebar: true,
            ["view"]
        );
        var evalDenied = new EvaluatedMenuItem(
            deniedItem,
            crmWs,
            "crm",
            "/crm/billing",
            MenuAccessState.FeatureDisabled,
            null,
            true,
            false,
            false,
            []
        );
        var evalDyn = new EvaluatedMenuItem(
            dynItem,
            analyticsWs,
            "analytics",
            "/analytics/reports/[id]",
            MenuAccessState.Authorized,
            null,
            true,
            false,
            false,
            ["view"]
        );

        var evalCrmWs = new EvaluatedWorkspace(
            crmWs,
            IsIncludedInRail: true,
            IsLocked: false,
            LockReason: null,
            EffectivePlatformHomeRoute: "/crm/leads",
            AccessibleVisibleItemCount: 1,
            SidebarVisibleItems: [evalLeads],
            AllEvaluatedItems: [evalLeads, evalHidden, evalDenied]
        );
        var evalAnalyticsWs = new EvaluatedWorkspace(
            analyticsWs,
            IsIncludedInRail: true,
            IsLocked: lockAnalytics,
            LockReason: lockAnalytics ? "LockedFeature" : null,
            EffectivePlatformHomeRoute: "/analytics/reports/[id]",
            AccessibleVisibleItemCount: lockAnalytics ? 0 : 1,
            SidebarVisibleItems: lockAnalytics ? [] : [evalDyn],
            AllEvaluatedItems: [evalDyn]
        );

        return new MenuAccessEvaluationResult(
            Workspaces: [evalCrmWs, evalAnalyticsWs],
            WorkspaceById: new Dictionary<Guid, EvaluatedWorkspace>
            {
                [crmWsId] = evalCrmWs,
                [analyticsWsId] = evalAnalyticsWs,
            },
            AllEvaluatedItems: [evalLeads, evalHidden, evalDenied, evalDyn],
            AuthorizedRoutes: ["/crm/leads", "/crm/hidden", "/analytics/reports/[id]"],
            WorkspaceRouteMap: new Dictionary<string, IReadOnlyList<string>>(),
            RouteDescriptors: [],
            UnlockedFeatureFlags: new HashSet<string>(),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
            ScopedRoles: scopedRoles ?? []
        );
    }

    [Fact]
    public async Task SetAndReset_RejectImpersonatingAdmin_With403()
    {
        var caller = Substitute.For<ICurrentUser>();
        caller.Id.Returns(Guid.NewGuid());
        caller.IsImpersonating.Returns(true);
        caller.ImpersonatorAdminId.Returns(Guid.NewGuid());

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        var prefRepo = Substitute.For<IAdminWorkspaceEntryPreferenceRepository>();
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        var uow = Substitute.For<IIdentityUnitOfWork>();
        var l = CreateLocalizer();

        var setHandler = new SetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            prefRepo,
            rolePolicyRepo,
            uow,
            l
        );
        var resetHandler = new ResetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            prefRepo,
            rolePolicyRepo,
            uow,
            l
        );

        var setResult = await setHandler.Handle(
            new SetAdminWorkspaceEntryCommand(
                "crm",
                new SetAdminWorkspaceEntryRequest("menu:crm-leads")
            ),
            CancellationToken.None
        );
        var resetResult = await resetHandler.Handle(
            new ResetAdminWorkspaceEntryCommand("crm"),
            CancellationToken.None
        );

        setResult.IsFailure.Should().BeTrue();
        setResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        resetResult.IsFailure.Should().BeTrue();
        resetResult.Error.Code.Should().Be(ErrorCodes.ImpersonationWriteForbidden);
        await evalSvc.DidNotReceive().EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Set_RejectsLockedWorkspace_HiddenItem_UnauthorizedItem_DynamicRoute_AndCrossWorkspaceItem()
    {
        var crmWsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var analyticsWsId = Guid.NewGuid();
        var dynId = Guid.NewGuid();
        var hiddenId = Guid.NewGuid();
        var deniedId = Guid.NewGuid();
        var eval = BuildEvaluation(
            crmWsId,
            leadsId,
            analyticsWsId,
            dynId,
            hiddenId,
            deniedId,
            lockAnalytics: true
        );

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);

        var handler = new SetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            CreateLocalizer()
        );

        var invalidTargets = new[]
        {
            ("analytics", "menu:analytics-detail"), // locked workspace
            ("crm", "menu:crm-hidden"), // hidden in sidebar
            ("crm", "menu:crm-billing"), // missing permission
            ("crm", "menu:analytics-detail"), // cross-workspace menu item
            ("crm", "workspace:crm"), // non-menu target
            ("crm", "menu:does-not-exist"), // unknown slug
        };

        foreach (var (wsKey, target) in invalidTargets)
        {
            var res = await handler.Handle(
                new SetAdminWorkspaceEntryCommand(wsKey, new SetAdminWorkspaceEntryRequest(target)),
                CancellationToken.None
            );
            res.IsFailure.Should().BeTrue($"target {wsKey}/{target} should be rejected");
            res.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
        }

        // Even when analytics is unlocked, dynamic template segment [id] is rejected.
        var unlockedDynEval = BuildEvaluation(
            crmWsId,
            leadsId,
            analyticsWsId,
            dynId,
            hiddenId,
            deniedId,
            lockAnalytics: false
        );
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(unlockedDynEval);
        var dynRes = await handler.Handle(
            new SetAdminWorkspaceEntryCommand(
                "analytics",
                new SetAdminWorkspaceEntryRequest("menu:analytics-detail")
            ),
            CancellationToken.None
        );
        dynRes.IsFailure.Should().BeTrue();
        dynRes.Error.Code.Should().Be(ErrorCodes.InvalidLandingTarget);
    }

    [Fact]
    public async Task SetAndReset_NonSuperAdminBlockedWhenRoleEnforced_TenantSuperAdminDrillDownImmune()
    {
        var crmWsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            NameEn = "Staff",
            NameAr = "موظف",
            Code = "STAFF",
            Priority = 10,
            IsTenantSuperAdmin = false,
        };
        var eval = BuildEvaluation(
            crmWsId,
            leadsId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            scopedRoles: [role]
        );

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                RoleWorkspaceEntryPolicy.Create(role.Id, crmWsId, leadsId, isEnforced: true),
            ]);

        var nonSuperCaller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var l = CreateLocalizer();
        var setNonSuper = new SetAdminWorkspaceEntryCommandHandler(
            nonSuperCaller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            l
        );
        var delNonSuper = new ResetAdminWorkspaceEntryCommandHandler(
            nonSuperCaller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            l
        );

        var setBlocked = await setNonSuper.Handle(
            new SetAdminWorkspaceEntryCommand(
                "crm",
                new SetAdminWorkspaceEntryRequest("menu:crm-leads")
            ),
            CancellationToken.None
        );
        var delBlocked = await delNonSuper.Handle(
            new ResetAdminWorkspaceEntryCommand("crm"),
            CancellationToken.None
        );

        setBlocked.IsFailure.Should().BeTrue();
        setBlocked.Error.Code.Should().Be(ErrorCodes.Forbidden);
        setBlocked
            .Error.Message.Should()
            .Be(
                "This workspace's start page is enforced by an assigned role and cannot be overridden personally."
            );
        delBlocked.IsFailure.Should().BeTrue();
        delBlocked.Error.Code.Should().Be(ErrorCodes.Forbidden);
        delBlocked
            .Error.Message.Should()
            .Be(
                "This workspace's start page is enforced by an assigned role and cannot be overridden personally."
            );

        // Tenant Super Admin drilled down into ChildTenant remains immune to secondary enforced roles
        var tenantSuperCaller = Substitute.For<ICurrentUser>();
        tenantSuperCaller.Id.Returns(Guid.NewGuid());
        tenantSuperCaller.IsSuperAdmin.Returns(true);
        tenantSuperCaller.IsSystemProtectedAdmin.Returns(false);
        tenantSuperCaller.IsMembershipContext.Returns(false);
        tenantSuperCaller.ClaimTenantId.Returns(TenantA);
        tenantSuperCaller.ContextTenantId.Returns(ChildTenant);

        var stampSvc = Substitute.For<INavigationCacheStampService>();
        var setTenantSuper = new SetAdminWorkspaceEntryCommandHandler(
            tenantSuperCaller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            l,
            stampSvc
        );

        var allowed = await setTenantSuper.Handle(
            new SetAdminWorkspaceEntryCommand(
                "crm",
                new SetAdminWorkspaceEntryRequest("menu:crm-leads")
            ),
            CancellationToken.None
        );

        allowed.IsSuccess.Should().BeTrue();
        allowed.Value.ContextKey.Should().Be(ChildTenant.ToString("D").ToLowerInvariant());
        await stampSvc
            .Received(1)
            .BumpUserAsync(tenantSuperCaller.Id!.Value, Arg.Any<CancellationToken>());
        await stampSvc
            .DidNotReceive()
            .BumpTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await stampSvc.DidNotReceive().BumpGlobalAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SetAndReset_SqlitePersistence_ContextIsolation_Reactivation_Concurrency_AndCacheStampOnlyUser()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();

        var adminId = Guid.NewGuid();
        var crmWsId = Guid.NewGuid();
        var leadsId = Guid.NewGuid();
        var dealsId = Guid.NewGuid();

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
            seedDb.Admins.Add(
                new Admin
                {
                    Id = adminId,
                    TenantId = TenantA,
                    Username = "ws_admin",
                    Email = "ws@club.test",
                    PasswordHash = "HASH",
                    IsActive = true,
                }
            );
            seedDb.Workspaces.Add(
                new Workspace
                {
                    Id = crmWsId,
                    Key = "crm",
                    NameEn = "CRM",
                    NameAr = "المبيعات",
                    Type = WorkspaceType.Module,
                    ContextScope = WorkspaceContextScope.Both,
                    IsEnabled = true,
                    SortOrder = 1,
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
                    WorkspaceId = crmWsId,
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
                    WorkspaceId = crmWsId,
                    IsActive = true,
                    Order = 2,
                }
            );
            await seedDb.SaveChangesAsync();
        }

        var crmWs = new Workspace
        {
            Id = crmWsId,
            Key = "crm",
            NameEn = "CRM",
            NameAr = "المبيعات",
            IsEnabled = true,
        };
        var leadsItem = new MenuItem
        {
            Id = leadsId,
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            WorkspaceId = crmWsId,
            IsActive = true,
        };
        var dealsItem = new MenuItem
        {
            Id = dealsId,
            Slug = "crm-deals",
            NameEn = "Deals",
            NameAr = "الصفقات",
            Href = "/crm/deals",
            WorkspaceId = crmWsId,
            IsActive = true,
        };
        var evalLeads = new EvaluatedMenuItem(
            leadsItem,
            crmWs,
            "crm",
            "/crm/leads",
            MenuAccessState.Authorized,
            null,
            false,
            false,
            false,
            ["view"]
        );
        var evalDeals = new EvaluatedMenuItem(
            dealsItem,
            crmWs,
            "crm",
            "/crm/deals",
            MenuAccessState.Authorized,
            null,
            false,
            false,
            false,
            ["view"]
        );
        var evalWs = new EvaluatedWorkspace(
            crmWs,
            true,
            false,
            null,
            "/crm/leads",
            2,
            [evalLeads, evalDeals],
            [evalLeads, evalDeals]
        );
        var eval = new MenuAccessEvaluationResult(
            [evalWs],
            new Dictionary<Guid, EvaluatedWorkspace> { [crmWsId] = evalWs },
            [evalLeads, evalDeals],
            ["/crm/leads", "/crm/deals"],
            new Dictionary<string, IReadOnlyList<string>>(),
            [],
            new HashSet<string>(),
            new Dictionary<Guid, TenantMenuOverride>()
        );
        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);

        var stampSvc = Substitute.For<INavigationCacheStampService>();
        var platformCaller = Substitute.For<ICurrentUser>();
        platformCaller.Id.Returns(adminId);
        platformCaller.ClaimTenantId.Returns((Guid?)null);
        platformCaller.ContextTenantId.Returns((Guid?)null);
        platformCaller.TenantId.Returns((Guid?)null);

        // 1. Save in platform context
        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                platformCaller
            )
        )
        {
            var handler = new SetAdminWorkspaceEntryCommandHandler(
                platformCaller,
                evalSvc,
                new AdminWorkspaceEntryPreferenceRepository(db),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                CreateLocalizer(),
                stampSvc
            );
            var created = await handler.Handle(
                new SetAdminWorkspaceEntryCommand(
                    "crm",
                    new SetAdminWorkspaceEntryRequest("menu:crm-leads")
                ),
                CancellationToken.None
            );
            created.IsSuccess.Should().BeTrue();
            created.Value.ContextKey.Should().Be(AdminWorkspaceEntryPreference.PlatformContextKey);
        }

        // 2. Save in TenantA context independently
        var tenantACaller = FakeCurrentUser.Authenticated().ForTenant(TenantA).WithId(adminId);
        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                tenantACaller
            )
        )
        {
            var handler = new SetAdminWorkspaceEntryCommandHandler(
                tenantACaller,
                evalSvc,
                new AdminWorkspaceEntryPreferenceRepository(db),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                CreateLocalizer(),
                stampSvc
            );
            var tenantCreated = await handler.Handle(
                new SetAdminWorkspaceEntryCommand(
                    "crm",
                    new SetAdminWorkspaceEntryRequest("menu:crm-deals")
                ),
                CancellationToken.None
            );
            tenantCreated.IsSuccess.Should().BeTrue();
            tenantCreated.Value.ContextKey.Should().Be(TenantA.ToString("D").ToLowerInvariant());

            // Wrong RowVersion triggers 409 Conflict
            var conflict = await handler.Handle(
                new SetAdminWorkspaceEntryCommand(
                    "crm",
                    new SetAdminWorkspaceEntryRequest("menu:crm-leads", [9, 9, 9])
                ),
                CancellationToken.None
            );
            conflict.IsFailure.Should().BeTrue();
            conflict.Error.Code.Should().Be(ErrorCodes.ConcurrencyConflict);
        }

        // 3. Soft-delete platform preference, then reactivate in place under UX_ADMIN_WS_ENTRY_PREF
        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                platformCaller
            )
        )
        {
            var prefRepo = new AdminWorkspaceEntryPreferenceRepository(db);
            var rolePolicyRepo = new RoleWorkspaceEntryPolicyRepository(db);
            var uow = new IdentityUnitOfWork(db);
            var delHandler = new ResetAdminWorkspaceEntryCommandHandler(
                platformCaller,
                evalSvc,
                prefRepo,
                rolePolicyRepo,
                uow,
                CreateLocalizer(),
                stampSvc
            );
            (
                await delHandler.Handle(
                    new ResetAdminWorkspaceEntryCommand("crm"),
                    CancellationToken.None
                )
            )
                .IsSuccess.Should()
                .BeTrue();

            // Idempotent repeat DELETE returns Success
            (
                await delHandler.Handle(
                    new ResetAdminWorkspaceEntryCommand("crm"),
                    CancellationToken.None
                )
            )
                .IsSuccess.Should()
                .BeTrue();
        }

        await using (
            var db = new SqlServerIdentityDbContext(
                options,
                new DatabaseOptions { Provider = "SqlServer" },
                platformCaller
            )
        )
        {
            var handler = new SetAdminWorkspaceEntryCommandHandler(
                platformCaller,
                evalSvc,
                new AdminWorkspaceEntryPreferenceRepository(db),
                new RoleWorkspaceEntryPolicyRepository(db),
                new IdentityUnitOfWork(db),
                CreateLocalizer(),
                stampSvc
            );
            var reactivated = await handler.Handle(
                new SetAdminWorkspaceEntryCommand(
                    "crm",
                    new SetAdminWorkspaceEntryRequest("menu:crm-deals")
                ),
                CancellationToken.None
            );
            reactivated.IsSuccess.Should().BeTrue();
            reactivated.Value.MenuItemSlug.Should().Be("crm-deals");

            var allPlatformAndTenant = await db
                .AdminWorkspaceEntryPreferences.IgnoreQueryFilters()
                .Where(p => p.AdminId == adminId)
                .ToListAsync();
            allPlatformAndTenant.Should().HaveCount(2);
            allPlatformAndTenant.Should().OnlyContain(p => !p.IsDeleted);
        }

        await stampSvc
            .DidNotReceive()
            .BumpTenantAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await stampSvc.DidNotReceive().BumpGlobalAsync(Arg.Any<CancellationToken>());
    }
}
