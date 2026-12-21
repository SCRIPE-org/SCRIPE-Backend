using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Account;
using Identity.Application.DTOs.Admin;
using Identity.Application.DTOs.Auth;
using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Admin;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// TDD verification for Task 6: 6-tier AdminLandingResolutionService precedence, Super Admin immunity,
/// deterministic 4-key tie-breaker, MembershipMode role isolation, single-pass navigation bootstrap,
/// and GET /api/v1/admins/{id}/effective-landing diagnostics.
/// </summary>
public sealed class AdminLandingResolutionServiceTests
{
    private readonly IWorkspaceRepository _workspaces = Substitute.For<IWorkspaceRepository>();
    private readonly IMenuItemRepository _menuItems = Substitute.For<IMenuItemRepository>();
    private readonly IRoleMenuItemRepository _roleMenuItems =
        Substitute.For<IRoleMenuItemRepository>();
    private readonly ITenantMenuOverrideRepository _overrides =
        Substitute.For<ITenantMenuOverrideRepository>();
    private readonly IAdminRepository _admins = Substitute.For<IAdminRepository>();
    private readonly IFeatureChecker _features = Substitute.For<IFeatureChecker>();
    private readonly IAdminPermissionCache _permissionCache =
        Substitute.For<IAdminPermissionCache>();
    private readonly IIdEncryptionService _ids = Substitute.For<IIdEncryptionService>();
    private readonly IAdminWorkspacePinRepository _pins =
        Substitute.For<IAdminWorkspacePinRepository>();
    private readonly ISovereignAccountRepository _sovereignRepo =
        Substitute.For<ISovereignAccountRepository>();
    private readonly ITenantMembershipRepository _memberships =
        Substitute.For<ITenantMembershipRepository>();
    private readonly IRoleRepository _roles = Substitute.For<IRoleRepository>();
    private readonly IDataScopeService _dataScope = Substitute.For<IDataScopeService>();
    private readonly IAdminSecurityService _security = Substitute.For<IAdminSecurityService>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ITenantHierarchyService _hierarchy = Substitute.For<ITenantHierarchyService>();
    private readonly ITenantMembershipContextResolver _membershipResolver =
        Substitute.For<ITenantMembershipContextResolver>();
    private readonly ISubscriptionStatusProvider _subStatus =
        Substitute.For<ISubscriptionStatusProvider>();

    private static readonly Workspace AdminWs = new()
    {
        Id = Guid.NewGuid(),
        Key = "admin",
        NameEn = "Administration",
        NameAr = "الإدارة",
        Type = WorkspaceType.Admin,
        ContextScope = WorkspaceContextScope.Both,
        SortOrder = 1,
        HomeRoute = "/overview",
        PlatformHomeRoute = "/overview",
        IsEnabled = true,
    };

    private static readonly Workspace VenueWs = new()
    {
        Id = Guid.NewGuid(),
        Key = "venue",
        NameEn = "Venue",
        NameAr = "الملاعب",
        Type = WorkspaceType.Module,
        ContextScope = WorkspaceContextScope.TenantOnly,
        SortOrder = 2,
        HomeRoute = "/venue",
        FeatureFlag = "Venue.Enabled",
        IsEnabled = true,
    };

    private static readonly Workspace CrmWs = new()
    {
        Id = Guid.NewGuid(),
        Key = "crm",
        NameEn = "CRM",
        NameAr = "المبيعات",
        Type = WorkspaceType.Module,
        ContextScope = WorkspaceContextScope.TenantOnly,
        SortOrder = 3,
        HomeRoute = "/crm",
        FeatureFlag = "CRM.Enabled",
        IsEnabled = true,
    };

    public AdminLandingResolutionServiceTests()
    {
        _localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());
        _ids.Encrypt(Arg.Any<Guid>()).Returns(ci => ci.Arg<Guid>().ToString("N"));
        _roleMenuItems
            .GetByRoleIdsAsync(Arg.Any<IEnumerable<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _overrides
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            )
            .Returns([]);
        _permissionCache
            .GetPlatformOnlyPermissionCodesAsync(Arg.Any<CancellationToken>())
            .Returns(new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        _pins
            .GetByAdminIdAsync(Arg.Any<Guid>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns([]);
        _features
            .GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    ["Venue.Enabled", "CRM.Enabled"],
                    StringComparer.OrdinalIgnoreCase
                )
            );
    }

    private static AdminLandingResolutionService CreateService() =>
        new(NullLogger<AdminLandingResolutionService>.Instance);

    private static ICurrentUser CreateCurrentUser(
        Guid? tenantId = null,
        bool isSuperAdmin = false,
        bool isSystemProtectedAdmin = false,
        params string[] permissions
    )
    {
        var permSet = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns(Guid.NewGuid());
        currentUser.IsAuthenticated.Returns(true);
        currentUser.TenantId.Returns(tenantId);
        currentUser.ClaimTenantId.Returns(tenantId);
        currentUser.ContextTenantId.Returns(tenantId);
        currentUser.IsSuperAdmin.Returns(isSuperAdmin);
        currentUser.IsSystemProtectedAdmin.Returns(isSystemProtectedAdmin);
        currentUser.Permissions.Returns(permSet);
        currentUser
            .HasPermission(Arg.Any<string>())
            .Returns(ci => permSet.Contains(ci.Arg<string>()));
        return currentUser;
    }

    private static MenuItem Leaf(string slug, string href, Workspace ws, string? resource = null) =>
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
            IsActive = true,
            Order = 1,
        };

    private static MenuAccessEvaluationResult BuildEvaluation(
        Workspace[] workspaces,
        MenuItem[] items,
        Role[] scopedRoles,
        Admin? loadedAdmin = null,
        IReadOnlySet<string>? unlockedFlags = null,
        bool isSuperAdmin = false,
        bool isProtected = false,
        Guid? effectiveTenantId = null,
        Guid? claimTenantId = null,
        string[]? permissions = null
    )
    {
        var flags = unlockedFlags
            ?? new HashSet<string>(
                ["Venue.Enabled", "CRM.Enabled"],
                StringComparer.OrdinalIgnoreCase
            );

        var evaluator = new MenuAccessEvaluator();
        var ctx = new MenuAccessEvaluationContext(
            AdminId: loadedAdmin?.Id ?? Guid.NewGuid(),
            EffectiveTenantId: effectiveTenantId,
            ClaimTenantId: claimTenantId,
            IsSuperAdmin: isSuperAdmin,
            IsSystemProtectedAdmin: isProtected,
            EnabledWorkspaces: workspaces,
            ActiveMenuItems: items,
            AdminPermissions: new HashSet<string>(
                permissions ?? [],
                StringComparer.OrdinalIgnoreCase
            ),
            PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ExplicitlyHiddenByRole: new HashSet<Guid>(),
            OverridesByMenuItemId: new Dictionary<Guid, TenantMenuOverride>(),
            FeatureChecker: Substitute.For<IFeatureChecker>()
        );
        // Evaluate synchronously through real MenuAccessEvaluator helper using precomputed unlocked flags
        var evalTask = evaluator.EvaluateAsync(
            ctx with
            {
                FeatureChecker = FakeFeatureCheckerWithFlags(flags),
            },
            CancellationToken.None
        );
        var evaluated = evalTask.GetAwaiter().GetResult();
        var activeMenuSlugs = items
            .Where(m => !string.IsNullOrWhiteSpace(m.Slug))
            .Select(m => m.Slug)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return evaluated with
        {
            LoadedAdmin = loadedAdmin,
            ScopedRoles = scopedRoles,
            ActiveMenuSlugs = activeMenuSlugs,
        };
    }

    private static IFeatureChecker FakeFeatureCheckerWithFlags(IReadOnlySet<string> flags)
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

    [Fact]
    public async Task PlatformSuperAdmin_IsImmuneToSecondaryEnforcedRole_AndFallsThroughToHubWhenMultiWorkspace()
    {
        var tenantId = Guid.NewGuid();
        var overviewItem = Leaf("overview", "/overview", AdminWs, "dashboard.view");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        var enforcedCustomRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Front Desk",
            NameAr = "استقبال",
            Code = "FRONT_DESK",
            Priority = 0, // Highest priority number should NOT trap Platform Super Admin
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var currentUser = CreateCurrentUser(
            tenantId: null,
            isSuperAdmin: true,
            isSystemProtectedAdmin: true
        );
        currentUser.ClaimTenantId.Returns((Guid?)null);

        var eval = BuildEvaluation(
            [AdminWs, VenueWs],
            [overviewItem, bookingsItem],
            [enforcedCustomRole],
            isSuperAdmin: true,
            isProtected: true,
            effectiveTenantId: tenantId,
            claimTenantId: null
        );

        var svc = CreateService();
        var res = await svc.ResolveAsync(
            eval,
            preference: null,
            currentUser: currentUser,
            effectiveTenantId: tenantId
        );

        res.Route.Should().Be("/hub");
        res.TargetKind.Should().Be("hub");
        res.SourceReason.Should().Be("MultiWorkspaceHub");
        res.IsEnforced.Should().BeFalse();
        res.EnforcingRoleName.Should().BeNull();
    }

    [Fact]
    public async Task TenantSuperAdmin_IsImmuneToEnforcedRole_FallsThroughToHub_UnlessPersonalPreferenceSet()
    {
        var tenantId = Guid.NewGuid();
        var overviewItem = Leaf("overview", "/overview", AdminWs, "dashboard.view");
        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var tenantSaRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Tenant Super Admin",
            NameAr = "مدير المستأجر",
            Code = "TENANT_SUPER_ADMIN",
            Priority = 1,
            IsTenantSuperAdmin = true,
            IsSystem = true,
            IsActive = true,
        };
        var inheritedEnforcedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Locked Sales",
            NameAr = "مبيعات",
            Code = "SALES_LOCKED",
            Priority = 0,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId,
            permissions: ["dashboard.view", "crm.leads.view"]
        );

        var eval = BuildEvaluation(
            [AdminWs, CrmWs],
            [overviewItem, leadsItem],
            [tenantSaRole, inheritedEnforcedRole],
            isSuperAdmin: false,
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["dashboard.view", "crm.leads.view"]
        );

        var svc = CreateService();

        // Without personal preference -> Tier 5 MultiWorkspaceHub (immune to Tier 2 IsLandingEnforced)
        var defaultRes = await svc.ResolveAsync(eval, null, currentUser, tenantId);
        defaultRes.Route.Should().Be("/hub");
        defaultRes.TargetKind.Should().Be("hub");
        defaultRes.SourceReason.Should().Be("MultiWorkspaceHub");
        defaultRes.IsEnforced.Should().BeFalse();

        // With Tier 3 personal preference -> Personal preference wins cleanly
        var pref = new AdminPreference
        {
            AdminId = Guid.NewGuid(),
            TenantId = tenantId,
            StartupPreferencesJson = System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, StartupPreferenceEntryDto>
                {
                    [tenantId.ToString("D")] = new(
                        "menu:crm-leads",
                        new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)
                    ),
                },
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };
        var prefRes = await svc.ResolveAsync(eval, pref, currentUser, tenantId);
        prefRes.Route.Should().Be("/crm/leads");
        prefRes.SourceReason.Should().Be("AdminPreference");
        prefRes.IsEnforced.Should().BeFalse();

        // Explicit Tier 3 "overview" preference still resolves to /overview cleanly
        var overviewPref = new AdminPreference
        {
            AdminId = Guid.NewGuid(),
            TenantId = tenantId,
            StartupPreferencesJson = System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, StartupPreferenceEntryDto>
                {
                    [tenantId.ToString("D")] = new(
                        "overview",
                        new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)
                    ),
                },
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };
        var overviewRes = await svc.ResolveAsync(eval, overviewPref, currentUser, tenantId);
        overviewRes.Route.Should().Be("/overview");
        overviewRes.TargetKind.Should().Be("overview");
        overviewRes.SourceReason.Should().Be("AdminPreference");
        overviewRes.IsEnforced.Should().BeFalse();
    }

    [Fact]
    public async Task Tier2_EnforcedRole_BeatsPersonalPreference_AndTieBreakerUses4KeysDeterministically()
    {
        var tenantId = Guid.NewGuid();
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");

        // Role A: Tenant-scoped, Priority 10, MenuItem specificity (0) -> should beat Global Priority 5 AND Workspace/Alpha-later tie
        var roleA = new Role
        {
            Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
            TenantId = tenantId,
            NameEn = "Frontline Reception",
            NameAr = "الاستقبال",
            Code = "RECEPTION_A",
            Priority = 10,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var roleBGlobal = new Role
        {
            Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            TenantId = null,
            NameEn = "Global Sales",
            NameAr = "مبيعات عامة",
            Code = "AAA_GLOBAL",
            Priority = 5, // Lower numeric priority, but TenantSpecific (0) < Global (1)!
            DefaultLandingTarget = "workspace:crm",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var roleCWorkspace = new Role
        {
            Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
            TenantId = tenantId,
            NameEn = "Tenant Venue Mgr",
            NameAr = "مدير ملعب",
            Code = "AAA_VENUE",
            Priority = 10, // Same priority & tenant specificity as roleA, but Workspace (1) > MenuItem (0)
            DefaultLandingTarget = "workspace:venue",
            IsLandingEnforced = true,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId,
            permissions: ["venue.bookings.view", "crm.leads.view"]
        );

        var pref = new AdminPreference
        {
            AdminId = Guid.NewGuid(),
            TenantId = tenantId,
            StartupPreferencesJson = System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, StartupPreferenceEntryDto>
                {
                    [tenantId.ToString("D")] = new(
                        "menu:crm-leads",
                        new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)
                    ),
                },
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };

        var eval = BuildEvaluation(
            [VenueWs, CrmWs],
            [bookingsItem, leadsItem],
            [roleBGlobal, roleCWorkspace, roleA],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["venue.bookings.view", "crm.leads.view"]
        );

        var res = await CreateService().ResolveAsync(eval, pref, currentUser, tenantId);
        res.Route.Should().Be("/venue/bookings");
        res.TargetKind.Should().Be("menu");
        res.WorkspaceKey.Should().Be("venue");
        res.SourceReason.Should().Be("RoleEnforced");
        res.IsEnforced.Should().BeTrue();
        res.EnforcingRoleName.Should().Be("Frontline Reception");
    }

    [Fact]
    public async Task InvalidHigherPriorityRole_IsSkipped_AndFallsThroughToValidSecondaryRoleWithFallbackFlag()
    {
        var tenantId = Guid.NewGuid();
        var dealsItem = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");

        // Role A targets unauthorized menu:crm-deals (admin lacks crm.deals.view)
        var roleInvalid = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Locked Deals Role",
            NameAr = "صفقات",
            Code = "DEALS_LOCKED",
            Priority = 5,
            DefaultLandingTarget = "menu:crm-deals",
            IsLandingEnforced = false,
            IsActive = true,
        };
        // Role B targets unlocked workspace:venue
        var roleValid = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Venue Staff",
            NameAr = "موظف",
            Code = "VENUE_STAFF",
            Priority = 10,
            DefaultLandingTarget = "workspace:venue",
            IsLandingEnforced = false,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(tenantId, permissions: ["venue.bookings.view"]);

        var eval = BuildEvaluation(
            [VenueWs, CrmWs],
            [dealsItem, bookingsItem],
            [roleInvalid, roleValid],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["venue.bookings.view"]
        );

        var res = await CreateService().ResolveAsync(eval, null, currentUser, tenantId);
        res.Route.Should().Be("/venue/bookings");
        res.WorkspaceKey.Should().Be("venue");
        res.SourceReason.Should().Be("RoleDefault");
        res.WasFallbackApplied.Should().BeTrue();
        res.FallbackReason.Should().Be("target_unauthorized");
    }

    [Fact]
    public async Task MembershipContext_ResolvesLandingFromEffectiveRoleCode_AndNeverLeaksHomeRoles()
    {
        var adminId = Guid.NewGuid();
        var homeTenantA = Guid.NewGuid();
        var memberTenantB = Guid.NewGuid();

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");

        // Home role in Tenant A enforces crm-leads — MUST NOT leak into Tenant B MembershipMode!
        var homeRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenantA,
            NameEn = "Home Enforced CRM",
            NameAr = "منزلي",
            Code = "HOME_CRM",
            Priority = 0,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var membershipRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = memberTenantB,
            NameEn = "Tenant Coach",
            NameAr = "مدرب",
            Code = "TENANT_COACH",
            Priority = 20,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };

        var admin = new Admin
        {
            Id = adminId,
            TenantId = homeTenantA,
            Username = "coach",
            Email = "coach@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = homeRole.Id,
                    TenantId = homeTenantA,
                    IsActive = true,
                    Role = homeRole,
                },
            ],
        };

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([leadsItem, bookingsItem]);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _memberships
            .GetActiveForAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantMembership
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    MemberTenantId = memberTenantB,
                    EffectiveRoleCode = "TENANT_COACH",
                },
            ]);
        _roles
            .GetByCodeForTenantOrSystemAsync(
                "TENANT_COACH",
                memberTenantB,
                Arg.Any<CancellationToken>()
            )
            .Returns(membershipRole);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.Id.Returns((Guid?)adminId);
        currentUser.IsAuthenticated.Returns(true);
        currentUser.IsAdmin.Returns(true);
        currentUser.ClaimTenantId.Returns((Guid?)homeTenantA);
        currentUser.ContextTenantId.Returns((Guid?)memberTenantB);
        currentUser.TenantId.Returns((Guid?)memberTenantB);
        currentUser.IsMembershipContext.Returns(true);
        currentUser.Roles.Returns(["TENANT_COACH"]);
        currentUser.Permissions.Returns(["crm.leads.view", "venue.bookings.view"]);

        var handler = new GetAuthorizedNavigationQueryHandler(
            _menuItems,
            _roleMenuItems,
            _overrides,
            _admins,
            _workspaces,
            currentUser,
            _features,
            _ids,
            _pins,
            _permissionCache,
            new MenuAccessEvaluator(),
            CreateService(),
            _sovereignRepo,
            _memberships,
            _roles
        );

        var result = await handler.Handle(
            new GetAuthorizedNavigationQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Landing.Should().NotBeNull();
        result.Value.Landing!.Route.Should().Be("/venue/bookings");
        result.Value.Landing.WorkspaceKey.Should().Be("venue");
        result.Value.Landing.SourceReason.Should().Be("RoleEnforced");
        result.Value.Landing.EnforcingRoleName.Should().Be("Tenant Coach");
        // Frame-1 hydration loaded the winning workspace's MenuItems immediately
        result.Value.MenuItems.Should().ContainSingle(m => m.Href == "/venue/bookings");
    }

    [Fact]
    public async Task Tier5_WorkspaceCardinality_SingleAutoLaunches_MultiAndZeroResolveHub()
    {
        var tenantId = Guid.NewGuid();
        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        var svc = CreateService();

        var singleUser = CreateCurrentUser(tenantId, permissions: ["crm.leads.view"]);
        var singleEval = BuildEvaluation(
            [AdminWs, CrmWs, VenueWs],
            [leadsItem, bookingsItem],
            [],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["crm.leads.view"]
        );
        var singleRes = await svc.ResolveAsync(singleEval, null, singleUser, tenantId);
        singleRes.Route.Should().Be("/crm/leads");
        singleRes.WorkspaceKey.Should().Be("crm");
        singleRes.SourceReason.Should().Be("SingleWorkspaceAutoLaunch");

        var multiUser = CreateCurrentUser(
            tenantId,
            permissions: ["crm.leads.view", "venue.bookings.view"]
        );
        var multiEval = BuildEvaluation(
            [AdminWs, CrmWs, VenueWs],
            [leadsItem, bookingsItem],
            [],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["crm.leads.view", "venue.bookings.view"]
        );
        var multiRes = await svc.ResolveAsync(multiEval, null, multiUser, tenantId);
        multiRes.Route.Should().Be("/hub");
        multiRes.WorkspaceKey.Should().BeNull();
        multiRes.SourceReason.Should().Be("MultiWorkspaceHub");

        var zeroUser = CreateCurrentUser(tenantId);
        var zeroEval = BuildEvaluation(
            [AdminWs, CrmWs, VenueWs],
            [leadsItem, bookingsItem],
            [],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: []
        );
        var zeroRes = await svc.ResolveAsync(zeroEval, null, zeroUser, tenantId);
        zeroRes.Route.Should().Be("/hub");
        zeroRes.WorkspaceKey.Should().BeNull();
        zeroRes.SourceReason.Should().Be("ZeroWorkspaceHub");
    }

    [Fact]
    public async Task Tier1_DeepLink_OverridesEnforcedRoleWhenAuthorized_AndFallsBackWhenUnauthorizedOrUnsafe()
    {
        var tenantId = Guid.NewGuid();
        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        var dealsItem = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals");

        var enforcedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Enforced CRM",
            NameAr = "إلزامي",
            Code = "CRM_ENF",
            Priority = 10,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId,
            permissions: ["crm.leads.view", "venue.bookings.view"]
        );

        var eval = BuildEvaluation(
            [CrmWs, VenueWs],
            [leadsItem, bookingsItem, dealsItem],
            [enforcedRole],
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["crm.leads.view", "venue.bookings.view"]
        );

        var svc = CreateService();

        // Authorized explicit deep link beats Tier 2 IsLandingEnforced
        var deepLinkRes = await svc.ResolveAsync(
            eval,
            null,
            currentUser,
            tenantId,
            redirectPath: "/venue/bookings?tab=today"
        );
        deepLinkRes.Route.Should().Be("/venue/bookings?tab=today");
        deepLinkRes.TargetKind.Should().Be("deep_link");
        deepLinkRes.WorkspaceKey.Should().Be("venue");
        deepLinkRes.SourceReason.Should().Be("ExplicitDeepLink");
        deepLinkRes.IsEnforced.Should().BeFalse();

        // Unauthorized deep link falls cleanly to Tier 2 RoleEnforced
        var unauthDeepLink = await svc.ResolveAsync(
            eval,
            null,
            currentUser,
            tenantId,
            redirectPath: "/crm/deals"
        );
        unauthDeepLink.Route.Should().Be("/crm/leads");
        unauthDeepLink.SourceReason.Should().Be("RoleEnforced");
        unauthDeepLink.IsEnforced.Should().BeTrue();

        // Open-redirect deep link ignored -> Tier 2 RoleEnforced
        var evilDeepLink = await svc.ResolveAsync(
            eval,
            null,
            currentUser,
            tenantId,
            redirectPath: "//evil.example/phish"
        );
        evilDeepLink.Route.Should().Be("/crm/leads");
        evilDeepLink.SourceReason.Should().Be("RoleEnforced");
    }

    [Fact]
    public async Task StalePreference_TriggersFallbackTelemetry_AndBootstrapHydratesWinningWorkspaceAndEffectiveHomeRoute()
    {
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        var customWsNoHome = new Workspace
        {
            Id = Guid.NewGuid(),
            Key = "ops",
            NameEn = "Ops",
            NameAr = "عمليات",
            Type = WorkspaceType.Module,
            ContextScope = WorkspaceContextScope.TenantOnly,
            SortOrder = 4,
            HomeRoute = null,
            IsEnabled = true,
        };
        var opsLeaf = Leaf("ops-board", "/ops/board", customWsNoHome, "ops.board");

        var admin = new Admin
        {
            Id = adminId,
            TenantId = tenantId,
            Username = "opsuser",
            Email = "ops@scripe.test",
            AdminRoles = [],
        };
        var pref = new AdminPreference
        {
            AdminId = adminId,
            TenantId = tenantId,
            StartupPreferencesJson = System.Text.Json.JsonSerializer.Serialize(
                new Dictionary<string, StartupPreferenceEntryDto>
                {
                    [tenantId.ToString("D")] = new(
                        "menu:deleted-slug",
                        new DateTime(2026, 11, 20, 0, 0, 0, DateTimeKind.Utc)
                    ),
                },
                new System.Text.Json.JsonSerializerOptions(
                    System.Text.Json.JsonSerializerDefaults.Web
                )
            ),
        };

        _workspaces
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([VenueWs, customWsNoHome]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([bookingsItem, opsLeaf]);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns(pref);

        var currentUser = CreateCurrentUser(
            tenantId,
            permissions: ["venue.bookings.view", "ops.board.view"]
        );
        currentUser.Id.Returns(adminId);

        var handler = new GetAuthorizedNavigationQueryHandler(
            _menuItems,
            _roleMenuItems,
            _overrides,
            _admins,
            _workspaces,
            currentUser,
            _features,
            _ids,
            _pins,
            _permissionCache,
            new MenuAccessEvaluator(),
            CreateService(),
            _sovereignRepo,
            _memberships,
            _roles
        );

        var res = await handler.Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.AuthorizedRoutes.Should().Contain("/venue/bookings");
        res.Value.AuthorizedRoutes.Should().Contain("/ops/board");
        res.Value.WorkspaceRouteMap.Should().ContainKey("ops");
        res.Value.RouteDescriptors.Should().NotBeEmpty();

        var opsGroup = res.Value.WorkspaceGroups.Single(g => g.WorkspaceKey == "ops");
        opsGroup.EffectiveHomeRoute.Should().Be("/ops/board");
        var venueGroup = res.Value.WorkspaceGroups.Single(g => g.WorkspaceKey == "venue");
        venueGroup.EffectiveHomeRoute.Should().Be("/venue/bookings");

        res.Value.Landing.Should().NotBeNull();
        res.Value.Landing!.Route.Should().Be("/hub");
        res.Value.Landing.SourceReason.Should().Be("MultiWorkspaceHub");
        res.Value.Landing.WasFallbackApplied.Should().BeTrue();
        res.Value.Landing.FallbackReason.Should().Be("target_unavailable");
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_EnforcesDataScope_AndReturnsCandidateTrace()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var roleA = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            NameEn = "CRM Rep",
            NameAr = "مندوب",
            Code = "CRM_REP",
            Priority = 10,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var targetAdmin = new Admin
        {
            Id = adminId,
            TenantId = tenantA,
            Username = "rep",
            Email = "rep@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleA.Id,
                    TenantId = tenantA,
                    IsActive = true,
                    Role = roleA,
                },
            ],
        };

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        _ids.TryDecrypt("enc-admin").Returns(adminId);
        _ids.TryDecrypt("enc-tenant-b").Returns(tenantB);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(targetAdmin);
        _security
            .ExtractTokenData(targetAdmin)
            .Returns(
                new TokenGenerationModel(
                    Roles: ["CRM_REP"],
                    Permissions: ["crm.leads.view"],
                    TenantId: tenantA,
                    HierarchyPath: "",
                    RestrictedFields: new Dictionary<string, List<string>>(),
                    PermissionScopes: new Dictionary<string, string>(),
                    IsSystemProtectedAdmin: false
                )
            );
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([CrmWs]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([leadsItem]);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([tenantA]);

        var queryHandler = new GetAdminEffectiveLandingQueryHandler(
            _admins,
            _ids,
            _dataScope,
            _security,
            _menuItems,
            _roleMenuItems,
            _overrides,
            _workspaces,
            _features,
            _sovereignRepo,
            _localizer,
            CreateService(),
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles
        );

        // Authorized tenant scope -> returns diagnostic trace
        var okRes = await queryHandler.Handle(
            new GetAdminEffectiveLandingQuery("enc-admin"),
            CancellationToken.None
        );
        okRes.IsSuccess.Should().BeTrue();
        okRes.Value.Landing.Route.Should().Be("/crm/leads");
        okRes.Value.Landing.SourceReason.Should().Be("RoleEnforced");
        okRes
            .Value.RoleCandidates.Should()
            .ContainSingle(c => c.RoleCode == "CRM_REP" && c.Outcome == "Selected");

        // Out-of-scope tenantContextId override -> returns NotFound
        var outOfScopeRes = await queryHandler.Handle(
            new GetAdminEffectiveLandingQuery("enc-admin", "enc-tenant-b"),
            CancellationToken.None
        );
        outOfScopeRes.IsFailure.Should().BeTrue();
        outOfScopeRes.Error.Type.Should().Be(ErrorType.NotFound);
    }

    private GetAdminEffectiveLandingQueryHandler CreateEffectiveLandingHandler(
        ITenantHierarchyService? hierarchy = null,
        ITenantMembershipContextResolver? membershipResolver = null,
        ISubscriptionStatusProvider? subscriptionStatusProvider = null
    ) =>
        new(
            _admins,
            _ids,
            _dataScope,
            _security,
            _menuItems,
            _roleMenuItems,
            _overrides,
            _workspaces,
            _features,
            _sovereignRepo,
            _localizer,
            CreateService(),
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            hierarchy,
            membershipResolver,
            subscriptionStatusProvider
        );

    private static Admin CreateMultiTenantAdmin(
        Guid adminId,
        Guid? homeTenantId,
        Guid tenantA,
        Guid tenantB,
        bool isSuperAdmin = false
    )
    {
        var roleA = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantA,
            NameEn = "CRM Rep A",
            NameAr = "مندوب أ",
            Code = "CRM_REP_A",
            Priority = 10,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var roleB = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantB,
            NameEn = "Venue Ops B",
            NameAr = "عمليات ب",
            Code = "VENUE_OPS_B",
            Priority = 50,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };

        return new Admin
        {
            Id = adminId,
            TenantId = homeTenantId,
            IsSuperAdmin = isSuperAdmin,
            Username = "multi-tenant",
            Email = "multi@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleA.Id,
                    TenantId = tenantA,
                    IsActive = true,
                    Role = roleA,
                },
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = roleB.Id,
                    TenantId = tenantB,
                    IsActive = true,
                    Role = roleB,
                },
            ],
        };
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_OmitsTenantContextId_OnOutOfScopeHomeTenant_ReturnsNotFound()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = CreateMultiTenantAdmin(adminId, homeTenantId: tenantB, tenantA, tenantB);

        _ids.TryDecrypt("enc-multi").Returns(adminId);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([tenantA]);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-multi"),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_OmitsTenantContextId_OnPlatformHomedMultiTenantAdmin_ReturnsNotFound()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = CreateMultiTenantAdmin(adminId, homeTenantId: null, tenantA, tenantB);

        _ids.TryDecrypt("enc-multi").Returns(adminId);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([tenantA]);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-multi"),
            CancellationToken.None
        );

        res.IsFailure.Should().BeTrue();
        res.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_MultiTenantAdminWithInScopeTenantContextId_EvaluatesOnlyTargetTenant()
    {
        var adminId = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var admin = CreateMultiTenantAdmin(adminId, homeTenantId: tenantB, tenantA, tenantB);

        _ids.TryDecrypt("enc-multi").Returns(adminId);
        _ids.TryDecrypt("enc-tenant-a").Returns(tenantA);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns([tenantA]);
        _security
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["CRM_REP_A", "VENUE_OPS_B"],
                    ["crm.leads.view", "venue.bookings.view"],
                    tenantB,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _hierarchy
            .IsDescendantOrSameAsync(tenantB, tenantA, Arg.Any<CancellationToken>())
            .Returns(false);
        _membershipResolver
            .ResolveAsync(adminId, tenantA, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["CRM_REP_A"],
                    new HashSet<string>(["crm.leads.view"], StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>()
                )
            );
        _memberships
            .GetActiveForAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantMembership
                {
                    AdminId = adminId,
                    MemberTenantId = tenantA,
                    EffectiveRoleCode = "CRM_REP_A",
                    IsActive = true,
                },
            ]);
        _roles
            .GetByCodeForTenantOrSystemAsync("CRM_REP_A", tenantA, Arg.Any<CancellationToken>())
            .Returns(admin.AdminRoles.First(ar => ar.TenantId == tenantA).Role);

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([bookingsItem, leadsItem]);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-multi", "enc-tenant-a"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.ActiveContextKey.Should().Be(tenantA.ToString("D"));
        res.Value.IsMembershipContext.Should().BeTrue();
        res.Value.Landing.Route.Should().Be("/crm/leads");
        res.Value.RoleCandidates.Should().ContainSingle(c => c.RoleCode == "CRM_REP_A");
        res.Value.RoleCandidates.Should().NotContain(c => c.RoleCode == "VENUE_OPS_B");
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_MembershipMode_UsesTargetMembershipPermissions_NotHomePermissions()
    {
        var adminId = Guid.NewGuid();
        var homeTenant = Guid.NewGuid();
        var memberTenant = Guid.NewGuid();

        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = memberTenant,
            NameEn = "Member Venue",
            NameAr = "عضو ملاعب",
            Code = "MEMBER_VENUE",
            Priority = 5,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = homeTenant,
            Username = "member-admin",
            Email = "member@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = Guid.NewGuid(),
                    TenantId = homeTenant,
                    IsActive = true,
                    Role = new Role
                    {
                        Id = Guid.NewGuid(),
                        TenantId = homeTenant,
                        NameEn = "Home CRM",
                        NameAr = "منزل",
                        Code = "HOME_CRM",
                        Priority = 100,
                        DefaultLandingTarget = "menu:crm-leads",
                        IsLandingEnforced = true,
                        IsActive = true,
                    },
                },
            ],
        };

        _ids.TryDecrypt("enc-member").Returns(adminId);
        _ids.TryDecrypt("enc-member-tenant").Returns(memberTenant);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        // Home token has CRM ONLY; does NOT have venue.bookings.view!
        _security
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["HOME_CRM"],
                    ["crm.leads.view"],
                    homeTenant,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _hierarchy
            .IsDescendantOrSameAsync(homeTenant, memberTenant, Arg.Any<CancellationToken>())
            .Returns(false);
        _memberships
            .GetActiveForAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantMembership
                {
                    AdminId = adminId,
                    MemberTenantId = memberTenant,
                    EffectiveRoleCode = "MEMBER_VENUE",
                    IsActive = true,
                },
            ]);
        _roles
            .GetByCodeForTenantOrSystemAsync(
                "MEMBER_VENUE",
                memberTenant,
                Arg.Any<CancellationToken>()
            )
            .Returns(targetRole);
        // Target membership grants venue.bookings.view (NOT crm.leads.view)
        _membershipResolver
            .ResolveAsync(adminId, memberTenant, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["MEMBER_VENUE"],
                    new HashSet<string>(["venue.bookings.view"], StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>()
                )
            );

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([leadsItem, bookingsItem]);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-member", "enc-member-tenant"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.IsMembershipContext.Should().BeTrue();
        res.Value.Landing.Route.Should().Be("/venue/bookings");
        res.Value.Landing.SourceReason.Should().Be("RoleEnforced");
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_HomeSuperAdminInNonDescendantMembershipTenant_LosesSuperAdminImmunity()
    {
        var adminId = Guid.NewGuid();
        var homeTenant = Guid.NewGuid();
        var siblingTenant = Guid.NewGuid();

        var staffRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = siblingTenant,
            NameEn = "Staff",
            NameAr = "موظف",
            Code = "TENANT_STAFF",
            Priority = 10,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = homeTenant,
            IsSuperAdmin = true,
            Username = "tenant-sa",
            Email = "sa@scripe.test",
            AdminRoles = [],
        };

        _ids.TryDecrypt("enc-sa").Returns(adminId);
        _ids.TryDecrypt("enc-sibling").Returns(siblingTenant);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        _security
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["SUPER_ADMIN"],
                    ["crm.leads.view", "tenants.drill_down"],
                    homeTenant,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _hierarchy
            .IsDescendantOrSameAsync(homeTenant, siblingTenant, Arg.Any<CancellationToken>())
            .Returns(false);
        _memberships
            .GetActiveForAdminAsync(adminId, Arg.Any<CancellationToken>())
            .Returns([
                new TenantMembership
                {
                    AdminId = adminId,
                    MemberTenantId = siblingTenant,
                    EffectiveRoleCode = "TENANT_STAFF",
                    IsActive = true,
                },
            ]);
        _roles
            .GetByCodeForTenantOrSystemAsync(
                "TENANT_STAFF",
                siblingTenant,
                Arg.Any<CancellationToken>()
            )
            .Returns(staffRole);
        _membershipResolver
            .ResolveAsync(adminId, siblingTenant, Arg.Any<CancellationToken>())
            .Returns(
                new TenantMembershipSecurityContext(
                    ["TENANT_STAFF"],
                    new HashSet<string>(["venue.bookings.view"], StringComparer.OrdinalIgnoreCase),
                    new Dictionary<string, string>()
                )
            );

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([leadsItem, bookingsItem]);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-sa", "enc-sibling"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.IsMembershipContext.Should().BeTrue();
        res.Value.IsTenantSuperAdmin.Should().BeFalse();
        res.Value.IsPlatformSuperAdmin.Should().BeFalse();
        res.Value.Landing.Route.Should().Be("/venue/bookings");
        res.Value.Landing.SourceReason.Should().Be("RoleEnforced");
    }

    [Fact]
    public async Task GetAdminEffectiveLandingQueryHandler_MembershipMode_NullResolverResult_FailsClosed()
    {
        var adminId = Guid.NewGuid();
        var homeTenant = Guid.NewGuid();
        var otherTenant = Guid.NewGuid();
        var admin = new Admin
        {
            Id = adminId,
            TenantId = homeTenant,
            Username = "expired-member",
            Email = "expired@scripe.test",
            AdminRoles = [],
        };

        _ids.TryDecrypt("enc-exp").Returns(adminId);
        _ids.TryDecrypt("enc-other").Returns(otherTenant);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _dataScope
            .GetAccessibleTenantIdsAsync("admins.view", Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<Guid>?)null);
        _security
            .ExtractTokenData(admin)
            .Returns(
                new TokenGenerationModel(
                    ["HOME_CRM"],
                    ["crm.leads.view"],
                    homeTenant,
                    "",
                    new Dictionary<string, List<string>>(),
                    new Dictionary<string, string>(),
                    false
                )
            );
        _hierarchy
            .IsDescendantOrSameAsync(homeTenant, otherTenant, Arg.Any<CancellationToken>())
            .Returns(false);
        _membershipResolver
            .ResolveAsync(adminId, otherTenant, Arg.Any<CancellationToken>())
            .Returns((TenantMembershipSecurityContext?)null);

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([CrmWs]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([leadsItem]);
        _sovereignRepo
            .GetPreferenceReadOnlyAsync(adminId, Arg.Any<CancellationToken>())
            .Returns((AdminPreference?)null);

        var handler = CreateEffectiveLandingHandler(_hierarchy, _membershipResolver, _subStatus);
        var res = await handler.Handle(
            new GetAdminEffectiveLandingQuery("enc-exp", "enc-other"),
            CancellationToken.None
        );

        res.IsSuccess.Should().BeTrue();
        res.Value.IsMembershipContext.Should().BeFalse();
        res.Value.Landing.Route.Should().NotBe("/crm/leads");
    }

    [Fact]
    public async Task MenuAccessEvaluationService_UnrelatedSiblingInheritToChildrenRole_DoesNotLeakIntoTargetTenant()
    {
        var adminId = Guid.NewGuid();
        var siblingTenantA = Guid.NewGuid();
        var targetTenantB = Guid.NewGuid();

        var siblingInheritedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = siblingTenantA,
            NameEn = "Sibling Parent Role",
            NameAr = "دور شقيق",
            Code = "SIBLING_PARENT",
            Priority = 100,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var targetRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = targetTenantB,
            NameEn = "Target Venue Role",
            NameAr = "دور هدف",
            Code = "TARGET_VENUE",
            Priority = 5,
            DefaultLandingTarget = "menu:venue-bookings",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = targetTenantB,
            Username = "isolated-admin",
            Email = "iso@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = siblingInheritedRole.Id,
                    TenantId = siblingTenantA,
                    InheritToChildren = true,
                    IsActive = true,
                    Role = siblingInheritedRole,
                },
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = targetRole.Id,
                    TenantId = targetTenantB,
                    IsActive = true,
                    Role = targetRole,
                },
            ],
        };

        var currentUser = CreateCurrentUser(
            tenantId: targetTenantB,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.leads.view",
            "venue.bookings.view"
        );
        currentUser.Id.Returns(adminId);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _hierarchy
            .IsDescendantOrSameAsync(siblingTenantA, targetTenantB, Arg.Any<CancellationToken>())
            .Returns(false);

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([leadsItem, bookingsItem]);

        var service = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );

        var eval = await service.EvaluateForCurrentUserAsync(CancellationToken.None);

        eval.ScopedRoles.Should().ContainSingle(r => r.Code == "TARGET_VENUE");
        eval.ScopedRoles.Should().NotContain(r => r.Code == "SIBLING_PARENT");
    }

    [Fact]
    public async Task MenuAccessEvaluationService_VerifiedAncestorInheritToChildrenRole_InheritsIntoChildTenant()
    {
        var adminId = Guid.NewGuid();
        var parentTenant = Guid.NewGuid();
        var childTenant = Guid.NewGuid();

        var parentInheritedRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = parentTenant,
            NameEn = "Parent Org Role",
            NameAr = "دور الأب",
            Code = "PARENT_ORG",
            Priority = 10,
            DefaultLandingTarget = "menu:crm-leads",
            IsLandingEnforced = true,
            IsActive = true,
        };
        var admin = new Admin
        {
            Id = adminId,
            TenantId = parentTenant,
            Username = "child-drill-admin",
            Email = "child@scripe.test",
            AdminRoles =
            [
                new AdminRole
                {
                    Id = Guid.NewGuid(),
                    AdminId = adminId,
                    RoleId = parentInheritedRole.Id,
                    TenantId = parentTenant,
                    InheritToChildren = true,
                    IsActive = true,
                    Role = parentInheritedRole,
                },
            ],
        };

        var currentUser = CreateCurrentUser(
            tenantId: parentTenant,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.leads.view"
        );
        currentUser.Id.Returns(adminId);
        currentUser.ContextTenantId.Returns(childTenant);
        _admins.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);
        _hierarchy
            .IsDescendantOrSameAsync(parentTenant, childTenant, Arg.Any<CancellationToken>())
            .Returns(true);

        var leadsItem = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([CrmWs]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([leadsItem]);

        var service = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );

        var eval = await service.EvaluateForCurrentUserAsync(CancellationToken.None);

        eval.ScopedRoles.Should().ContainSingle(r => r.Code == "PARENT_ORG");
    }

    [Fact]
    public async Task GetAuthorizedNavigationQueryHandler_PlatformSuperAdminWithMcpClaim_ReturnsTier0ChangePasswordGate()
    {
        var currentUser = CreateCurrentUser(
            tenantId: null,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false
        );
        currentUser.GetClaim("mcp").Returns("true");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([AdminWs]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([]);

        var handler = new GetAuthorizedNavigationQueryHandler(
            _menuItems,
            _roleMenuItems,
            _overrides,
            _admins,
            _workspaces,
            currentUser,
            _features,
            _ids,
            _pins,
            _permissionCache,
            new MenuAccessEvaluator(),
            CreateService(),
            _sovereignRepo,
            _memberships,
            _roles,
            _hierarchy,
            _subStatus
        );

        var res = await handler.Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.Landing.Should().NotBeNull();
        res.Value.Landing!.TargetKind.Should().Be("gate");
        res.Value.Landing.Route.Should().Be("/change-password");
        res.Value.Landing.SourceReason.Should().Be("MustChangePassword");
    }

    [Fact]
    public async Task GetAuthorizedNavigationQueryHandler_PendingPaymentTenant_ReturnsTier0ActivateWorkspaceGate()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "venue.bookings.view"
        );
        var admin = new Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "tenant-owner",
            Email = "owner@scripe.test",
            MustChangePassword = false,
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _subStatus
            .GetTenantSubscriptionInfoAsync(tenantId, Arg.Any<CancellationToken>())
            .Returns(new TenantSubscriptionInfo("PendingPayment", "pro", null, null, 0));

        var bookingsItem = Leaf("venue-bookings", "/venue/bookings", VenueWs, "venue.bookings");
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([VenueWs]);
        _menuItems.GetAllActiveAsync(Arg.Any<CancellationToken>()).Returns([bookingsItem]);

        var handler = new GetAuthorizedNavigationQueryHandler(
            _menuItems,
            _roleMenuItems,
            _overrides,
            _admins,
            _workspaces,
            currentUser,
            _features,
            _ids,
            _pins,
            _permissionCache,
            new MenuAccessEvaluator(),
            CreateService(),
            _sovereignRepo,
            _memberships,
            _roles,
            _hierarchy,
            _subStatus
        );

        var res = await handler.Handle(new GetAuthorizedNavigationQuery(), CancellationToken.None);

        res.IsSuccess.Should().BeTrue();
        res.Value.Landing.Should().NotBeNull();
        res.Value.Landing!.TargetKind.Should().Be("gate");
        res.Value.Landing.Route.Should().Be("/activate-workspace");
        res.Value.Landing.SourceReason.Should().Be("PendingPayment");
    }

    // ═════════════════════════════════════════════════════════════════════════
    //  Authorization-aware ComputeEffectiveHomeRoute, Stubs, Catalog, Seeder
    // ═════════════════════════════════════════════════════════════════════════

    private static global::Identity.Domain.Entities.MenuItem OrderedLeaf(
        string slug,
        string href,
        global::Identity.Domain.Entities.Workspace ws,
        string? resource = null,
        int order = 1
    )
    {
        var item = Leaf(slug, href, ws, resource);
        item.Order = order;
        return item;
    }

    [Fact]
    public async Task ComputeEffectiveHomeRoute_UnauthorizedHomeRoute_FallsBackToCanonicalTreeSortOrderLeafNotArrivalOrder()
    {
        var tenantId = Guid.NewGuid();
        var crmWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "إدارة العملاء",
            Type = global::Identity.Domain.Entities.WorkspaceType.Module,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/crm",
            SortOrder = 20,
            IsEnabled = true,
        };

        // Group A (SortOrder 10) -> Child Leads (SortOrder 20, /crm/leads)
        // Group B (SortOrder 50) -> Child Reports (SortOrder 1, /crm/reports)
        // Arrival order intentionally puts /crm/reports FIRST to catch flat-order bugs.
        var groupA = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-sales-group",
            NameEn = "Sales",
            NameAr = "المبيعات",
            Href = null,
            Order = 10,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };
        var groupB = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-analytics-group",
            NameEn = "Reports",
            NameAr = "التقارير",
            Href = null,
            Order = 50,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };
        var leadsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء المحتملون",
            Href = "/crm/leads",
            Resource = "crm.leads",
            Order = 20,
            WorkspaceId = crmWs.Id,
            ParentMenuItemId = groupA.Id,
            ParentMenuItem = groupA,
            IsActive = true,
        };
        var reportsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-reports",
            NameEn = "Forecast",
            NameAr = "التوقعات",
            Href = "/crm/reports",
            Resource = "crm.reports",
            Order = 1,
            WorkspaceId = crmWs.Id,
            ParentMenuItemId = groupB.Id,
            ParentMenuItem = groupB,
            IsActive = true,
        };
        var overviewDenied = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-overview",
            NameEn = "CRM Overview",
            NameAr = "نظرة عامة",
            Href = "/crm",
            Resource = "crm.overview",
            Order = 0,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.leads.view",
            "crm.reports.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "crm-rep",
            Email = "crmrep@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([reportsLeaf, overviewDenied, leadsLeaf, groupB, groupA]);

        var evalService = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );
        var eval = await evalService.EvaluateForCurrentUserAsync(CancellationToken.None);

        var crmEval = eval.Workspaces.Single(w => w.Workspace.Key == "crm");
        var effectiveHome = AdminLandingResolutionService.ComputeEffectiveHomeRoute(
            crmEval,
            hasTenantContext: true
        );

        effectiveHome.Should().Be("/crm/leads");
        eval.WorkspaceRouteMap["crm"].First().Should().Be("/crm/leads");
        eval.WorkspaceRouteMap["crm"].Should().NotContain("/crm");
    }

    [Fact]
    public async Task ComputeEffectiveHomeRoute_HiddenOverviewOverride_FallsBackToFirstVisibleLeaf()
    {
        var tenantId = Guid.NewGuid();
        var crmWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "إدارة العملاء",
            Type = global::Identity.Domain.Entities.WorkspaceType.Module,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/crm",
            SortOrder = 20,
            IsEnabled = true,
        };
        var overviewItem = OrderedLeaf("crm-overview", "/crm", crmWs, "crm.overview", order: 1);
        var dealsItem = OrderedLeaf("crm-deals", "/crm/deals", crmWs, "crm.deals", order: 2);
        var hideOverview = new global::Identity.Domain.Entities.TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = overviewItem.Id,
            TenantId = tenantId,
            Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
            IsHidden = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.overview.view",
            "crm.deals.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "crm-admin",
            Email = "crmadmin@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([overviewItem, dealsItem]);
        _overrides
            .GetResolvedOverridesAsync(
                currentUser.Id!.Value,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([hideOverview]);

        var evalService = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );
        var eval = await evalService.EvaluateForCurrentUserAsync(CancellationToken.None);

        // Deferred TenantMenuOverride rows are ignored by runtime evaluation (VETO-825-04).
        await _overrides
            .DidNotReceive()
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );
        var crmRuntimeEval = eval.Workspaces.Single(w => w.Workspace.Key == "crm");
        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(crmRuntimeEval, hasTenantContext: true)
            .Should()
            .Be("/crm");

        // Pure MenuAccessEvaluator seam still honors directly supplied overrides.
        var directEval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: currentUser.Id!.Value,
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: false,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [crmWs],
                ActiveMenuItems: [overviewItem, dealsItem],
                AdminPermissions: new HashSet<string>(
                    ["crm.overview.view", "crm.deals.view"],
                    StringComparer.OrdinalIgnoreCase
                ),
                PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: new Dictionary<
                    Guid,
                    global::Identity.Domain.Entities.TenantMenuOverride
                >
                {
                    [overviewItem.Id] = hideOverview,
                },
                FeatureChecker: _features
            ),
            CancellationToken.None
        );

        var crmEval = directEval.Workspaces.Single(w => w.Workspace.Key == "crm");
        var effectiveHome = AdminLandingResolutionService.ComputeEffectiveHomeRoute(
            crmEval,
            hasTenantContext: true
        );

        effectiveHome.Should().Be("/crm/deals");
    }

    [Fact]
    public void ComputeEffectiveHomeRoute_ZeroAuthorizedLeavesOrLockedWorkspace_ReturnsNull()
    {
        var tenantId = Guid.NewGuid();
        var lockedWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "إدارة العملاء",
            Type = global::Identity.Domain.Entities.WorkspaceType.Module,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/crm",
            FeatureFlag = "CRM.Enabled",
            SortOrder = 20,
            IsEnabled = true,
        };
        var emptyGroupWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "ops",
            NameEn = "Ops",
            NameAr = "العمليات",
            Type = global::Identity.Domain.Entities.WorkspaceType.Module,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/ops",
            SortOrder = 30,
            IsEnabled = true,
        };
        var overviewCrm = Leaf("crm-overview", "/crm", lockedWs, "crm.overview");
        var groupOnlyOps = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "ops-group",
            NameEn = "Group Only",
            NameAr = "مجموعة",
            Href = null,
            Order = 1,
            WorkspaceId = emptyGroupWs.Id,
            IsActive = true,
        };

        var eval = BuildEvaluation(
            [lockedWs, emptyGroupWs],
            [overviewCrm, groupOnlyOps],
            [],
            unlockedFlags: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            effectiveTenantId: tenantId,
            claimTenantId: tenantId,
            permissions: ["crm.overview.view"]
        );

        var lockedEval = eval.Workspaces.Single(w => w.Workspace.Key == "crm");
        var emptyEval = eval.Workspaces.Single(w => w.Workspace.Key == "ops");

        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(lockedEval, hasTenantContext: true)
            .Should()
            .BeNull();
        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(emptyEval, hasTenantContext: true)
            .Should()
            .BeNull();
    }

    [Fact]
    public void ComputeEffectiveHomeRoute_PlatformContext_PrefersAuthorizedPlatformHomeRouteOrFallsBackToTreeLeaf()
    {
        var pluginsWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "plugins",
            NameEn = "Plugins",
            NameAr = "الإضافات",
            Type = global::Identity.Domain.Entities.WorkspaceType.Admin,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/plugins/catalog",
            PlatformHomeRoute = "/plugins/definitions",
            SortOrder = 40,
            IsEnabled = true,
        };

        var definitionsItem = OrderedLeaf(
            "plugins-defs",
            "/plugins/definitions",
            pluginsWs,
            "plugins.defs",
            order: 2
        );
        var auditItem = OrderedLeaf(
            "plugins-audit",
            "/plugins/audit",
            pluginsWs,
            "plugins.audit",
            order: 1
        );

        var authorizedEval = BuildEvaluation(
            [pluginsWs],
            [auditItem, definitionsItem],
            [],
            effectiveTenantId: null,
            claimTenantId: null,
            permissions: ["plugins.defs.view", "plugins.audit.view"]
        );

        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(authorizedEval.Workspaces.Single(), hasTenantContext: false)
            .Should()
            .Be("/plugins/definitions");

        var restrictedEval = BuildEvaluation(
            [pluginsWs],
            [auditItem, definitionsItem],
            [],
            effectiveTenantId: null,
            claimTenantId: null,
            permissions: ["plugins.audit.view"]
        );

        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(restrictedEval.Workspaces.Single(), hasTenantContext: false)
            .Should()
            .Be("/plugins/audit");
    }

    [Fact]
    public async Task GetAuthorizedWorkspacesQueryHandler_EmitsAuthorizationAwareEffectiveHomeRouteOnEveryStub()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.leads.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "crm-rep",
            Email = "rep@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var crmOverview = OrderedLeaf("crm-overview", "/crm", CrmWs, "crm.overview", order: 0);
        var crmLeads = OrderedLeaf("crm-leads", "/crm/leads", CrmWs, "crm.leads", order: 1);
        var crmLeadsCreate = OrderedLeaf(
            "crm-leads-new",
            "/crm/leads/new",
            CrmWs,
            "crm.leads",
            order: 2
        );

        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([AdminWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([crmOverview, crmLeads, crmLeadsCreate]);

        var handler = new GetAuthorizedWorkspacesQueryHandler(
            _workspaces,
            _menuItems,
            currentUser,
            _features,
            _ids,
            _pins,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );

        var result = await handler.Handle(
            new GetAuthorizedWorkspacesQuery(),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        var crmStub = result.Value.Single(w => w.WorkspaceKey == "crm");
        crmStub.HomeRoute.Should().Be("/crm");
        crmStub.EffectiveHomeRoute.Should().Be("/crm/leads");
    }

    [Fact]
    public async Task GetLandingTargetsQueryHandler_TenantBoundCallerAskingForPlatformRole_FailsClosedEmpty()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false,
            "dashboard.view",
            "tenants.view"
        );
        var evalService = NSubstitute.Substitute.For<IMenuAccessEvaluationService>();
        var handler = new GetLandingTargetsQueryHandler(evalService, currentUser);

        var result = await handler.Handle(
            new GetLandingTargetsQuery("platform_role"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScopeMode.Should().Be("platform_role");
        result.Value.ContextKey.Should().Be(tenantId.ToString("D"));
        result.Value.OverviewAuthorized.Should().BeFalse();
        result.Value.Workspaces.Should().BeEmpty();
        result.Value.Items.Should().BeEmpty();
        await evalService.DidNotReceive().EvaluateForCurrentUserAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetLandingTargetsQueryHandler_TenantRole_FiltersPlatformOnlyAndBuildsOverrideBreadcrumbsInTreeOrder()
    {
        var tenantId = Guid.NewGuid();
        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "dashboard.view",
            "customer-accounts.view",
            "tenants.view",
            "crm.leads.view",
            "crm.reports.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "tenant-admin",
            Email = "tadmin@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        var platformOnlyWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "platform-ops",
            NameEn = "Platform Ops",
            NameAr = "عمليات المنصة",
            Type = global::Identity.Domain.Entities.WorkspaceType.Admin,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.PlatformOnly,
            HomeRoute = "/platform/health",
            SortOrder = 5,
            IsEnabled = true,
        };

        var platformHealth = OrderedLeaf(
            "platform-health",
            "/platform/health",
            platformOnlyWs,
            "tenants"
        );
        var overviewItem = OrderedLeaf("overview", "/overview", AdminWs, "dashboard", order: 0);
        var usersItem = OrderedLeaf(
            "admin-users",
            "/customer-accounts",
            AdminWs,
            "customer-accounts",
            order: 2
        );
        var tenantsPlatformItem = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "admin-tenants",
            NameEn = "Tenants",
            NameAr = "المستأجرون",
            Href = "/tenants",
            Resource = "tenants",
            RequiresPlatformContext = true,
            Order = 1,
            WorkspaceId = AdminWs.Id,
            IsActive = true,
        };

        var salesGroup = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-sales-group",
            NameEn = "Sales Group",
            NameAr = "مجموعة المبيعات",
            Href = null,
            Order = 10,
            WorkspaceId = CrmWs.Id,
            IsActive = true,
        };
        var analyticsGroup = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-analytics-group",
            NameEn = "Analytics Group",
            NameAr = "التحليلات",
            Href = null,
            Order = 50,
            WorkspaceId = CrmWs.Id,
            IsActive = true,
        };
        var leadsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            Resource = "crm.leads",
            Order = 20,
            WorkspaceId = CrmWs.Id,
            ParentMenuItemId = salesGroup.Id,
            ParentMenuItem = salesGroup,
            IsActive = true,
        };
        var leadDetailDynamic = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-lead-detail",
            NameEn = "Lead Detail",
            NameAr = "تفاصيل العميل",
            Href = "/crm/leads/[id]",
            Resource = "crm.leads",
            Order = 21,
            WorkspaceId = CrmWs.Id,
            ParentMenuItemId = salesGroup.Id,
            ParentMenuItem = salesGroup,
            IsActive = true,
        };
        var reportsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-reports",
            NameEn = "Reports",
            NameAr = "التقارير",
            Href = "/crm/reports",
            Resource = "crm.reports",
            Order = 1,
            WorkspaceId = CrmWs.Id,
            ParentMenuItemId = analyticsGroup.Id,
            ParentMenuItem = analyticsGroup,
            IsActive = true,
        };

        var groupRenameOverride = new global::Identity.Domain.Entities.TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = salesGroup.Id,
            TenantId = tenantId,
            Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
            NameEnOverride = "Revenue Pipeline",
            NameArOverride = "خط الإيرادات",
        };
        var leadRenameOverride = new global::Identity.Domain.Entities.TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = leadsLeaf.Id,
            TenantId = tenantId,
            Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
            NameEnOverride = "Prospects",
            NameArOverride = "الفرص",
        };

        _overrides
            .GetResolvedOverridesAsync(
                currentUser.Id!.Value,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([groupRenameOverride, leadRenameOverride]);

        _workspaces
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([platformOnlyWs, AdminWs, CrmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([
                platformHealth,
                overviewItem,
                usersItem,
                tenantsPlatformItem,
                reportsLeaf,
                leadDetailDynamic,
                leadsLeaf,
                analyticsGroup,
                salesGroup,
            ]);

        var evalService = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );
        var handler = new GetLandingTargetsQueryHandler(evalService, currentUser);

        var result = await handler.Handle(
            new GetLandingTargetsQuery("tenant_role"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.ScopeMode.Should().Be("tenant_role");
        result.Value.OverviewAuthorized.Should().BeTrue();
        result.Value.Workspaces.Select(w => w.WorkspaceKey).Should().NotContain("platform-ops");
        result
            .Value.Workspaces.Single(w => w.WorkspaceKey == "crm")
            .EffectiveHomeRoute.Should()
            .Be("/crm/leads");

        var routes = result.Value.Items.Select(i => i.Route).ToList();
        routes.Should().Contain("/overview");
        routes.Should().NotContain("/tenants");
        routes.Should().NotContain("/platform/health");
        routes.Should().NotContain("/crm/leads/[id]");
        routes
            .Should()
            .ContainInOrder("/overview", "/customer-accounts", "/crm/leads", "/crm/reports");

        var overviewTarget = result.Value.Items.Single(i => i.Route == "/overview");
        overviewTarget.Slug.Should().Be("overview");
        overviewTarget.WorkspaceKey.Should().Be("admin");

        // Deferred TenantMenuOverride rows are ignored on live read (VETO-825-04);
        // canonical provider labels and breadcrumbs are returned with zero override repo calls.
        await _overrides
            .DidNotReceive()
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );

        var leadsTarget = result.Value.Items.Single(i => i.Route == "/crm/leads");
        leadsTarget.NameEn.Should().Be("Leads");
        leadsTarget.NameAr.Should().Be("العملاء");
        leadsTarget.BreadcrumbEn.Should().BeEquivalentTo(["Sales Group"]);
        leadsTarget.BreadcrumbAr.Should().BeEquivalentTo(["مجموعة المبيعات"]);
    }

    [Fact]
    public async Task GetLandingTargetsQueryHandler_InvalidScopeMode_ReturnsValidationError()
    {
        var currentUser = CreateCurrentUser(null, isSuperAdmin: true);
        var evalService = NSubstitute.Substitute.For<IMenuAccessEvaluationService>();
        var handler = new GetLandingTargetsQueryHandler(evalService, currentUser);

        var result = await handler.Handle(
            new GetLandingTargetsQuery("invalid_scope"),
            CancellationToken.None
        );

        result.IsFailure.Should().BeTrue();
        result
            .Error.Code.Should()
            .Be(global::Core.Application.Localization.ErrorCodes.InvalidLandingTarget);
    }

    [Fact]
    public void WorkspaceSeeder_ResolveCanonicalDefinitions_SelectsDeterministicPrimaryOwnerRegardlessOfRegistrationOrder()
    {
        var providers = new global::Core.Application.Abstractions.Seeding.IModuleMenuProvider[]
        {
            new StubWorkspaceMenuProvider(
                "CatalogPricing",
                new global::Core.Application.Abstractions.Seeding.WorkspaceDefinition(
                    Key: "venue",
                    NameEn: "Venue",
                    NameAr: "المنشآت",
                    SortOrder: 25,
                    Type: global::Core.Application.Abstractions.Seeding.WorkspaceType.Module,
                    FeatureFlag: "CatalogPricing.Enabled",
                    HomeRoute: "/venue"
                )
            ),
            new StubWorkspaceMenuProvider(
                "Finance",
                new global::Core.Application.Abstractions.Seeding.WorkspaceDefinition(
                    Key: "venue",
                    NameEn: "Venue",
                    NameAr: "المنشآت",
                    SortOrder: 25,
                    Type: global::Core.Application.Abstractions.Seeding.WorkspaceType.Module,
                    FeatureFlag: "Finance.Enabled",
                    HomeRoute: "/venue"
                )
            ),
            new StubWorkspaceMenuProvider(
                "Venue",
                new global::Core.Application.Abstractions.Seeding.WorkspaceDefinition(
                    Key: "venue",
                    NameEn: "Venue",
                    NameAr: "الملاعب والمرافق",
                    SortOrder: 25,
                    Type: global::Core.Application.Abstractions.Seeding.WorkspaceType.Module,
                    FeatureFlag: "Venue.Enabled",
                    HomeRoute: "/venue"
                )
            ),
            new StubWorkspaceMenuProvider(
                "WorkManagement",
                new global::Core.Application.Abstractions.Seeding.WorkspaceDefinition(
                    Key: "hrms",
                    NameEn: "HRMS",
                    NameAr: "الموارد البشرية",
                    SortOrder: 20,
                    Type: global::Core.Application.Abstractions.Seeding.WorkspaceType.Module,
                    FeatureFlag: "Hrms.Enabled",
                    HomeRoute: null
                )
            ),
            new StubWorkspaceMenuProvider(
                "Hrms",
                new global::Core.Application.Abstractions.Seeding.WorkspaceDefinition(
                    Key: "hrms",
                    NameEn: "HRMS",
                    NameAr: "الموارد البشرية",
                    SortOrder: 20,
                    Type: global::Core.Application.Abstractions.Seeding.WorkspaceType.Module,
                    FeatureFlag: "Hrms.Enabled",
                    HomeRoute: null
                )
            ),
        };

        var forward =
            global::Identity.Infrastructure.Persistence.Seeding.WorkspaceSeeder.ResolveCanonicalDefinitions(
                providers
            );
        var reversed =
            global::Identity.Infrastructure.Persistence.Seeding.WorkspaceSeeder.ResolveCanonicalDefinitions(
                providers.Reverse()
            );

        forward.Select(w => w.Key).Should().BeEquivalentTo(["hrms", "venue"]);
        reversed.Should().BeEquivalentTo(forward);

        var venue = forward.Single(w => w.Key == "venue");
        venue.FeatureFlag.Should().Be("Venue.Enabled");
        venue.NameAr.Should().Be("الملاعب والمرافق");

        var hrms = forward.Single(w => w.Key == "hrms");
        hrms.HomeRoute.Should().BeNull();
    }

    [Fact]
    public async Task ComputeEffectiveHomeRoute_WithTenantMenuOrderAndParentOverrides_FollowsOverriddenSidebarTreeOrder()
    {
        var tenantId = Guid.NewGuid();
        var crmWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "crm",
            NameEn = "CRM",
            NameAr = "إدارة العملاء",
            Type = global::Identity.Domain.Entities.WorkspaceType.Module,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.Both,
            HomeRoute = "/crm",
            SortOrder = 20,
            IsEnabled = true,
        };

        var salesGroup = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-sales-group",
            NameEn = "Sales",
            NameAr = "المبيعات",
            Href = null,
            Order = 10,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };
        var opsGroup = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-ops-group",
            NameEn = "Operations",
            NameAr = "العمليات",
            Href = null,
            Order = 50,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };
        var leadsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-leads",
            NameEn = "Leads",
            NameAr = "العملاء",
            Href = "/crm/leads",
            Resource = "crm.leads",
            Order = 5,
            WorkspaceId = crmWs.Id,
            ParentMenuItemId = salesGroup.Id,
            ParentMenuItem = salesGroup,
            IsActive = true,
        };
        var dealsLeaf = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-deals",
            NameEn = "Deals",
            NameAr = "الصفقات",
            Href = "/crm/deals",
            Resource = "crm.deals",
            Order = 20,
            WorkspaceId = crmWs.Id,
            ParentMenuItemId = opsGroup.Id,
            ParentMenuItem = opsGroup,
            IsActive = true,
        };
        var placeholderHashItem = new global::Identity.Domain.Entities.MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = "crm-placeholder-hash",
            NameEn = "Placeholder",
            NameAr = "عنصر نائب",
            Href = " # ",
            Resource = "crm.leads",
            Order = 0,
            WorkspaceId = crmWs.Id,
            IsActive = true,
        };

        var currentUser = CreateCurrentUser(
            tenantId: tenantId,
            isSuperAdmin: false,
            isSystemProtectedAdmin: false,
            "crm.leads.view",
            "crm.deals.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = tenantId,
            Username = "crm-manager",
            Email = "crmmgr@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _workspaces.GetAllEnabledAsync(Arg.Any<CancellationToken>()).Returns([crmWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([leadsLeaf, dealsLeaf, placeholderHashItem, salesGroup, opsGroup]);

        // Promote opsGroup above salesGroup AND reparent leadsLeaf under opsGroup after dealsLeaf.
        _overrides
            .GetResolvedOverridesAsync(
                currentUser.Id!.Value,
                tenantId,
                Arg.Any<CancellationToken>()
            )
            .Returns([
                new global::Identity.Domain.Entities.TenantMenuOverride
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = opsGroup.Id,
                    TenantId = tenantId,
                    Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
                    OrderOverride = 1,
                },
                new global::Identity.Domain.Entities.TenantMenuOverride
                {
                    Id = Guid.NewGuid(),
                    MenuItemId = leadsLeaf.Id,
                    TenantId = tenantId,
                    Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
                    ParentMenuItemIdOverride = opsGroup.Id,
                    OrderOverride = 99,
                },
            ]);

        var evalService = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );
        var eval = await evalService.EvaluateForCurrentUserAsync(CancellationToken.None);

        // Deferred TenantMenuOverride rows are ignored on live read (VETO-825-04);
        // runtime evaluation and catalog follow canonical tree order (salesGroup=10, opsGroup=50).
        await _overrides
            .DidNotReceive()
            .GetResolvedOverridesAsync(
                Arg.Any<Guid?>(),
                Arg.Any<Guid?>(),
                Arg.Any<CancellationToken>()
            );

        var crmRuntimeEval = eval.Workspaces.Single(w => w.Workspace.Key == "crm");
        crmRuntimeEval.AccessibleVisibleItemCount.Should().Be(2);
        eval.WorkspaceRouteMap["crm"].Should().NotContain("#");
        eval.WorkspaceRouteMap["crm"].Should().ContainInOrder("/crm/leads", "/crm/deals");
        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(
                crmRuntimeEval,
                hasTenantContext: true,
                overrides: eval.OverridesByMenuItemId
            )
            .Should()
            .Be("/crm/leads");

        var catalogHandler = new GetLandingTargetsQueryHandler(evalService, currentUser);
        var catalog = await catalogHandler.Handle(
            new GetLandingTargetsQuery("tenant_role"),
            CancellationToken.None
        );
        catalog.IsSuccess.Should().BeTrue();
        catalog
            .Value.Workspaces.Single(w => w.WorkspaceKey == "crm")
            .EffectiveHomeRoute.Should()
            .Be("/crm/leads");
        catalog
            .Value.Items.Select(i => i.Route)
            .Should()
            .ContainInOrder("/crm/leads", "/crm/deals");

        // Pure MenuAccessEvaluator seam still follows directly supplied order/parent overrides.
        var directOverrides = new Dictionary<
            Guid,
            global::Identity.Domain.Entities.TenantMenuOverride
        >
        {
            [opsGroup.Id] = new global::Identity.Domain.Entities.TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                MenuItemId = opsGroup.Id,
                TenantId = tenantId,
                Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
                OrderOverride = 1,
            },
            [leadsLeaf.Id] = new global::Identity.Domain.Entities.TenantMenuOverride
            {
                Id = Guid.NewGuid(),
                MenuItemId = leadsLeaf.Id,
                TenantId = tenantId,
                Scope = global::Identity.Domain.Entities.MenuOverrideScope.Tenant,
                ParentMenuItemIdOverride = opsGroup.Id,
                OrderOverride = 99,
            },
        };
        var directEval = await new MenuAccessEvaluator().EvaluateAsync(
            new MenuAccessEvaluationContext(
                AdminId: currentUser.Id!.Value,
                EffectiveTenantId: tenantId,
                ClaimTenantId: tenantId,
                IsSuperAdmin: false,
                IsSystemProtectedAdmin: false,
                EnabledWorkspaces: [crmWs],
                ActiveMenuItems: [leadsLeaf, dealsLeaf, placeholderHashItem, salesGroup, opsGroup],
                AdminPermissions: new HashSet<string>(
                    ["crm.leads.view", "crm.deals.view"],
                    StringComparer.OrdinalIgnoreCase
                ),
                PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                ExplicitlyHiddenByRole: new HashSet<Guid>(),
                OverridesByMenuItemId: directOverrides,
                FeatureChecker: _features
            ),
            CancellationToken.None
        );
        var crmEval = directEval.Workspaces.Single(w => w.Workspace.Key == "crm");
        crmEval.AccessibleVisibleItemCount.Should().Be(2);
        directEval.WorkspaceRouteMap["crm"].Should().NotContain("#");
        directEval.WorkspaceRouteMap["crm"].Should().ContainInOrder("/crm/deals", "/crm/leads");
        AdminLandingResolutionService
            .ComputeEffectiveHomeRoute(
                crmEval,
                hasTenantContext: true,
                overrides: directEval.OverridesByMenuItemId
            )
            .Should()
            .Be("/crm/deals");
    }

    [Fact]
    public async Task GetLandingTargetsQueryHandler_WorkspaceExcludedFromRail_IsExcludedAcrossAllScopeModes()
    {
        var currentUser = CreateCurrentUser(
            tenantId: null,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false,
            "dashboard.view",
            "customer-accounts.view"
        );
        var admin = new global::Identity.Domain.Entities.Admin
        {
            Id = currentUser.Id!.Value,
            TenantId = null,
            Username = "platform-admin",
            Email = "padmin@scripe.test",
            AdminRoles = [],
        };
        _admins.GetWithRolesAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);

        // TenantOnly Admin workspace has ContextScope = TenantOnly -> excluded from rail in platform context (!IsIncludedInRail)
        // Even though in tenant_role mode ContextScope != PlatformOnly, IsIncludedInRail guard must block it cleanly.
        var tenantOnlyAdminWs = new global::Identity.Domain.Entities.Workspace
        {
            Id = Guid.NewGuid(),
            Key = "tenant-only-admin",
            NameEn = "Tenant Admin Only",
            NameAr = "إدارة المستأجر فقط",
            Type = global::Identity.Domain.Entities.WorkspaceType.Admin,
            ContextScope = global::Identity.Domain.Entities.WorkspaceContextScope.TenantOnly,
            HomeRoute = "/tenant-settings",
            SortOrder = 15,
            IsEnabled = true,
        };
        var overviewItem = OrderedLeaf("overview", "/overview", AdminWs, "dashboard", order: 0);
        var usersItem = OrderedLeaf(
            "admin-users",
            "/customer-accounts",
            AdminWs,
            "customer-accounts",
            order: 1
        );
        var tenantOnlyItem = OrderedLeaf(
            "tenant-settings",
            "/tenant-settings",
            tenantOnlyAdminWs,
            "customer-accounts",
            order: 1
        );

        _workspaces
            .GetAllEnabledAsync(Arg.Any<CancellationToken>())
            .Returns([AdminWs, tenantOnlyAdminWs]);
        _menuItems
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns([overviewItem, usersItem, tenantOnlyItem]);

        var evalService = new MenuAccessEvaluationService(
            currentUser,
            _menuItems,
            _workspaces,
            _features,
            _roleMenuItems,
            _overrides,
            _admins,
            _permissionCache,
            new MenuAccessEvaluator(),
            _memberships,
            _roles,
            _hierarchy
        );
        var handler = new GetLandingTargetsQueryHandler(evalService, currentUser);

        foreach (var scopeMode in new[] { "current_context", "platform_role", "tenant_role" })
        {
            var result = await handler.Handle(
                new GetLandingTargetsQuery(scopeMode),
                CancellationToken.None
            );
            result.IsSuccess.Should().BeTrue();
            result
                .Value.Workspaces.Select(w => w.WorkspaceKey)
                .Should()
                .NotContain("tenant-only-admin");
            result.Value.Items.Select(i => i.Route).Should().NotContain("/tenant-settings");
        }
    }

    private sealed class StubWorkspaceMenuProvider(
        string moduleName,
        global::Core.Application.Abstractions.Seeding.WorkspaceDefinition workspace
    ) : global::Core.Application.Abstractions.Seeding.IModuleMenuProvider
    {
        public string ModuleName => moduleName;

        public global::Core.Application.Abstractions.Seeding.WorkspaceDefinition Workspace =>
            workspace;

        public IReadOnlyList<global::Core.Application.Abstractions.Seeding.MenuItemDefinition> GetMenuItems() =>
            [];
    }
}
