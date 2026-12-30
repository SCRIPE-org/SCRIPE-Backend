using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Enums;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Identity.Application.Tests;

public sealed class ToggleWorkspacePinCommandHandlerTests
{
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly IWorkspaceRepository _workspaceRepository =
        Substitute.For<IWorkspaceRepository>();
    private readonly IUserWorkspacePinRepository _pinRepository =
        Substitute.For<IUserWorkspacePinRepository>();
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
    public async Task Handle_ReturnsLocked_WhenSuperUserHasNoTenantContext_AndModuleWorkspaceHasNoFeatureFlag()
    {
        // Every Module workspace shipped today has a FeatureFlag, so the tenant-context
        // gate below was only ever reached nested inside "FeatureFlag is set". A future
        // Module workspace with no FeatureFlag would skip the gate entirely and let a
        // platform SuperUser (no tenant context) pin it -- unlike every other Menu
        // handler (GetAuthorizedNavigationQueryHandler), where
        // the tenant-context check is unconditional for every Module workspace.
        var workspace = CreateModuleWorkspace("hrms");
        _workspaceRepository.GetByKeyAsync("hrms", Arg.Any<CancellationToken>()).Returns(workspace);
        _currentUser.IsSuperUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("hrms"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("workspace.locked");
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<UserWorkspacePin>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CreatesPin_WhenNoExistingRowExists()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        _currentUser.IsSuperUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns((UserWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(10);

        UserWorkspacePin? addedPin = null;
        await _pinRepository.AddAsync(
            Arg.Do<UserWorkspacePin>(p => addedPin = p),
            Arg.Any<CancellationToken>()
        );

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(10);

        addedPin.Should().NotBeNull();
        addedPin!.UserId.Should().Be(userId);
        addedPin.TenantId.Should().Be(tenantId);
        addedPin.WorkspaceId.Should().Be(workspace.Id);
        addedPin.SortOrder.Should().Be(10);
        addedPin.IsDeleted.Should().BeFalse();

        await _pinRepository
            .Received(1)
            .GetIncludingDeletedAsync(
                userId,
                tenantId,
                workspace.Id,
                Arg.Any<CancellationToken>()
            );
        await _pinRepository
            .DidNotReceive()
            .GetAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid?>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>()
            );
        _pinRepository.DidNotReceive().Remove(Arg.Any<UserWorkspacePin>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SoftDeletesPin_WhenActivePinExists()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var activePin = UserWorkspacePin.Create(userId, tenantId, workspace.Id, sortOrder: 10);

        _currentUser.IsSuperUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns(activePin);

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeFalse();
        result.Value.PinSortOrder.Should().BeNull();

        _pinRepository.Received(1).Remove(activePin);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<UserWorkspacePin>(), Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .GetNextSortOrderAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReactivatesSoftDeletedPin_WhenDeletedRowExists()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var softDeletedPin = UserWorkspacePin.Create(userId, tenantId, workspace.Id, sortOrder: 0);
        softDeletedPin.IsDeleted = true;
        softDeletedPin.DeletedAt = DateTime.UtcNow.AddMinutes(-5);
        softDeletedPin.DeletedBy = userId;
        var priorPinnedAt = softDeletedPin.PinnedAt;

        _currentUser.IsSuperUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns(softDeletedPin);
        _pinRepository
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(20);

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(20);

        softDeletedPin.IsDeleted.Should().BeFalse();
        softDeletedPin.DeletedAt.Should().BeNull();
        softDeletedPin.DeletedBy.Should().BeNull();
        softDeletedPin.SortOrder.Should().Be(20);
        (softDeletedPin.PinnedAt >= priorPinnedAt).Should().BeTrue();

        await _pinRepository
            .Received(1)
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<UserWorkspacePin>(), Arg.Any<CancellationToken>());
        _pinRepository.DidNotReceive().Remove(Arg.Any<UserWorkspacePin>());
    }

    [Fact]
    public async Task Handle_ReturnsActivePinSortOrder_WhenConcurrentInsertHitsUniqueIndex()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var racedActivePin = UserWorkspacePin.Create(
            userId,
            tenantId,
            workspace.Id,
            sortOrder: 30
        );

        _currentUser.IsSuperUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns((UserWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(30);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                new DbUpdateException(
                    "An error occurred while saving the entity changes.",
                    new Exception(
                        "Cannot insert duplicate key row with unique index 'IX_UserWorkspacePins_UserId_TenantId_WorkspaceId'."
                    )
                )
            );
        _pinRepository
            .GetAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns(racedActivePin);

        var result = await _handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(30);
        await _pinRepository
            .Received(1)
            .GetAsync(userId, tenantId, workspace.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshUserPinningUserWorkspace_CreatesExplicitPinWithoutSyntheticMarker()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var userWs = CreateUserWorkspace("user", sortOrder: 0);
        var crmWs = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        crmWs.SortOrder = 1;

        var stampService = Substitute.For<INavigationCacheStampService>();
        var handler = new ToggleWorkspacePinCommandHandler(
            _currentUser,
            _workspaceRepository,
            _pinRepository,
            _menuItemRepository,
            _unitOfWork,
            _featureChecker,
            navCacheStampService: stampService
        );

        _currentUser.IsSuperUser.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _workspaceRepository.GetByKeyAsync("user", Arg.Any<CancellationToken>()).Returns(userWs);
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, userWs.Id, Arg.Any<CancellationToken>())
            .Returns((UserWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(0);

        UserWorkspacePin? persistedPin = null;
        await _pinRepository.AddAsync(
            Arg.Do<UserWorkspacePin>(p => persistedPin = p),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("user"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(0);

        persistedPin.Should().NotBeNull();
        persistedPin!.UserId.Should().Be(userId);
        persistedPin.TenantId.Should().Be(tenantId);
        persistedPin.WorkspaceId.Should().Be(userWs.Id);
        persistedPin.SortOrder.Should().Be(0);
        persistedPin.IsDeleted.Should().BeFalse();

        await _pinRepository
            .DidNotReceive()
            .HasAnyPinsAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await stampService.Received(1).BumpUserAsync(userId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshUserPinningSiblingWorkspaceFirst_PinsOnlyRequestedWorkspace()
    {
        var userId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var userWs = CreateUserWorkspace("user", sortOrder: 0);
        var crmWs = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        crmWs.SortOrder = 1;

        var stampService = Substitute.For<INavigationCacheStampService>();
        var handler = new ToggleWorkspacePinCommandHandler(
            _currentUser,
            _workspaceRepository,
            _pinRepository,
            _menuItemRepository,
            _unitOfWork,
            _featureChecker,
            navCacheStampService: stampService
        );

        _currentUser.IsSuperUser.Returns(true);
        _currentUser.IsSystemProtectedUser.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(crmWs);
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { userWs, crmWs });
        _pinRepository
            .GetIncludingDeletedAsync(userId, tenantId, crmWs.Id, Arg.Any<CancellationToken>())
            .Returns((UserWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(userId, tenantId, Arg.Any<CancellationToken>())
            .Returns(0);

        var addedPins = new List<UserWorkspacePin>();
        await _pinRepository.AddAsync(
            Arg.Do<UserWorkspacePin>(p => addedPins.Add(p)),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(0);

        addedPins.Should().ContainSingle();
        addedPins[0].WorkspaceId.Should().Be(crmWs.Id);
        addedPins[0].SortOrder.Should().Be(0);
        addedPins[0].IsDeleted.Should().BeFalse();

        await _pinRepository
            .DidNotReceive()
            .HasAnyPinsAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await stampService.Received(1).BumpUserAsync(userId, Arg.Any<CancellationToken>());
    }

    private static Workspace CreateUserWorkspace(string key, int sortOrder = 0) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            NameEn = key.ToUpperInvariant(),
            NameAr = key.ToUpperInvariant(),
            Type = WorkspaceType.User,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = sortOrder,
            IsEnabled = true,
        };

    private static Workspace CreateModuleWorkspace(string key, string? featureFlag = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            NameEn = key.ToUpperInvariant(),
            NameAr = key.ToUpperInvariant(),
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.Both,
            SortOrder = 0,
            FeatureFlag = featureFlag,
        };
}
