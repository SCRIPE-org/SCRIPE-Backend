using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetAuthorizedRoutesQueryHandlerTests
{
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenuItemRepository =
        Substitute.For<IRoleMenuItemRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly ITenantMenuOverrideRepository _overrideRepository =
        Substitute.For<ITenantMenuOverrideRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly GetAuthorizedRoutesQueryHandler _handler;

    public GetAuthorizedRoutesQueryHandlerTests()
    {
        _roleMenuItemRepository
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<RoleMenuItem>());
        _overrideRepository
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new List<TenantMenuOverride>());
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _currentUser.Id.Returns((Guid?)null);

        _handler = new GetAuthorizedRoutesQueryHandler(
            _menuItemRepository,
            _roleMenuItemRepository,
            _adminRepository,
            _workspaceRepository,
            _overrideRepository,
            _currentUser,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_ExcludesModuleWorkspaceRoute_WhenSuperAdminHasNoTenantContext()
    {
        // Regression test: the Module-workspace exclusion used to read
        // "if (!adminTenantId.HasValue && !isSuperAdmin)", so a SuperAdmin with no tenant
        // context still got every Module workspace's routes in the direct-navigate
        // allowlist, even though they can't reach that module without drilling into a
        // tenant. The exclusion now applies to every no-tenant caller, SuperAdmin included.
        const string route = "/hrms/staff";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "staff-list",
            NameEn = "Staff List",
            NameAr = "قائمة الموظفين",
            Href = route,
            Order = 0,
            WorkspaceId = workspace.Id,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().NotContain(route);
    }

    [Fact]
    public async Task Handle_ExcludesRoute_WhenSuperAdminHasNoTenantContext_AndItemRequiresTenantContext()
    {
        // Regression test: RequiresTenantContext/RequiresPlatformContext are now checked
        // before the isSuperAdmin bypass in IsVisible, so a SuperAdmin with no tenant
        // context must still lose a route whose MenuItem.RequiresTenantContext=true.
        // Uses an Admin-type workspace (not Module) so the workspace-type filter can't
        // account for the exclusion -- only the IsVisible ordering can.
        const string route = "/catalog/items";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "catalog-items",
            NameEn = "Catalog Items",
            NameAr = "عناصر الكتالوج",
            Href = route,
            Order = 0,
            WorkspaceId = workspace.Id,
            RequiresTenantContext = true,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().NotContain(route);
    }

    [Fact]
    public async Task Handle_ExcludesTenantsRoute_WhenUserHasOnlyTenantsViewSelf_AndItemRequiresTenantsView()
    {
        // WP1 Acceptance: A user holding only `tenants.view_self` must NOT be able to discover
        // the global `/tenants` route (which requires `tenants.view`).
        const string tenantsRoute = "/tenants";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "tenants",
            NameEn = "Tenants",
            NameAr = "المستأجرون",
            Href = tenantsRoute,
            Order = 6,
            WorkspaceId = workspace.Id,
            Resource = "tenants", // Evaluates to "tenants.view"
            RequiresPlatformContext = true,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "tenants.view_self" });
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().NotContain(tenantsRoute);
    }

    [Fact]
    public async Task Handle_IncludesTenantsRoute_WhenUserHasTenantsView_InPlatformContext()
    {
        // When user has explicit `tenants.view` and is in platform context, `/tenants` must be discovered.
        const string tenantsRoute = "/tenants";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "tenants",
            NameEn = "Tenants",
            NameAr = "المستأجرون",
            Href = tenantsRoute,
            Order = 6,
            WorkspaceId = workspace.Id,
            Resource = "tenants", // Evaluates to "tenants.view"
            RequiresPlatformContext = true,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "tenants.view" });
        _currentUser.TenantId.Returns((Guid?)null);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().Contain(tenantsRoute);
    }

    [Fact]
    public async Task Handle_IncludesRoute_WhenItemHasAlternativeResources_AndUserSatisfiesOne()
    {
        // Explicit alternative resource ("tenants.view|tenants.view_self|tenants.view_details")
        // should permit a user holding only `tenants.view_self`.
        const string route = "/tenants/details";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "tenant-details",
            NameEn = "Tenant Details",
            NameAr = "تفاصيل المستأجر",
            Href = route,
            Order = 1,
            WorkspaceId = workspace.Id,
            Resource = "tenants.view|tenants.view_self|tenants.view_details",
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "tenants.view_self" });

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().Contain(route);
    }

    [Fact]
    public async Task Handle_ExcludesRoute_WhenItemHasConjunctionResources_AndUserLacksOneRequired()
    {
        // Conjunction resource ("reports.view&analytics.view") requires BOTH permissions.
        const string route = "/analytics/reports";
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "analytics-reports",
            NameEn = "Analytics Reports",
            NameAr = "تقارير التحليلات",
            Href = route,
            Order = 1,
            WorkspaceId = workspace.Id,
            Resource = "reports.view&analytics.view",
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "analytics.view" }); // Lacks reports.view

        var result = await _handler.Handle(new GetAuthorizedRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().NotContain(route);
    }
}
