using Core.Application.Abstractions;
using Core.Application.Common;
using AwesomeAssertions;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetMyRoutesQueryHandlerTests
{
    private readonly IMenuItemRepository _menuItemRepository = Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenuItemRepository = Substitute.For<IRoleMenuItemRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IWorkspaceRepository _workspaceRepository = Substitute.For<IWorkspaceRepository>();
    private readonly ITenantMenuOverrideRepository _overrideRepository = Substitute.For<ITenantMenuOverrideRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly GetMyRoutesQueryHandler _handler;

    public GetMyRoutesQueryHandlerTests()
    {
        _roleMenuItemRepository.GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(new List<RoleMenuItem>());
        _overrideRepository.GetResolvedOverridesAsync(Arg.Any<Guid?>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<TenantMenuOverride>());
        _featureChecker.IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _currentUser.Id.Returns((Guid?)null);

        _handler = new GetMyRoutesQueryHandler(
            _menuItemRepository,
            _roleMenuItemRepository,
            _adminRepository,
            _workspaceRepository,
            _overrideRepository,
            _currentUser,
            _featureChecker);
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
        _workspaceRepository.GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository.GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetMyRoutesQuery(), CancellationToken.None);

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
        _workspaceRepository.GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository.GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { menuItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(new GetMyRoutesQuery(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Routes.Should().NotContain(route);
    }
}
