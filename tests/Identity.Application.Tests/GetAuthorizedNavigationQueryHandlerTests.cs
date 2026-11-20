using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetAuthorizedNavigationQueryHandlerTests
{
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenuItemRepository =
        Substitute.For<IRoleMenuItemRepository>();
    private readonly ITenantMenuOverrideRepository _overrideRepository =
        Substitute.For<ITenantMenuOverrideRepository>();
    private readonly IAdminRepository _adminRepository = Substitute.For<IAdminRepository>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAdminWorkspacePinRepository _pinRepository =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly GetAuthorizedNavigationQueryHandler _handler;

    public GetAuthorizedNavigationQueryHandlerTests()
    {
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem>());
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
        _adminRepository
            .GetRoleIdsForAdminAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(new List<Guid>());
        _pinRepository
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<AdminWorkspacePin>());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _currentUser.Id.Returns((Guid?)null);

        _handler = new GetAuthorizedNavigationQueryHandler(
            _menuItemRepository,
            _roleMenuItemRepository,
            _overrideRepository,
            _adminRepository,
            _workspaceRepository,
            _currentUser,
            _featureChecker,
            _idEncryption,
            _pinRepository
        );
    }

    [Fact]
    public async Task Handle_LocksModuleWorkspace_WhenSuperAdminHasNoTenantContext()
    {
        // Regression test: Gate 3's lock computation used to read
        // "else if (!hasTenantContext && !isSuperAdmin)", so a SuperAdmin with no tenant
        // context (platform-level, not drilled into any tenant) saw a tenant-only Module
        // workspace (e.g. HRMS, PartyKernel) as UNLOCKED. SuperAdmin still legitimately
        // bypasses Gates 4/5 (permission-based) below -- just not the tenant-context gate.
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
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.WorkspaceGroups.Should()
            .ContainSingle(g => g.WorkspaceKey == workspace.Key)
            .Which.IsLocked.Should()
            .BeTrue();
    }

    [Fact]
    public async Task Handle_ReturnsEmpty_WhenJitFetchingModuleWorkspace_AndSuperAdminHasNoTenantContext()
    {
        // Regression test for JIT Check 1 (request.WorkspaceKey set): a platform SuperAdmin
        // who hasn't drilled into a tenant must not be able to fetch a Module workspace's
        // menu by requesting its key directly -- Module workspaces require tenant context
        // regardless of role, with no SuperAdmin bypass on this gate.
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
        _workspaceRepository.GetByKeyAsync("hrms", Arg.Any<CancellationToken>()).Returns(workspace);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: "hrms"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().BeEmpty();
        result.Value.WorkspaceGroups.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_IncludesPlatformContextItems_WhenSuperAdminHasNoTenantContext()
    {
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

        var platformItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspace.Id,
            Slug = "platform-health",
            NameEn = "Health",
            NameAr = "الحالة",
            Href = "/platform-health",
            Order = 1,
            RequiresPlatformContext = true,
            RequiresTenantContext = false,
        };

        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { platformItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().ContainSingle(m => m.Slug == "platform-health");
    }

    [Fact]
    public async Task Handle_ExcludesPlatformContextItems_WhenSuperAdminDrillsDownIntoTenant()
    {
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

        var platformItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspace.Id,
            Slug = "platform-health",
            NameEn = "Health",
            NameAr = "الحالة",
            Href = "/platform-health",
            Order = 1,
            RequiresPlatformContext = true,
            RequiresTenantContext = false,
        };

        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { platformItem });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.ContextTenantId.Returns(Guid.NewGuid());

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_LocksTenantOnlyModuleWorkspace_WhenSuperAdminHasNoTenantContext()
    {
        // When SuperAdmin is in platform context (no tenant), TenantOnly module workspaces
        // (e.g. Venue, Academy, Football) must be returned in WorkspaceGroups with IsLocked = true
        // so NexusAppLauncher displays them and allows clicking to select a tenant.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "venue",
            NameEn = "Venue",
            NameAr = "Venue",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 1,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.WorkspaceGroups.Should()
            .ContainSingle(g => g.WorkspaceKey == workspace.Key)
            .Which.IsLocked.Should()
            .BeTrue();
    }

    [Fact]
    public async Task Handle_ExcludesTenantOnlyModuleWorkspace_WhenCallerCannotManageSubscriptions_AndHasNoTenantContext()
    {
        // When a non-superadmin operator lacks subscription management permissions and has no tenant context,
        // TenantOnly module workspaces must NOT be shown.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "venue",
            NameEn = "Venue",
            NameAr = "Venue",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 1,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "some.other.permission" });
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.WorkspaceGroups.Should().NotContain(g => g.WorkspaceKey == workspace.Key);
    }

    [Fact]
    public async Task Handle_ExcludesTenantsMenuItem_WhenUserHasOnlyTenantsViewSelf_AndItemRequiresTenantsView()
    {
        // WP1 Acceptance: Menu items requiring "tenants" must NOT be visible to a caller
        // holding only "tenants.view_self".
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
        var tenantsItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "tenants",
            NameEn = "Tenants",
            NameAr = "المستأجرون",
            Href = "/tenants",
            Order = 1,
            WorkspaceId = workspace.Id,
            Resource = "tenants", // Evaluates to "tenants.view"
            RequiresPlatformContext = true,
        };

        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { tenantsItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "tenants.view_self" });
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().NotContain(m => m.Slug == "tenants");
    }

    [Fact]
    public async Task Handle_IncludesTenantsMenuItem_WhenUserHasTenantsView_InPlatformContext()
    {
        // When user has explicit `tenants.view` in platform context, `/tenants` menu item is visible.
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
        var tenantsItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "tenants",
            NameEn = "Tenants",
            NameAr = "المستأجرون",
            Href = "/tenants",
            Order = 1,
            WorkspaceId = workspace.Id,
            Resource = "tenants", // Evaluates to "tenants.view"
            RequiresPlatformContext = true,
        };

        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { tenantsItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "tenants.view" });
        _currentUser.ContextTenantId.Returns((Guid?)null);
        _currentUser.ClaimTenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().ContainSingle(m => m.Slug == "tenants");
    }

    [Fact]
    public async Task Handle_IncludesOverviewMenuItem_WhenResourceIsNull_ForAnyAuthenticatedUser()
    {
        // An authenticated landing page with Resource = null (/overview) is visible to
        // any authenticated user, even without dashboard.view or tenants.view permissions.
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
        var overviewItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "overview",
            NameEn = "Overview",
            NameAr = "نظرة عامة",
            Href = "/overview",
            Order = 1,
            WorkspaceId = workspace.Id,
            Resource = null,
        };

        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem> { overviewItem });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());

        var result = await _handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.MenuItems.Should().ContainSingle(m => m.Slug == "overview");
    }
}
