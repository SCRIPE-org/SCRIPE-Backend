using System.Diagnostics.Metrics;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.Role;
using Identity.Application.DTOs.Auth;
using Identity.Application.Queries.Admin;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Identity.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Integration tests for Workspace Entry resolution, navigation bootstrap, and telemetry covering:
/// <see cref="GetAuthorizedNavigationQueryHandler"/> (bootstrap + JIT),
/// <see cref="GetAuthorizedWorkspacesQueryHandler"/>,
/// <see cref="CloneRoleCommandHandler"/>,
/// <see cref="GetAdminEffectiveLandingQueryHandler"/> (<c>?workspaceKey=</c> &amp; redaction),
/// and OpenTelemetry <c>scripe.nav.workspace_entry.*</c> counters.
/// </summary>
public sealed class WorkspaceEntryIntegrationTests
{
    [Fact]
    public async Task NavigationBootstrap_JitFetch_And_Workspaces_EmitConsistentWorkspaceEntryFields_AndTelemetry()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var crmWs = CreateCrmWorkspace();
        var leads = CreateLeaf("crm-leads", "/crm/leads", crmWs, "crm.leads");
        var deals = CreateLeaf("crm-deals", "/crm/deals", crmWs, "crm.deals");

        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Sales Manager",
            NameAr = "مدير مبيعات",
            Code = "SALES_MGR",
            Priority = 5,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "mgr",
            Email = "mgr@test.local",
            AdminRoles =
            [
                new AdminRole
                {
                    AdminId = adminId,
                    RoleId = role.Id,
                    TenantId = tenantId,
                    Role = role,
                    IsActive = true,
                },
            ],
        };
        var enforcedPol = RoleWorkspaceEntryPolicy.Create(
            role.Id,
            crmWs.Id,
            deals.Id,
            isEnforced: true
        );

        var workspacesRepo = Substitute.For<IWorkspaceRepository>();
        workspacesRepo.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([leads, deals]);
        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo
            .GetActiveRoleSummariesAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(new AdminActiveRoleSummariesLookup(true, admin));
        var pinRepo = Substitute.For<IAdminWorkspacePinRepository>();
        pinRepo.GetByAdminIdAsync(adminId, tenantId, Arg.Any<CancellationToken>()).Returns([]);
        var polRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        polRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([enforcedPol]);
        var prefRepo = Substitute.For<IAdminWorkspaceEntryPreferenceRepository>();
        prefRepo
            .GetByAdminAndContextAsync(
                adminId,
                tenantId.ToString("D"),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        var fc = CreateFeatureChecker("CRM.Enabled");
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));

        var cu = Substitute.For<ICurrentUser>();
        cu.Id.Returns(adminId);
        cu.TenantId.Returns(tenantId);
        cu.ClaimTenantId.Returns(tenantId);
        cu.ContextTenantId.Returns(tenantId);
        cu.Permissions.Returns(
            new HashSet<string>(
                ["crm.leads.view", "crm.deals.view"],
                StringComparer.OrdinalIgnoreCase
            )
        );

        long resolutionsObserved = 0;
        using var meterListener = new MeterListener();
        meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Meter.Name == AdminLandingResolutionService.TelemetrySourceName)
                listener.EnableMeasurementEvents(instrument);
        };
        meterListener.SetMeasurementEventCallback<long>(
            (inst, value, _, _) =>
            {
                if (inst.Name == "scripe.nav.workspace_entry.resolutions.total")
                    Interlocked.Add(ref resolutionsObserved, value);
            }
        );
        meterListener.Start();

        var landingSvc = new AdminLandingResolutionService(
            NullLogger<AdminLandingResolutionService>.Instance
        );
        var navHandler = new GetAuthorizedNavigationQueryHandler(
            menuRepo,
            Substitute.For<IRoleMenuItemRepository>(),
            Substitute.For<ITenantMenuOverrideRepository>(),
            adminRepo,
            workspacesRepo,
            cu,
            fc,
            idEnc,
            pinRepo,
            Substitute.For<IAdminPermissionCache>(),
            new MenuAccessEvaluator(),
            landingSvc,
            Substitute.For<ISovereignAccountRepository>(),
            Substitute.For<ITenantMembershipRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<ITenantHierarchyService>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            polRepo,
            prefRepo
        );

        var bootstrap = await navHandler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );
        bootstrap.IsSuccess.Should().BeTrue();
        var bootGroup = bootstrap.Value.WorkspaceGroups.Single(g => g.WorkspaceKey == "crm");
        bootGroup.EffectiveHomeRoute.Should().Be("/crm/deals");
        bootGroup.EffectiveHomeSource.Should().Be("RoleEnforced");
        bootGroup.EffectiveHomeMenuSlug.Should().Be("crm-deals");
        bootGroup.EffectiveHomeLabelEn.Should().Be("crm-deals");
        bootGroup.EffectiveHomeLabelAr.Should().Be("crm-deals");
        bootGroup.IsEffectiveHomeEnforced.Should().BeTrue();
        bootGroup.EnforcingRoleName.Should().Be("Sales Manager");

        // JIT fetch emits exact same metadata
        var jit = await navHandler.Handle(
            new GetAuthorizedNavigationQuery(WorkspaceKey: "crm"),
            CancellationToken.None
        );
        jit.IsSuccess.Should().BeTrue();
        var jitGroup = jit.Value.WorkspaceGroups.Single();
        jitGroup.EffectiveHomeRoute.Should().Be("/crm/deals");
        jitGroup.EffectiveHomeSource.Should().Be("RoleEnforced");
        jitGroup.EffectiveHomeMenuSlug.Should().Be("crm-deals");
        jitGroup.IsEffectiveHomeEnforced.Should().BeTrue();
        jitGroup.EnforcingRoleName.Should().Be("Sales Manager");

        // GET /workspaces emits exact same metadata on WorkspaceStub
        var wsHandler = new GetAuthorizedWorkspacesQueryHandler(
            workspacesRepo,
            menuRepo,
            cu,
            fc,
            idEnc,
            pinRepo,
            Substitute.For<IRoleMenuItemRepository>(),
            Substitute.For<ITenantMenuOverrideRepository>(),
            adminRepo,
            Substitute.For<IAdminPermissionCache>(),
            new MenuAccessEvaluator(),
            Substitute.For<ITenantMembershipRepository>(),
            Substitute.For<IRoleRepository>(),
            Substitute.For<ITenantHierarchyService>(),
            polRepo,
            prefRepo,
            landingSvc
        );
        var stubs = await wsHandler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );
        stubs.IsSuccess.Should().BeTrue();
        var stub = stubs.Value.Single(s => s.WorkspaceKey == "crm");
        stub.EffectiveHomeRoute.Should().Be("/crm/deals");
        stub.EffectiveHomeSource.Should().Be("RoleEnforced");
        stub.EffectiveHomeMenuSlug.Should().Be("crm-deals");
        stub.IsEffectiveHomeEnforced.Should().BeTrue();
        stub.EnforcingRoleName.Should().Be("Sales Manager");

        Interlocked.Read(ref resolutionsObserved).Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public async Task CloneRoleCommandHandler_CopiesPermittedPolicies_AndFiltersUnauthorizedOrPlatformOnly()
    {
        var tenantId = Guid.NewGuid();
        var sourceRoleId = Guid.NewGuid();
        var crmWs = CreateCrmWorkspace();
        var platformOnlyWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "platform-only",
            NameEn = "Platform",
            NameAr = "منصة",
            Type = WorkspaceType.Admin,
            ContextScope = WorkspaceContextScope.PlatformOnly,
            SortOrder = 1,
            IsEnabled = true,
        };

        var permittedItem = CreateLeaf("crm-leads", "/crm/leads", crmWs, "crm.leads");
        var unheldItem = CreateLeaf("crm-billing", "/crm/billing", crmWs, "crm.billing");
        var platformItem = CreateLeaf("plat-ops", "/platform/ops", platformOnlyWs, "ops.view");

        var leadsViewPerm = new Permission
        {
            Id = Guid.NewGuid(),
            Resource = "crm.leads",
            Action = "view",
        };
        var sourceRole = new Role
        {
            Id = sourceRoleId,
            TenantId = tenantId,
            NameEn = "Source",
            NameAr = "مصدر",
            Code = "SRC",
            Priority = 5,
            IsActive = true,
            RolePermissions =
            [
                new RolePermission
                {
                    RoleId = sourceRoleId,
                    PermissionId = leadsViewPerm.Id,
                    Permission = leadsViewPerm,
                },
            ],
        };

        var roleRepo = Substitute.For<IRoleRepository>();
        roleRepo
            .GetWithPermissionsAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns(sourceRole);
        roleRepo
            .CodeExistsAsync(Arg.Any<string>(), tenantId, null, Arg.Any<CancellationToken>())
            .Returns(false);

        var polRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        var validPolicy = RoleWorkspaceEntryPolicy.Create(
            sourceRoleId,
            crmWs.Id,
            permittedItem.Id,
            isEnforced: true
        );
        validPolicy.Workspace = crmWs;
        validPolicy.MenuItem = permittedItem;

        var unheldPolicy = RoleWorkspaceEntryPolicy.Create(
            sourceRoleId,
            crmWs.Id,
            unheldItem.Id,
            isEnforced: true
        );
        unheldPolicy.Workspace = crmWs;
        unheldPolicy.MenuItem = unheldItem;

        var platPolicy = RoleWorkspaceEntryPolicy.Create(
            sourceRoleId,
            platformOnlyWs.Id,
            platformItem.Id,
            isEnforced: false
        );
        platPolicy.Workspace = platformOnlyWs;
        platPolicy.MenuItem = platformItem;

        polRepo
            .GetByRoleIdAsync(sourceRoleId, Arg.Any<CancellationToken>())
            .Returns([validPolicy, unheldPolicy, platPolicy]);

        var addedPolicies = new List<RoleWorkspaceEntryPolicy>();
        polRepo
            .When(r =>
                r.AddAsync(Arg.Any<RoleWorkspaceEntryPolicy>(), Arg.Any<CancellationToken>())
            )
            .Do(ci => addedPolicies.Add(ci.Arg<RoleWorkspaceEntryPolicy>()));

        var cu = Substitute.For<ICurrentUser>();
        cu.HasPermissionForTenant("roles.create", tenantId).Returns(true);
        cu.Permissions.Returns(["crm.leads.view"]);
        cu.RestrictedFields.Returns(new Dictionary<string, List<string>>());
        cu.PermissionScopes.Returns(new Dictionary<string, string>());

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var uow = Substitute.For<IIdentityUnitOfWork>();
        uow.ExecuteInTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<Result<Guid>>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                ci.Arg<Func<CancellationToken, Task<Result<Guid>>>>()(CancellationToken.None)
            );

        var handler = new CloneRoleCommandHandler(
            roleRepo,
            cu,
            localizer,
            roleWorkspaceEntryPolicyRepository: polRepo,
            unitOfWork: uow
        );

        var result = await handler.Handle(
            new CloneRoleCommand(sourceRoleId, "Cloned", "مستنسخ", null, null),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        await uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        var cloned = addedPolicies.Should().ContainSingle().Subject;
        cloned.RoleId.Should().Be(result.Value);
        cloned.WorkspaceId.Should().Be(crmWs.Id);
        cloned.MenuItemId.Should().Be(permittedItem.Id);
        cloned.IsEnforced.Should().BeTrue();
    }

    [Fact]
    public async Task EffectiveLandingDiagnostics_FiltersByWorkspaceKey_AndRedactsOutOfScopeEnforcingRoles()
    {
        var childTenantId = Guid.NewGuid();
        var parentTenantId = Guid.NewGuid();
        var targetAdminId = Guid.NewGuid();
        var crmWs = CreateCrmWorkspace();
        var venueWs = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "venue",
            NameEn = "Venue",
            NameAr = "الملاعب",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 3,
            FeatureFlag = "Venue.Enabled",
            IsEnabled = true,
        };
        var leads = CreateLeaf("crm-leads", "/crm/leads", crmWs, "crm.leads");
        var bookings = CreateLeaf("venue-bookings", "/venue/bookings", venueWs, "venue.bookings");

        // Parent ancestor role (Priority 1) enforces crm-leads on childTenant admin
        var ancestorRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = parentTenantId,
            NameEn = "Holding Group Ops",
            NameAr = "عمليات المجموعة",
            Code = "HOLDING_OPS",
            Priority = 1,
            IsActive = true,
        };
        var childRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = childTenantId,
            NameEn = "Branch Sales",
            NameAr = "مبيعات الفرع",
            Code = "BRANCH_SALES",
            Priority = 20,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = targetAdminId,
            TenantId = childTenantId,
            Username = "branch_user",
            Email = "branch@test.local",
            AdminRoles =
            [
                new AdminRole
                {
                    AdminId = targetAdminId,
                    RoleId = ancestorRole.Id,
                    TenantId = parentTenantId,
                    InheritToChildren = true,
                    Role = ancestorRole,
                    IsActive = true,
                },
                new AdminRole
                {
                    AdminId = targetAdminId,
                    RoleId = childRole.Id,
                    TenantId = childTenantId,
                    Role = childRole,
                    IsActive = true,
                },
            ],
        };

        var ancestorPolicy = RoleWorkspaceEntryPolicy.Create(
            ancestorRole.Id,
            crmWs.Id,
            leads.Id,
            isEnforced: true
        );
        var childPolicy = RoleWorkspaceEntryPolicy.Create(
            childRole.Id,
            crmWs.Id,
            leads.Id,
            isEnforced: false
        );

        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-admin").Returns(targetAdminId);
        idEnc.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));

        var adminRepo = Substitute.For<IAdminRepository>();
        adminRepo.GetWithRolesAsync(targetAdminId, Arg.Any<CancellationToken>()).Returns(admin);
        adminRepo
            .GetActiveRoleSummariesAsync(targetAdminId, Arg.Any<CancellationToken>())
            .Returns(new AdminActiveRoleSummariesLookup(true, admin));

        // Caller is restricted to childTenantId ONLY (never parentTenantId)
        var dataScope = Substitute.For<IDataScopeService>();
        dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([childTenantId]);

        var sec = Substitute.For<IAdminSecurityService>();
        sec.ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["HOLDING_OPS", "BRANCH_SALES"],
                    ["crm.leads.view", "venue.bookings.view"],
                    childTenantId,
                    null,
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );

        var hierarchy = Substitute.For<ITenantHierarchyService>();
        hierarchy
            .IsDescendantOrSameAsync(parentTenantId, childTenantId, Arg.Any<CancellationToken>())
            .Returns(true);

        var wsRepo = Substitute.For<IWorkspaceRepository>();
        wsRepo.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs, venueWs]);
        var menuRepo = Substitute.For<IMenuItemRepository>();
        menuRepo.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([leads, bookings]);

        var polRepo = Substitute.For<IRoleWorkspaceEntryPolicyRepository>();
        polRepo
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([ancestorPolicy, childPolicy]);

        var prefRepo = Substitute.For<IAdminWorkspaceEntryPreferenceRepository>();
        prefRepo
            .GetByAdminAndContextAsync(
                targetAdminId,
                childTenantId.ToString("D"),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);

        var sovRepo = Substitute.For<ISovereignAccountRepository>();
        sovRepo
            .GetPreferenceReadOnlyAsync(targetAdminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var handler = new GetAdminEffectiveLandingQueryHandler(
            adminRepo,
            idEnc,
            dataScope,
            sec,
            menuRepo,
            Substitute.For<IRoleMenuItemRepository>(),
            Substitute.For<ITenantMenuOverrideRepository>(),
            wsRepo,
            CreateFeatureChecker("CRM.Enabled", "Venue.Enabled"),
            sovRepo,
            localizer,
            new AdminLandingResolutionService(NullLogger<AdminLandingResolutionService>.Instance),
            Substitute.For<IAdminPermissionCache>(),
            new MenuAccessEvaluator(),
            Substitute.For<ITenantMembershipRepository>(),
            Substitute.For<IRoleRepository>(),
            hierarchy,
            Substitute.For<ITenantMembershipContextResolver>(),
            Substitute.For<ISubscriptionStatusProvider>(),
            polRepo,
            prefRepo,
            new WorkspaceEntryDiagnosticsService()
        );

        var result = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-admin", WorkspaceKey: "crm"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var entry = result.Value.WorkspaceEntries!.Should().ContainSingle().Subject;
        entry.WorkspaceKey.Should().Be("crm");
        entry.ResolvedRoute.Should().Be("/crm/leads");
        entry.EffectiveHomeSource.Should().Be("RoleEnforced");
        entry.IsEnforced.Should().BeTrue();
        // Ancestor role name redacted because caller lacks parentTenantId scope!
        entry.EnforcingRoleName.Should().BeNull();
        entry.RoleCandidates.Should().NotContain(c => c.RoleCode == "HOLDING_OPS");
        entry.RoleCandidates.Should().ContainSingle(c => c.RoleCode == "BRANCH_SALES");
    }

    private static Workspace CreateCrmWorkspace() =>
        new()
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "إدارة العملاء",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 2,
            HomeRoute = "/crm",
            FeatureFlag = "CRM.Enabled",
            IsEnabled = true,
        };

    private static MenuItem CreateLeaf(string slug, string href, Workspace ws, string resource) =>
        new()
        {
            Id = Guid.NewGuid(),
            Slug = slug,
            NameEn = slug,
            NameAr = slug,
            Href = href,
            WorkspaceId = ws.Id,
            Workspace = ws,
            Resource = resource,
            Order = 1,
            IsActive = true,
        };

    private static IFeatureChecker CreateFeatureChecker(params string[] flags)
    {
        var fc = Substitute.For<IFeatureChecker>();
        fc.GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(new HashSet<string>(flags, StringComparer.OrdinalIgnoreCase));
        return fc;
    }
}
