using System.Reflection;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using WorkspaceContextScope = Identity.Domain.Entities.WorkspaceContextScope;
using WorkspaceType = Identity.Domain.Entities.WorkspaceType;

namespace Identity.Application.Tests;

public sealed class MenuUnifiedAuthorizationTests
{
    private readonly IMenuItemRepository _menus = Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenus = Substitute.For<IRoleMenuItemRepository>();
    private readonly IUserRepository _admins = Substitute.For<IUserRepository>();
    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IAdminWorkspacePinRepository _pins =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly IAdminPermissionCache _permCache = Substitute.For<IAdminPermissionCache>();

    public MenuUnifiedAuthorizationTests()
    {
        _roleMenus
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<RoleMenuItem>());
        _pins
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<UserWorkspacePin>());
        _permCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(
                new HashSet<string>(
                    ["tenants.view", "editions.view"],
                    StringComparer.OrdinalIgnoreCase
                )
            );
        _ids.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
    }

    [Fact]
    public void OptionC_Removal_VerifiedOnMenuContractsAndRouteResponse()
    {
        typeof(MenuItem).GetProperty("SupportsTenantGuidance").Should().BeNull();
        typeof(MenuItemDefinition).GetProperty("SupportsTenantGuidance").Should().BeNull();
        typeof(AuthorizedRoutesResponse)
            .GetProperty(nameof(AuthorizedRoutesResponse.RouteDescriptors))
            .Should()
            .NotBeNull();
    }

    [Fact]
    public async Task RouteDescriptors_EmitAllFourAccessStatesAccurately()
    {
        var adminId = Guid.NewGuid();
        var adminWs = CreateWorkspace(
            "admin",
            WorkspaceType.Admin,
            WorkspaceContextScope.Both,
            platformHome: "/overview"
        );
        var crmWs = CreateWorkspace("crm", WorkspaceType.Module, WorkspaceContextScope.TenantOnly);

        var okItem = CreateItem(adminWs.Id, "overview", "/overview");
        var tenantReqItem = CreateItem(
            crmWs.Id,
            "crm-leads",
            "/crm/leads",
            resource: "crm.leads.view",
            requiresTenant: true
        );
        var platformReqItem = CreateItem(
            adminWs.Id,
            "tenants",
            "/tenants",
            resource: "tenants.view",
            requiresPlatform: true
        );
        var featDisabledItem = CreateItem(
            adminWs.Id,
            "ai-beta",
            "/ai/beta",
            featureFlag: "AI.Beta"
        );

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([adminWs, crmWs]);
        _menus
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([okItem, tenantReqItem, platformReqItem, featDisabledItem]);

        // Scenario A: Tenantless non-protected platform admin with permissions -> authorized, tenant_context_required, feature_disabled
        _currentUser.Id.Returns(adminId);
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.Permissions.Returns(["crm.leads.view", "tenants.view"]);

        var routesHandler = CreateRoutesHandler();
        var noTenantResult = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );

        noTenantResult.IsSuccess.Should().BeTrue();
        noTenantResult
            .Value.RouteDescriptors.Should()
            .Contain(d => d.Route == "/overview" && d.AccessState == MenuAccessState.Authorized);
        noTenantResult
            .Value.RouteDescriptors.Should()
            .Contain(d => d.Route == "/tenants" && d.AccessState == MenuAccessState.Authorized);
        noTenantResult
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/crm/leads"
                && d.AccessState == MenuAccessState.TenantContextRequired
                && d.RequiresTenantContext
            );
        noTenantResult
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/ai/beta"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "AI.Beta"
            );

        // Scenario B: Platform admin drilled into TenantA with platform-required item -> platform_context_required
        var tenantA = Guid.NewGuid();
        _currentUser.ContextTenantId.Returns(tenantA);
        _features
            .IsEnabledAsync(tenantA, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var drilledResult = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );

        drilledResult.IsSuccess.Should().BeTrue();
        drilledResult
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/tenants" && d.AccessState == MenuAccessState.PlatformContextRequired
            );
        drilledResult
            .Value.RouteDescriptors.Should()
            .Contain(d => d.Route == "/crm/leads" && d.AccessState == MenuAccessState.Authorized);
    }

    [Fact]
    public async Task AncestorCascade_PropagatesFeatureFlagResourceContextAndTenantScopeToChildren()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var ws = CreateWorkspace("admin", WorkspaceType.Admin, WorkspaceContextScope.Both);
        var parentFeature = CreateItem(
            ws.Id,
            "parent-group",
            null,
            resource: "reports.view",
            featureFlag: "Analytics.Pro",
            tenantScopeJson: $"[\"{tenantA}\"]"
        );
        var childPage = CreateItem(ws.Id, "child-page", "/reports/pro", parentId: parentFeature.Id);

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([ws]);
        _menus.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([parentFeature, childPage]);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.ContextTenantId.Returns(tenantA);
        _currentUser.Permissions.Returns(["reports.view"]);
        _features
            .IsEnabledAsync(tenantA, "Analytics.Pro", Arg.Any<CancellationToken>())
            .Returns(false);

        var routesResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);
        routesResult
            .Value.RouteDescriptors.Should()
            .ContainSingle(d =>
                d.Route == "/reports/pro"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "Analytics.Pro"
            );

        // Wrong tenant fails parent TenantScopeJson even with feature enabled
        _currentUser.ContextTenantId.Returns(tenantB);
        _features
            .IsEnabledAsync(tenantB, "Analytics.Pro", Arg.Any<CancellationToken>())
            .Returns(true);
        var wrongTenantResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);
        wrongTenantResult
            .Value.RouteDescriptors.Should()
            .NotContain(d => d.Route == "/reports/pro");

        // Right tenant without permission fails parent PBAC
        _currentUser.ContextTenantId.Returns(tenantA);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _features
            .IsEnabledAsync(tenantA, "Analytics.Pro", Arg.Any<CancellationToken>())
            .Returns(true);
        var noPermResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);
        noPermResult.Value.RouteDescriptors.Should().NotContain(d => d.Route == "/reports/pro");
    }

    [Fact]
    public async Task RoleMenuItem_IsVisibleTrueNeverEscalates_AndIsVisibleFalseHidesMenuAndRoute()
    {
        var adminId = Guid.NewGuid();
        var roleId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var ws = CreateWorkspace("admin", WorkspaceType.Admin, WorkspaceContextScope.Both);
        var gatedItem = CreateItem(ws.Id, "billing", "/billing", resource: "billing.view");
        var hiddenByRoleItem = CreateItem(ws.Id, "audit", "/audit", resource: "audit.view");

        _admins
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new global::Identity.Domain.Entities.User
                {
                    Id = adminId,
                    AdminRoles =
                    [
                        new UserRole
                        {
                            AdminId = adminId,
                            RoleId = roleId,
                            IsActive = true,
                        },
                    ],
                }
            );
        _roleMenus
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([
                new RoleMenuItem
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    MenuItemId = gatedItem.Id,
                    IsVisible = true,
                },
                new RoleMenuItem
                {
                    Id = Guid.NewGuid(),
                    RoleId = roleId,
                    MenuItemId = hiddenByRoleItem.Id,
                    IsVisible = false,
                },
            ]);
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([ws]);
        _menus
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([gatedItem, hiddenByRoleItem]);
        _currentUser.Id.Returns(adminId);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.Permissions.Returns(["audit.view"]); // lacks billing.view, holds audit.view

        var navResult = await CreateNavHandler()
            .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
        var routesResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        navResult.Value.MenuItems.Should().BeEmpty();
        routesResult.Value.Routes.Should().BeEmpty();
    }

    [Fact]
    public async Task NonProtectedSuperAdminDrillDown_MatchesFeatureCheckBehaviorAcrossNavRoutesWorkspaces()
    {
        var tenantId = Guid.NewGuid();
        var modWs = CreateWorkspace(
            "academy",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            featureFlag: "Academy.Access"
        );
        var academyItem = CreateItem(
            modWs.Id,
            "athletes",
            "/academy/athletes",
            featureFlag: "Academy.Access"
        );

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([modWs]);
        _menus.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([academyItem]);
        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ContextTenantId.Returns(tenantId);
        _features
            .IsEnabledAsync(tenantId, "Academy.Access", Arg.Any<CancellationToken>())
            .Returns(false);

        var routesResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);
        var wsResult = await CreateWorkspacesHandler()
            .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);
        var navResult = await CreateNavHandler()
            .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);

        routesResult.Value.Routes.Should().NotContain("/academy/athletes");
        routesResult
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/academy/athletes"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "Academy.Access"
            );

        wsResult
            .Value.Should()
            .ContainSingle(w =>
                w.WorkspaceKey == "academy"
                && w.IsLocked
                && w.LockReason == "SubscriptionRequired"
                && w.AccessibleItemCount == 0
            );
        navResult
            .Value.WorkspaceGroups.Should()
            .ContainSingle(g =>
                g.WorkspaceKey == "academy" && g.IsLocked && g.LockReason == "SubscriptionRequired"
            );
    }

    [Fact]
    public async Task RetiredMenuOverrides_AndPlatformHomeRouteSuppressionWorkConsistently()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var adminWs = CreateWorkspace(
            "admin",
            WorkspaceType.Admin,
            WorkspaceContextScope.Both,
            homeRoute: "/overview",
            platformHome: "/platform-overview"
        );
        var crmWs = CreateWorkspace(
            "crm",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/crm"
        );

        var visibleItem = CreateItem(adminWs.Id, "overview", "/overview");
        var reportsItem = CreateItem(adminWs.Id, "reports", "/reports");
        var orphanNoWorkspaceItem = CreateItem(null, "standalone", "/standalone");

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([adminWs, crmWs]);
        _menus
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([visibleItem, reportsItem, orphanNoWorkspaceItem]);

        _currentUser.Id.Returns(adminId);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.ContextTenantId.Returns(tenantId);

        var navResult = await CreateNavHandler()
            .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
        var routesResult = await CreateRoutesHandler()
            .Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);
        var wsResult = await CreateWorkspacesHandler()
            .Handle(new GetAuthorizedWorkspacesQuery(), CancellationToken.None);

        navResult.Value.MenuItems.Should().Contain(m => m.Slug == "overview");
        navResult.Value.MenuItems.Should().Contain(m => m.Slug == "reports");
        navResult.Value.MenuItems.Should().NotContain(m => m.Slug == "standalone");

        routesResult.Value.Routes.Should().Contain("/reports");
        routesResult.Value.Routes.Should().Contain("/standalone");
        wsResult
            .Value.Should()
            .ContainSingle(w =>
                w.WorkspaceKey == "admin"
                && w.AccessibleItemCount == 2
                && w.PlatformHomeRoute == null
            );

        // Retired override read handlers return empty.
        var activeOverridesHandler = new GetActiveMenuOverridesQueryHandler();
        var activeRes = await activeOverridesHandler.Handle(
            new GetActiveMenuOverridesQuery(),
            CancellationToken.None
        );
        activeRes.IsSuccess.Should().BeTrue();
        activeRes.Value.Should().BeEmpty();

        _menus
            .GetAllIncludingInactiveAsync(Arg.Any<CancellationToken>())
            .Returns([visibleItem, reportsItem]);
        var allItemsHandler = new GetAllMenuItemsQueryHandler(_menus, _ids);
        var allRes = await allItemsHandler.Handle(
            new GetAllMenuItemsQuery(),
            CancellationToken.None
        );
        allRes.IsSuccess.Should().BeTrue();
        allRes.Value.Should().NotBeEmpty();
        foreach (var item in allRes.Value)
        {
            item.UserOverride.Should().BeNull();
            item.TenantOverride.Should().BeNull();
        }

        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        var platformNavRes = await CreateNavHandler()
            .Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);
        platformNavRes.Value.MenuItems.Should().Contain(m => m.Slug == "reports");
    }

    private GetAuthorizedNavigationQueryHandler CreateNavHandler() =>
        new(
            _menus,
            _roleMenus,
            _admins,
            _workspaces,
            _currentUser,
            _features,
            _ids,
            _pins,
            _permCache
        );

    private GetAuthorizedRoutesQueryHandler CreateRoutesHandler() =>
        new(
            _menus,
            _roleMenus,
            _admins,
            _workspaces,
            _currentUser,
            _features,
            _permCache
        );

    private GetAuthorizedWorkspacesQueryHandler CreateWorkspacesHandler() =>
        new(
            _workspaces,
            _menus,
            _currentUser,
            _features,
            _ids,
            _pins,
            _roleMenus,
            _admins,
            _permCache
        );

    private static Workspace CreateWorkspace(
        string key,
        Identity.Domain.Entities.WorkspaceType type,
        Identity.Domain.Entities.WorkspaceContextScope scope,
        string? homeRoute = null,
        string? platformHome = null,
        string? featureFlag = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            NameEn = key,
            NameAr = key,
            Type = type,
            ContextScope = scope,
            HomeRoute = homeRoute,
            PlatformHomeRoute = platformHome,
            FeatureFlag = featureFlag,
            IsEnabled = true,
            SortOrder = 0,
        };

    private static MenuItem CreateItem(
        Guid? workspaceId,
        string slug,
        string? href,
        Guid? parentId = null,
        string? resource = null,
        string? featureFlag = null,
        bool requiresTenant = false,
        bool requiresPlatform = false,
        string? tenantScopeJson = null
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            ParentMenuItemId = parentId,
            Slug = slug,
            NameEn = slug,
            NameAr = slug,
            Href = href,
            Resource = resource,
            FeatureFlag = featureFlag,
            RequiresTenantContext = requiresTenant,
            RequiresPlatformContext = requiresPlatform,
            TenantScopeJson = tenantScopeJson,
            IsActive = true,
            Order = 1,
        };

    [Fact]
    public async Task RouteDescriptors_ShouldPropagateTenantOnlyScopeAndDecoupleWorkManagementFromHrms()
    {
        var tenantId = Guid.NewGuid();
        var hrmsWs = CreateWorkspace(
            "hrms",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/hrms",
            featureFlag: "Hrms.Access"
        );
        var wmWs = CreateWorkspace(
            "work-management",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/work-items",
            featureFlag: "WorkManagement.Access"
        );
        var partyWs = CreateWorkspace(
            "party-kernel",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/party-kernel",
            featureFlag: "PartyKernel.Access"
        );

        var hrmsItem = CreateItem(hrmsWs.Id, "hrms-overview", "/hrms", resource: "hrms-overview");
        var wmItem = CreateItem(wmWs.Id, "work-items", "/work-items", resource: "work-items");
        var partyItem = CreateItem(
            partyWs.Id,
            "contacts-overview",
            "/party-kernel",
            resource: "parties"
        );

        _workspaces
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([hrmsWs, wmWs, partyWs]);
        _menus
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([hrmsItem, wmItem, partyItem]);

        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns(tenantId);
        _currentUser.Permissions.Returns(["hrms-overview.view", "work-items.view", "parties.view"]);

        // Enable WorkManagement.Access & PartyKernel.Access while keeping Hrms.Access disabled
        _features
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    ["WorkManagement.Access", "PartyKernel.Access"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        var routesHandler = CreateRoutesHandler();
        var tenantRes = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );

        tenantRes.IsSuccess.Should().BeTrue();
        tenantRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/work-items"
                && d.AccessState == MenuAccessState.Authorized
                && d.WorkspaceKey == "work-management"
                && d.RequiresTenantContext
            );
        tenantRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/party-kernel"
                && d.AccessState == MenuAccessState.Authorized
                && d.WorkspaceKey == "party-kernel"
                && d.RequiresTenantContext
            );
        tenantRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/hrms"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "Hrms.Access"
            );

        // Tenantless context must mark both WorkManagement and PartyKernel items TenantContextRequired
        _currentUser.ClaimTenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        var platformRes = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );

        platformRes.IsSuccess.Should().BeTrue();
        platformRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/work-items"
                && d.AccessState == MenuAccessState.TenantContextRequired
                && d.RequiresTenantContext
            );
        platformRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/party-kernel"
                && d.AccessState == MenuAccessState.TenantContextRequired
                && d.RequiresTenantContext
            );
    }

    [Fact]
    public async Task WorkManagementAndHrms_CascadedEnabledFlags_MatchFeatureCheckBehavior()
    {
        var tenantId = Guid.NewGuid();
        var wmWs = CreateWorkspace(
            "work-management",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/work-items",
            featureFlag: "WorkManagement.Access"
        );
        var hrmsWs = CreateWorkspace(
            "hrms",
            WorkspaceType.Module,
            WorkspaceContextScope.TenantOnly,
            homeRoute: "/hrms",
            featureFlag: "Hrms.Access"
        );
        var wmItem = CreateItem(
            wmWs.Id,
            "work-items",
            "/work-items",
            resource: "work-items",
            featureFlag: "WorkManagement.Enabled"
        );
        var hrmsGroup = CreateItem(hrmsWs.Id, "hrms-group", null, featureFlag: "Hrms.Enabled");
        var hrmsItem = CreateItem(hrmsWs.Id, "hrms-overview", "/hrms", resource: "hrms-overview");
        hrmsItem.ParentMenuItemId = hrmsGroup.Id;

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([wmWs, hrmsWs]);
        _menus
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([wmItem, hrmsGroup, hrmsItem]);

        _currentUser.Id.Returns(Guid.NewGuid());
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.ClaimTenantId.Returns(tenantId);
        _currentUser.ContextTenantId.Returns(tenantId);
        _currentUser.Permissions.Returns(["work-items.view", "hrms-overview.view"]);

        // Access flags enabled without *.Enabled flags must yield FeatureDisabled on the exact *.Enabled key
        _features
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    ["WorkManagement.Access", "Hrms.Access"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        var routesHandler = CreateRoutesHandler();
        var missingEnabledRes = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );
        missingEnabledRes.IsSuccess.Should().BeTrue();
        missingEnabledRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/work-items"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "WorkManagement.Enabled"
            );
        missingEnabledRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/hrms"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "Hrms.Enabled"
            );

        // Enabling WorkManagement.Enabled alone authorizes /work-items independently of HRMS
        _features
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    ["WorkManagement.Access", "WorkManagement.Enabled"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        var wmOnlyRes = await routesHandler.Handle(
            new GetAuthorizedRoutesQuery(),
            CancellationToken.None
        );
        wmOnlyRes.IsSuccess.Should().BeTrue();
        wmOnlyRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/work-items"
                && d.AccessState == MenuAccessState.Authorized
                && d.RequiresTenantContext
            );
        wmOnlyRes
            .Value.RouteDescriptors.Should()
            .Contain(d =>
                d.Route == "/hrms"
                && d.AccessState == MenuAccessState.FeatureDisabled
                && d.RequiredFeature == "Hrms.Access"
            );
    }
}
