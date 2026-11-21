using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;

namespace Identity.Application.Tests;

public sealed class BootstrapAdminPinsCommandHandlerTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly IMenuItemRepository _menuItemRepository =
        Substitute.For<IMenuItemRepository>();
    private readonly IAdminWorkspacePinRepository _pinRepository =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly IIdentityUnitOfWork _unitOfWork = Substitute.For<IIdentityUnitOfWork>();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();
    private readonly BootstrapAdminPinsCommandHandler _handler;

    public BootstrapAdminPinsCommandHandlerTests()
    {
        _menuItemRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(new List<MenuItem>());
        _featureChecker
            .IsEnabledAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _currentUser.Permissions.Returns(Array.Empty<string>());
        _unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);

        _handler = new BootstrapAdminPinsCommandHandler(
            _currentUser,
            _workspaceRepository,
            _menuItemRepository,
            _pinRepository,
            _unitOfWork,
            _featureChecker
        );
    }

    [Fact]
    public async Task Handle_PinsFirstNonModuleWorkspace_WhenSuperAdminHasNoTenantContext()
    {
        // Regression test: the FirstOrDefault predicate used to evaluate
        // "if (isSuperAdmin) return true;" BEFORE the Module + no-tenant-context check, so
        // a SuperAdmin with no tenant context auto-pinned the first Module workspace (e.g.
        // HRMS) even though they can't use it without drilling into a tenant. The
        // tenant-context check now runs first for every caller, SuperAdmin included, so the
        // pin falls through to the first workspace that's actually usable.
        var adminId = Guid.NewGuid();
        var moduleWorkspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "hrms",
            NameEn = "HRMS",
            NameAr = "HRMS",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
        };
        var adminWorkspace = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "admin",
            NameEn = "Admin",
            NameAr = "Admin",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 1,
        };
        _currentUser.Id.Returns((Guid?)adminId);
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);
        _pinRepository
            .HasAnyPinsAsync(adminId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { moduleWorkspace, adminWorkspace });

        AdminWorkspacePin? captured = null;
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => captured = p),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(new BootstrapAdminPinsCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeTrue();
        captured.Should().NotBeNull();
        captured!.WorkspaceId.Should().Be(adminWorkspace.Id);
    }

    [Fact]
    public async Task Handle_DoesNotPersistPins_WhenAdminIsImpersonating()
    {
        _currentUser.Id.Returns((Guid?)Guid.NewGuid());
        _currentUser.IsImpersonating.Returns(true);
        _currentUser.ImpersonatorAdminId.Returns((Guid?)Guid.NewGuid());

        var result = await _handler.Handle(new BootstrapAdminPinsCommand(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeFalse();
        await _pinRepository
            .DidNotReceive()
            .HasAnyPinsAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
