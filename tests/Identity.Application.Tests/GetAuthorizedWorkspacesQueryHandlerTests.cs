using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class GetAuthorizedWorkspacesQueryHandlerTests
{
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly IAdminWorkspacePinRepository _pinRepository =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly GetAuthorizedWorkspacesQueryHandler _handler;

    public GetAuthorizedWorkspacesQueryHandlerTests()
    {
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem>());
        _pinRepository
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(new List<AdminWorkspacePin>());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("encrypted-id");
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _currentUser.Id.Returns((Guid?)null);

        _handler = new GetAuthorizedWorkspacesQueryHandler(
            _workspaceRepository,
            _menuItemRepository,
            _currentUser,
            _featureChecker,
            _idEncryption,
            _pinRepository
        );
    }

    [Fact]
    public async Task Handle_ExcludesTenantOnlyModuleWorkspace_WhenSuperAdminHasNoTenantContext()
    {
        // When SuperAdmin is in platform context (no tenant), TenantOnly module workspaces
        // (e.g. Venue, CRM, Contacts) must be excluded from WorkspaceStubs so they are not
        // displayed with locked/upgrade badges in Platform context.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 0,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ExcludesTenantOnlyModuleWorkspace_WhenCallerCannotManageSubscriptions_AndHasNoTenantContext()
    {
        // When a non-superadmin operator lacks subscription management permissions and has no tenant context,
        // TenantOnly module workspaces must NOT be shown.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 0,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.Permissions.Returns(new[] { "some.other.permission" });
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_ExcludesModuleWorkspace_WhenSuperAdminHasNoTenantContext()
    {
        // Same parity as GetAuthorizedNavigationQueryHandler: a Both-scoped Module workspace
        // locked with TenantContextRequired must be excluded in Platform context (no active tenant).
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
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_IncludesTenantOnlyWorkspace_WhenSuperAdminHasRealTenantContext()
    {
        // Overcorrection guard: the fix must not lock SuperAdmin out of a TenantOnly
        // workspace once they've genuinely drilled into a tenant -- only the "no tenant
        // context at all" case should exclude/lock it.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 0,
        };
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { workspace });
        _currentUser.IsSuperAdmin.Returns(true);
        var tenantId = Guid.NewGuid();
        _currentUser.ContextTenantId.Returns(tenantId);
        _currentUser.TenantId.Returns(tenantId);

        var result = await _handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result
            .Value.Should()
            .ContainSingle(w => w.WorkspaceKey == workspace.Key)
            .Which.IsLocked.Should()
            .BeFalse();
    }
}
