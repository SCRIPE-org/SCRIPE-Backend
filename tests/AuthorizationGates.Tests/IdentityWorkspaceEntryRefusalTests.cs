using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Account;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Role;
using Identity.Application.Queries.Menu;
using Identity.Application.Queries.Role;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Authorization refusal coverage and positive controls for all per-workspace
/// start-page entry handlers (<see cref="SetAdminWorkspaceEntryCommandHandler"/>,
/// <see cref="ResetAdminWorkspaceEntryCommandHandler"/>,
/// <see cref="GetRoleWorkspaceEntriesQueryHandler"/>,
/// <see cref="UpsertRoleWorkspaceEntriesCommandHandler"/>, and
/// <see cref="DeleteRoleWorkspaceEntryCommandHandler"/>).
/// </summary>
public sealed class IdentityWorkspaceEntryRefusalTests
{
    private static readonly Guid TenantA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly PassthroughLocalizer _l = new();
    private readonly FakeIdEncryptionService _enc = new();

    private static (
        Workspace Workspace,
        MenuItem MenuItem,
        MenuAccessEvaluationResult Evaluation
    ) BuildEvaluatedWorkspace(Guid workspaceId, string workspaceKey, Guid menuId, string slug)
    {
        var ws = new Workspace
        {
            Id = workspaceId,
            Key = workspaceKey,
            NameEn = workspaceKey,
            NameAr = workspaceKey,
            IsEnabled = true,
            ContextScope = WorkspaceContextScope.TenantOnly,
        };
        var mi = new MenuItem
        {
            Id = menuId,
            Slug = slug,
            NameEn = "Item",
            NameAr = "عنصر",
            Href = $"/{workspaceKey}/{slug}",
            WorkspaceId = workspaceId,
            IsActive = true,
            Order = 1,
        };
        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = TenantA,
            NameEn = "Staff",
            NameAr = "موظف",
            Code = "STAFF",
            Priority = 10,
        };
        var evalItem = new EvaluatedMenuItem(
            mi,
            ws,
            workspaceKey,
            mi.Href,
            MenuAccessState.Authorized,
            null,
            true,
            false,
            false,
            ["view"]
        );
        var evalWs = new EvaluatedWorkspace(
            ws,
            IsIncludedInRail: true,
            IsLocked: false,
            LockReason: null,
            EffectivePlatformHomeRoute: mi.Href,
            AccessibleVisibleItemCount: 1,
            SidebarVisibleItems: [evalItem],
            AllEvaluatedItems: [evalItem]
        );
        var evaluation = new MenuAccessEvaluationResult(
            Workspaces: [evalWs],
            WorkspaceById: new Dictionary<Guid, EvaluatedWorkspace> { [ws.Id] = evalWs },
            AllEvaluatedItems: [evalItem],
            AuthorizedRoutes: [mi.Href!],
            WorkspaceRouteMap: new Dictionary<string, IReadOnlyList<string>>(),
            RouteDescriptors: [],
            UnlockedFeatureFlags: new HashSet<string>(),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
            ScopedRoles: [role]
        );
        return (ws, mi, evaluation);
    }

    // ── SetAdminWorkspaceEntryCommandHandler ─────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(SetAdminWorkspaceEntryCommandHandler),
        "refuses non-SuperAdmin personal override with 403 when an assigned role enforces that workspace entry"
    )]
    public async Task SetAdminWorkspaceEntry_ShouldRefuse_WhenEnforcedByRoleAndNotSuperAdmin()
    {
        var wsId = Guid.NewGuid();
        var menuId = Guid.NewGuid();
        var (_, _, eval) = BuildEvaluatedWorkspace(wsId, "crm", menuId, "crm-leads");
        var roleId = eval.ScopedRoles![0].Id;

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([RoleWorkspaceEntryPolicy.Create(roleId, wsId, menuId, isEnforced: true)]);

        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new SetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new SetAdminWorkspaceEntryCommand(
                "crm",
                new SetAdminWorkspaceEntryRequest("menu:crm-leads")
            ),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task SetAdminWorkspaceEntry_ShouldReachPastGate_WhenCallerIsSuperAdmin()
    {
        var wsId = Guid.NewGuid();
        var menuId = Guid.NewGuid();
        var (_, _, eval) = BuildEvaluatedWorkspace(wsId, "crm", menuId, "crm-leads");
        var roleId = eval.ScopedRoles![0].Id;

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([RoleWorkspaceEntryPolicy.Create(roleId, wsId, menuId, isEnforced: true)]);

        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);
        var handler = new SetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new SetAdminWorkspaceEntryCommand(
                "crm",
                new SetAdminWorkspaceEntryRequest("menu:crm-leads")
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    // ── ResetAdminWorkspaceEntryCommandHandler ───────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(ResetAdminWorkspaceEntryCommandHandler),
        "refuses non-SuperAdmin personal reset with 403 when an assigned role enforces that workspace entry"
    )]
    public async Task ResetAdminWorkspaceEntry_ShouldRefuse_WhenEnforcedByRoleAndNotSuperAdmin()
    {
        var wsId = Guid.NewGuid();
        var menuId = Guid.NewGuid();
        var (_, _, eval) = BuildEvaluatedWorkspace(wsId, "crm", menuId, "crm-leads");
        var roleId = eval.ScopedRoles![0].Id;

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([RoleWorkspaceEntryPolicy.Create(roleId, wsId, menuId, isEnforced: true)]);

        var caller = FakeCurrentUser.Authenticated().ForTenant(TenantA);
        var handler = new ResetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new ResetAdminWorkspaceEntryCommand("crm"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task ResetAdminWorkspaceEntry_ShouldReachPastGate_WhenCallerIsSuperAdmin()
    {
        var wsId = Guid.NewGuid();
        var menuId = Guid.NewGuid();
        var (_, _, eval) = BuildEvaluatedWorkspace(wsId, "crm", menuId, "crm-leads");
        var roleId = eval.ScopedRoles![0].Id;

        var evalSvc = Substitute.For<IMenuAccessEvaluationService>();
        evalSvc.EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>()).Returns(eval);
        var rolePolicyRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        rolePolicyRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([RoleWorkspaceEntryPolicy.Create(roleId, wsId, menuId, isEnforced: true)]);

        var caller = FakeCurrentUser.SuperAdmin().ForTenant(TenantA);
        var handler = new ResetAdminWorkspaceEntryCommandHandler(
            caller,
            evalSvc,
            Substitute.For<IAdminWorkspaceEntryPreferenceRepository>(),
            rolePolicyRepo,
            Substitute.For<IIdentityUnitOfWork>(),
            _l
        );

        var result = await handler.Handle(
            new ResetAdminWorkspaceEntryCommand("crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
    }

    // ── UpsertRoleWorkspaceEntriesCommandHandler ──────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(UpsertRoleWorkspaceEntriesCommandHandler),
        "refuses role workspace entry policy mutation with 403 when target role priority is at or above caller priority"
    )]
    public async Task UpsertRoleWorkspaceEntries_ShouldRefuse_WhenRolePriorityExceedsCaller()
    {
        var roleId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = TenantA,
            NameEn = "Peer",
            NameAr = "ند",
            Code = "PEER",
            Priority = 5,
        };
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.update");

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(caller.Id!.Value, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = caller.Id.Value,
                    TenantId = TenantA,
                    Username = "mgr",
                    Email = "mgr@example.test",
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            IsActive = true,
                            Role = new Role
                            {
                                Id = Guid.NewGuid(),
                                Priority = 10,
                                Code = "MGR",
                            },
                        },
                    ],
                }
            );
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var validator = new LandingTargetValidator(
            Substitute.For<IMenuItemRepository>(),
            Substitute.For<IWorkspaceRepository>(),
            _l
        );
        var handler = new UpsertRoleWorkspaceEntriesCommandHandler(
            roleRepo,
            adminRepo,
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            _enc,
            caller,
            _l,
            validator
        );

        var result = await handler.Handle(
            new UpsertRoleWorkspaceEntriesCommand(roleId.ToString(), []),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
    }

    // ── DeleteRoleWorkspaceEntryCommandHandler ────────────────────────────────────

    [Fact]
    [AuthorizationRefusal(
        typeof(DeleteRoleWorkspaceEntryCommandHandler),
        "refuses deleting role workspace entry policy with 403 when target role priority is at or above caller priority"
    )]
    public async Task DeleteRoleWorkspaceEntry_ShouldRefuse_WhenRolePriorityExceedsCaller()
    {
        var roleId = Guid.NewGuid();
        var role = new Role
        {
            Id = roleId,
            TenantId = TenantA,
            NameEn = "Peer",
            NameAr = "ند",
            Code = "PEER",
            Priority = 5,
        };
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.update");

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo.GetWithPermissionsAsync(roleId, Arg.Any<CancellationToken>()).Returns(role);
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetWithRolesAsync(caller.Id!.Value, Arg.Any<CancellationToken>())
            .Returns(
                new Admin
                {
                    Id = caller.Id.Value,
                    TenantId = TenantA,
                    Username = "mgr",
                    Email = "mgr@example.test",
                    AdminRoles =
                    [
                        new AdminRole
                        {
                            IsActive = true,
                            Role = new Role
                            {
                                Id = Guid.NewGuid(),
                                Priority = 10,
                                Code = "MGR",
                            },
                        },
                    ],
                }
            );
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.update", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var handler = new DeleteRoleWorkspaceEntryCommandHandler(
            roleRepo,
            adminRepo,
            Substitute.For<IWorkspaceRepository>(),
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            dataScope,
            _enc,
            caller,
            _l
        );

        var result = await handler.Handle(
            new DeleteRoleWorkspaceEntryCommand(roleId.ToString(), "crm"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.RoleInsufficientPriority);
    }

    // ── GetRoleWorkspaceEntriesQueryHandler (ScopeOnly / NotFound surface) ───────

    [Fact]
    public async Task GetRoleWorkspaceEntries_CrossTenantOrPlatform_ReturnsNotFound()
    {
        var foreignRoleId = Guid.NewGuid();
        var foreignRole = new Role
        {
            Id = foreignRoleId,
            TenantId = TenantB,
            NameEn = "Foreign",
            NameAr = "أجنبي",
            Code = "FOREIGN",
            Priority = 20,
        };
        var caller = FakeCurrentUser
            .Authenticated()
            .ForTenant(TenantA)
            .WithPermissions("roles.view");

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(foreignRoleId, Arg.Any<CancellationToken>())
            .Returns(foreignRole);
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("roles.view", Arg.Any<CancellationToken>())
            .Returns([TenantA]);

        var handler = new GetRoleWorkspaceEntriesQueryHandler(
            roleRepo,
            Substitute.For<IRoleWorkspaceEntryPolicyRepository>(),
            dataScope,
            _enc,
            caller,
            _l
        );

        var result = await handler.Handle(
            new GetRoleWorkspaceEntriesQuery(foreignRoleId.ToString()),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result.Error.Code.Should().Be(ErrorCodes.NotFound);
    }
}
