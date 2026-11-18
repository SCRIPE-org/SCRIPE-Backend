using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class ToggleWorkspacePinCommandHandlerTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly IAdminWorkspacePinRepository _pinRepository =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly ToggleWorkspacePinCommandHandler _handler;

    public ToggleWorkspacePinCommandHandlerTests()
    {
        _currentUser.Id.Returns((Guid?)Guid.NewGuid());

        _handler = new ToggleWorkspacePinCommandHandler(
            _currentUser,
            _workspaceRepository,
            _pinRepository,
            _menuItemRepository,
            _unitOfWork,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_ReturnsLocked_WhenSuperAdminHasNoTenantContext_AndModuleWorkspaceHasNoFeatureFlag()
    {
        // Every Module workspace shipped today has a FeatureFlag, so the tenant-context
        // gate below was only ever reached nested inside "FeatureFlag is set". A future
        // Module workspace with no FeatureFlag would skip the gate entirely and let a
        // platform SuperAdmin (no tenant context) pin it -- unlike every other Menu
        // handler (GetAuthorizedNavigationQueryHandler Gate 3, BootstrapAdminPinsCommandHandler), where
        // the tenant-context check is unconditional for every Module workspace.
        var workspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
            FeatureFlag = null,
        };
        _workspaceRepository.GetByKeyAsync("hrms", Arg.Any<CancellationToken>()).Returns(workspace);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("hrms"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("workspace.locked");
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
    }
}
