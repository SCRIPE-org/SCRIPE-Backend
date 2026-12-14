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
        var workspace = CreateModuleWorkspace("hrms");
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

    [Fact]
    public async Task Handle_CreatesPin_WhenNoExistingRowExists()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns((AdminWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(10);

        AdminWorkspacePin? addedPin = null;
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => addedPin = p),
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
        addedPin!.AdminId.Should().Be(adminId);
        addedPin.TenantId.Should().Be(tenantId);
        addedPin.WorkspaceId.Should().Be(workspace.Id);
        addedPin.SortOrder.Should().Be(10);
        addedPin.IsDeleted.Should().BeFalse();

        await _pinRepository
            .Received(1)
            .GetIncludingDeletedAsync(
                adminId,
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
        _pinRepository.DidNotReceive().Remove(Arg.Any<AdminWorkspacePin>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SoftDeletesPin_WhenActivePinExists()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var activePin = AdminWorkspacePin.Create(adminId, tenantId, workspace.Id, sortOrder: 10);

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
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
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .GetNextSortOrderAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReactivatesSoftDeletedPin_WhenDeletedRowExists()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var softDeletedPin = AdminWorkspacePin.Create(
            adminId,
            tenantId,
            workspace.Id,
            sortOrder: 0
        );
        softDeletedPin.IsDeleted = true;
        softDeletedPin.DeletedAt = DateTime.UtcNow.AddMinutes(-5);
        softDeletedPin.DeletedBy = adminId;
        var priorPinnedAt = softDeletedPin.PinnedAt;

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns(softDeletedPin);
        _pinRepository
            .GetNextSortOrderAsync(adminId, tenantId, Arg.Any<CancellationToken>())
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
            .GetNextSortOrderAsync(adminId, tenantId, Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _pinRepository
            .DidNotReceive()
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
        _pinRepository.DidNotReceive().Remove(Arg.Any<AdminWorkspacePin>());
    }

    [Fact]
    public async Task Handle_ReturnsActivePinSortOrder_WhenConcurrentInsertHitsUniqueIndex()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var workspace = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        var racedActivePin = AdminWorkspacePin.Create(
            adminId,
            tenantId,
            workspace.Id,
            sortOrder: 30
        );

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(workspace);
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
            .Returns((AdminWorkspacePin?)null);
        _pinRepository
            .GetNextSortOrderAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(30);
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(
                new DbUpdateException(
                    "An error occurred while saving the entity changes.",
                    new Exception(
                        "Cannot insert duplicate key row with unique index 'IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId'."
                    )
                )
            );
        _pinRepository
            .GetAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>())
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
            .GetAsync(adminId, tenantId, workspace.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshAdminUnpinningVirtualDefaultWorkspace_PersistsSoftDeletedMarkerAndReturnsUnpinned()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var defaultAdminWs = CreateAdminWorkspace("admin", sortOrder: 0);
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

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _workspaceRepository
            .GetByKeyAsync("admin", Arg.Any<CancellationToken>())
            .Returns(defaultAdminWs);
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { defaultAdminWs, crmWs });
        _pinRepository
            .GetIncludingDeletedAsync(
                adminId,
                tenantId,
                defaultAdminWs.Id,
                Arg.Any<CancellationToken>()
            )
            .Returns((AdminWorkspacePin?)null);
        _pinRepository
            .HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        AdminWorkspacePin? persistedMarker = null;
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => persistedMarker = p),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("admin"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeFalse();
        result.Value.PinSortOrder.Should().BeNull();

        persistedMarker.Should().NotBeNull();
        persistedMarker!.AdminId.Should().Be(adminId);
        persistedMarker.TenantId.Should().Be(tenantId);
        persistedMarker.WorkspaceId.Should().Be(defaultAdminWs.Id);
        persistedMarker.IsDeleted.Should().BeTrue();
        persistedMarker.DeletedAt.Should().NotBeNull();
        persistedMarker.DeletedBy.Should().Be(adminId);

        _pinRepository.DidNotReceive().Remove(Arg.Any<AdminWorkspacePin>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await stampService.Received(1).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshAdminWithRoleHiddenFirstWorkspace_UsesEvaluatedVirtualDefaultAndUnpinsCleanly()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var hiddenWs = CreateModuleWorkspace("crm", featureFlag: "CRM.Enabled");
        hiddenWs.SortOrder = 1;
        var visibleWs = CreateModuleWorkspace("hrms", featureFlag: "Hrms.Enabled");
        visibleWs.SortOrder = 2;

        var crmLeadItemId = Guid.NewGuid();
        var hrmsStaffItemId = Guid.NewGuid();
        var roleId = Guid.NewGuid();

        _currentUser.IsSuperAdmin.Returns(false);
        _currentUser.IsSystemProtectedAdmin.Returns(false);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _currentUser.ContextTenantId.Returns((Guid?)tenantId);
        _currentUser.ClaimTenantId.Returns((Guid?)tenantId);
        _currentUser.Permissions.Returns(["crm.leads.view", "hrms.staff.view"]);
        _featureChecker
            .IsEnabledAsync(tenantId, "CRM.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .IsEnabledAsync(tenantId, "Hrms.Enabled", Arg.Any<CancellationToken>())
            .Returns(true);
        _featureChecker
            .GetEnabledFlagsAsync(
                tenantId,
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(["CRM.Enabled", "Hrms.Enabled"]));

        var workspaces = new List<Workspace> { hiddenWs, visibleWs };
        var menuItems = new List<MenuItem>
        {
            new()
            {
                Id = crmLeadItemId,
                WorkspaceId = hiddenWs.Id,
                Slug = "crm-leads",
                NameEn = "Leads",
                NameAr = "العملاء",
                Href = "/crm/leads",
                Resource = "crm.leads",
                FeatureFlag = "CRM.Enabled",
                IsActive = true,
            },
            new()
            {
                Id = hrmsStaffItemId,
                WorkspaceId = visibleWs.Id,
                Slug = "hrms-staff",
                NameEn = "Staff",
                NameAr = "الموظفين",
                Href = "/hrms/staff",
                Resource = "hrms.staff",
                FeatureFlag = "Hrms.Enabled",
                IsActive = true,
            },
        };

        _workspaceRepository.GetByKeyAsync("hrms", Arg.Any<CancellationToken>()).Returns(visibleWs);
        _workspaceRepository.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns(workspaces);
        _menuItemRepository.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns(menuItems);
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, visibleWs.Id, Arg.Any<CancellationToken>())
            .Returns((AdminWorkspacePin?)null);
        _pinRepository
            .HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = adminId,
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            AdminId = adminId,
                            RoleId = roleId,
                            TenantId = tenantId,
                            IsActive = true,
                        },
                    ],
                }
            );
        var roleMenuItemRepo = Substitute.For<IRoleMenuItemRepository>();
        roleMenuItemRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(
                new List<RoleMenuItem>
                {
                    new()
                    {
                        RoleId = roleId,
                        MenuItemId = crmLeadItemId,
                        IsVisible = false,
                    },
                }
            );

        var evalService = new MenuAccessEvaluationService(
            _currentUser,
            _menuItemRepository,
            _workspaceRepository,
            _featureChecker,
            roleMenuItemRepository: roleMenuItemRepo,
            adminRepository: adminRepo
        );

        var handler = new ToggleWorkspacePinCommandHandler(
            _currentUser,
            _workspaceRepository,
            _pinRepository,
            _menuItemRepository,
            _unitOfWork,
            _featureChecker,
            menuEvaluationService: evalService
        );

        AdminWorkspacePin? addedMarker = null;
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => addedMarker = p),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("hrms"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeFalse();
        result.Value.PinSortOrder.Should().BeNull();

        addedMarker.Should().NotBeNull();
        addedMarker!.WorkspaceId.Should().Be(visibleWs.Id);
        addedMarker.IsDeleted.Should().BeTrue();
        await _pinRepository
            .Received(1)
            .AddAsync(Arg.Any<AdminWorkspacePin>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshAdminPinningSibling_WhenDefaultInsertConflicts_RetriesSiblingPinAndReturnsPinned()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var defaultAdminWs = CreateAdminWorkspace("admin", sortOrder: 0);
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

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(crmWs);
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { defaultAdminWs, crmWs });
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, crmWs.Id, Arg.Any<CancellationToken>())
            .Returns((AdminWorkspacePin?)null, (AdminWorkspacePin?)null);
        _pinRepository
            .HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);
        _pinRepository
            .GetNextSortOrderAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(10);

        var saveAttempt = 0;
        _unitOfWork
            .SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                saveAttempt++;
                if (saveAttempt == 1)
                {
                    return Task.FromException<int>(
                        new DbUpdateException(
                            "Duplicate default pin",
                            new Exception("IX_AdminWorkspacePins_AdminId_TenantId_WorkspaceId")
                        )
                    );
                }

                return Task.FromResult(1);
            });

        var addedPins = new List<AdminWorkspacePin>();
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => addedPins.Add(p)),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(10);

        // Failed batch (default + sibling) was detached via Remove and only sibling retry persisted
        _pinRepository
            .Received(1)
            .Remove(Arg.Is<AdminWorkspacePin>(p => p.WorkspaceId == defaultAdminWs.Id));
        _pinRepository
            .Received(1)
            .Remove(Arg.Is<AdminWorkspacePin>(p => p.WorkspaceId == crmWs.Id));
        addedPins.Should().HaveCount(3);
        addedPins[2].WorkspaceId.Should().Be(crmWs.Id);
        addedPins[2].SortOrder.Should().Be(10);
        await stampService.Received(1).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FreshAdminPinningSiblingWorkspaceFirst_MaterializesVirtualDefaultAndPinsSibling()
    {
        var adminId = _currentUser.Id!.Value;
        var tenantId = Guid.NewGuid();
        var defaultAdminWs = CreateAdminWorkspace("admin", sortOrder: 0);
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

        _currentUser.IsSuperAdmin.Returns(true);
        _currentUser.IsSystemProtectedAdmin.Returns(true);
        _currentUser.TenantId.Returns((Guid?)tenantId);
        _workspaceRepository.GetByKeyAsync("crm", Arg.Any<CancellationToken>()).Returns(crmWs);
        _workspaceRepository
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns(new List<Workspace> { defaultAdminWs, crmWs });
        _pinRepository
            .GetIncludingDeletedAsync(adminId, tenantId, crmWs.Id, Arg.Any<CancellationToken>())
            .Returns((AdminWorkspacePin?)null);
        _pinRepository
            .HasAnyPinsAsync(adminId, tenantId, Arg.Any<CancellationToken>())
            .Returns(false);

        var addedPins = new List<AdminWorkspacePin>();
        await _pinRepository.AddAsync(
            Arg.Do<AdminWorkspacePin>(p => addedPins.Add(p)),
            Arg.Any<CancellationToken>()
        );

        var result = await handler.Handle(
            new ToggleWorkspacePinCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.IsPinned.Should().BeTrue();
        result.Value.PinSortOrder.Should().Be(10);

        addedPins.Should().HaveCount(2);
        addedPins[0].WorkspaceId.Should().Be(defaultAdminWs.Id);
        addedPins[0].SortOrder.Should().Be(0);
        addedPins[0].IsDeleted.Should().BeFalse();
        addedPins[1].WorkspaceId.Should().Be(crmWs.Id);
        addedPins[1].SortOrder.Should().Be(10);
        addedPins[1].IsDeleted.Should().BeFalse();

        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await stampService.Received(1).BumpUserAsync(adminId, Arg.Any<CancellationToken>());
    }

    private static Workspace CreateAdminWorkspace(string key, int sortOrder = 0) =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = key,
            NameEn = key.ToUpperInvariant(),
            NameAr = key.ToUpperInvariant(),
            Type = WorkspaceType.Admin,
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
