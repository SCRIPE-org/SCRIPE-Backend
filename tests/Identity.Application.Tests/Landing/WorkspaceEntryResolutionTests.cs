using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Identity.Application.Queries.Menu;
using Identity.Application.Services;
using Identity.Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Identity.Application.Tests.Landing;

/// <summary>
/// Comprehensive verification of 6-tier per-workspace entry start-page resolution:
/// RoleEnforced -> PersonalOverride -> RoleDefault -> WorkspaceHome -> FirstAuthorizedLeaf -> HubFallback,
/// 4-key tie-breaking, Super Admin immunity, cross-workspace suspension & auto-recovery, and post-login delegation.
/// </summary>
public sealed class WorkspaceEntryResolutionTests
{
    private static readonly Workspace CrmWs = new()
    {
        Id = Guid.NewGuid(),
        Key = "crm",
        NameEn = "CRM",
        NameAr = "إدارة العملاء",
        Type = WorkspaceType.Module,
        ContextScope = WorkspaceContextScope.TenantOnly,
        SortOrder = 2,
        HomeRoute = "/crm",
        PlatformHomeRoute = "/crm",
        FeatureFlag = "CRM.Enabled",
        IsEnabled = true,
    };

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
        PlatformHomeRoute = "/platform/overview",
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
        SortOrder = 3,
        HomeRoute = "/venue",
        FeatureFlag = "Venue.Enabled",
        IsEnabled = true,
    };

    [Fact]
    public void SixTierPrecedence_FollowsStrictHierarchy_AndIncludesLocalizedLabelsAndOverrides()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var crmHome = Leaf("crm-overview", "/crm", CrmWs, "crm.overview", order: 1);
        var leads = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads", order: 2);
        var deals = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals", order: 3);
        var pipelines = Leaf("crm-pipelines", "/crm/pipelines", CrmWs, "crm.pipelines", order: 4);

        var roleEnforced = CreateRole("SALES_LOCKED", "Sales Locked", priority: 5, tenantId);
        var roleDefault = CreateRole("SALES_DEFAULT", "Sales Default", priority: 20, tenantId);

        var enforcedPolicy = RoleWorkspaceEntryPolicy.Create(
            roleEnforced.Id,
            CrmWs.Id,
            deals.Id,
            isEnforced: true
        );
        var defaultPolicy = RoleWorkspaceEntryPolicy.Create(
            roleDefault.Id,
            CrmWs.Id,
            pipelines.Id,
            isEnforced: false
        );
        var personalPref = AdminWorkspaceEntryPreference.Create(
            adminId,
            tenantId.ToString("D"),
            CrmWs.Id,
            leads.Id
        );

        var nameOv = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = leads.Id,
            TenantId = tenantId,
            Scope = MenuOverrideScope.Tenant,
            NameEnOverride = "VIP Leads",
            NameArOverride = "عملاء كبار",
        };

        // Tier 1 beats Tier 2, Tier 3, Tier 4
        var t1Eval = BuildEval(
            [CrmWs],
            [crmHome, leads, deals, pipelines],
            [roleEnforced, roleDefault],
            adminId,
            tenantId,
            permissions:
            [
                "crm.overview.view",
                "crm.leads.view",
                "crm.deals.view",
                "crm.pipelines.view",
            ],
            rolePolicies: [enforcedPolicy, defaultPolicy],
            adminPrefs: [personalPref],
            overrides: [nameOv]
        );
        var crmEval1 = t1Eval.Workspaces.Single();
        var r1 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            crmEval1,
            t1Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r1.EffectiveHomeRoute.Should().Be("/crm/deals");
        r1.EffectiveHomeSource.Should().Be("RoleEnforced");
        r1.EffectiveHomeMenuSlug.Should().Be("crm-deals");
        r1.IsEnforced.Should().BeTrue();
        r1.EnforcingRoleName.Should().Be("Sales Locked");

        // Tier 2 beats Tier 3 & Tier 4 when no Tier 1 enforced policy exists
        var t2Eval = t1Eval with
        {
            RoleWorkspaceEntryPolicies = [defaultPolicy],
        };
        var r2 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            crmEval1,
            t2Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r2.EffectiveHomeRoute.Should().Be("/crm/leads");
        r2.EffectiveHomeSource.Should().Be("PersonalOverride");
        r2.EffectiveHomeMenuSlug.Should().Be("crm-leads");
        r2.EffectiveHomeLabelEn.Should().Be("VIP Leads");
        r2.EffectiveHomeLabelAr.Should().Be("عملاء كبار");
        r2.IsEnforced.Should().BeFalse();

        // Tier 3 beats Tier 4 when no Tier 2 personal preference matches current context
        var otherTenantPref = AdminWorkspaceEntryPreference.Create(
            adminId,
            Guid.NewGuid().ToString("D"),
            CrmWs.Id,
            leads.Id
        );
        var t3Eval = t2Eval with { AdminWorkspaceEntryPreferences = [otherTenantPref] };
        var r3 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            crmEval1,
            t3Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r3.EffectiveHomeRoute.Should().Be("/crm/pipelines");
        r3.EffectiveHomeSource.Should().Be("RoleDefault");
        r3.EffectiveHomeMenuSlug.Should().Be("crm-pipelines");

        // Tier 4 beats Tier 5 when WorkspaceHome is authorized & visible
        var t4Eval = t3Eval with
        {
            RoleWorkspaceEntryPolicies = [],
        };
        var r4 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            crmEval1,
            t4Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r4.EffectiveHomeRoute.Should().Be("/crm");
        r4.EffectiveHomeSource.Should().Be("WorkspaceHome");
        r4.EffectiveHomeMenuSlug.Should().Be("crm-overview");

        // Tier 5 when HomeRoute permission is absent -> first authorized leaf in tree SortOrder
        var t5Eval = BuildEval(
            [CrmWs],
            [crmHome, leads, deals],
            [],
            adminId,
            tenantId,
            permissions: ["crm.leads.view", "crm.deals.view"]
        );
        var r5 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            t5Eval.Workspaces.Single(),
            t5Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r5.EffectiveHomeRoute.Should().Be("/crm/leads");
        r5.EffectiveHomeSource.Should().Be("FirstAuthorizedLeaf");

        // Tier 6 HubFallback when unlocked workspace only holds dynamic [id] routes
        var dynamicLeaf = Leaf("crm-lead-detail", "/crm/leads/[id]", CrmWs, "crm.leads", order: 1);
        var t6Eval = BuildEval(
            [CrmWs],
            [dynamicLeaf],
            [],
            adminId,
            tenantId,
            permissions: ["crm.leads.view"]
        );
        var r6 = AdminLandingResolutionService.ComputeWorkspaceEntry(
            t6Eval.Workspaces.Single(),
            t6Eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        r6.EffectiveHomeRoute.Should().Be("/hub");
        r6.EffectiveHomeSource.Should().Be("HubFallback");
        r6.WasFallbackApplied.Should().BeTrue();
    }

    [Fact]
    public void MultiRoleFourKeyTieBreaker_RanksTenantScope_Priority_OrdinalCode_ThenId()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var itemPlatform = Leaf("crm-a", "/crm/a", CrmWs, "crm.a", order: 1);
        var itemLowPrio = Leaf("crm-b", "/crm/b", CrmWs, "crm.b", order: 2);
        var itemCodeA = Leaf("crm-c", "/crm/c", CrmWs, "crm.c", order: 3);
        var itemCodeB = Leaf("crm-d", "/crm/d", CrmWs, "crm.d", order: 4);

        var platformRole = CreateRole("A_PLATFORM", "Platform", priority: 1, tenantId: null);
        var tenantLowerPriority = CreateRole("A_HIGHNUM", "High Num", priority: 20, tenantId);
        var tenantCodeB = CreateRole("B_ROLE", "Role B", priority: 10, tenantId);
        var tenantCodeA = CreateRole("A_ROLE", "Role A", priority: 10, tenantId);

        var eval = BuildEval(
            [CrmWs],
            [itemPlatform, itemLowPrio, itemCodeA, itemCodeB],
            [platformRole, tenantLowerPriority, tenantCodeB, tenantCodeA],
            adminId,
            tenantId,
            permissions: ["crm.a.view", "crm.b.view", "crm.c.view", "crm.d.view"],
            rolePolicies:
            [
                RoleWorkspaceEntryPolicy.Create(platformRole.Id, CrmWs.Id, itemPlatform.Id, true),
                RoleWorkspaceEntryPolicy.Create(
                    tenantLowerPriority.Id,
                    CrmWs.Id,
                    itemLowPrio.Id,
                    true
                ),
                RoleWorkspaceEntryPolicy.Create(tenantCodeB.Id, CrmWs.Id, itemCodeB.Id, true),
                RoleWorkspaceEntryPolicy.Create(tenantCodeA.Id, CrmWs.Id, itemCodeA.Id, true),
            ]
        );

        var res = AdminLandingResolutionService.ComputeWorkspaceEntry(
            eval.Workspaces.Single(),
            eval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            includeCandidateTrace: true,
            effectiveTenantId: tenantId
        );

        res.EffectiveHomeRoute.Should().Be("/crm/c");
        res.WinningRoleCode.Should().Be("A_ROLE");
        res.RoleCandidates.Should().HaveCount(4);
        res.RoleCandidates.Single(c => c.RoleCode == "A_ROLE").Outcome.Should().Be("Selected");
        res.RoleCandidates.Single(c => c.RoleCode == "B_ROLE").Outcome.Should().Be("Superseded");
        res.RoleCandidates.Single(c => c.RoleCode == "A_PLATFORM")
            .Outcome.Should()
            .Be("Superseded");
    }

    [Fact]
    public void SuperAdminImmunity_AppliesToPlatformAndTenantSuperAdminDrillDown_ButNotMembershipMode()
    {
        var homeTenantId = Guid.NewGuid();
        var childTenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var crmHome = Leaf("crm-home", "/crm", CrmWs, "crm.home", order: 1);
        var crmLeads = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads", order: 2);
        var crmDeals = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals", order: 3);

        var tenantSaRole = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = homeTenantId,
            NameEn = "Tenant SA",
            NameAr = "مدير",
            Code = "TENANT_SA",
            Priority = 5,
            IsTenantSuperAdmin = true,
            IsActive = true,
        };
        var enforcedRole = CreateRole("SALES_LOCKED", "Locked", priority: 1, childTenantId);
        var enforcedPol = RoleWorkspaceEntryPolicy.Create(
            enforcedRole.Id,
            CrmWs.Id,
            crmLeads.Id,
            isEnforced: true
        );

        // Tenant Super Admin drilling down into childTenant (!isMembershipContext): immune -> Tier 4 WorkspaceHome
        var drillEval = BuildEval(
            [CrmWs],
            [crmHome, crmLeads, crmDeals],
            [tenantSaRole, enforcedRole],
            adminId,
            childTenantId,
            permissions: ["crm.home.view", "crm.leads.view", "crm.deals.view"],
            rolePolicies: [enforcedPol],
            isSuperAdmin: true,
            claimTenantId: homeTenantId
        );
        var isImmuneDrill = AdminLandingResolutionService.ComputeIsSuperAdminImmune(
            drillEval,
            childTenantId,
            homeTenantId,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false,
            isMembershipContext: false
        );
        isImmuneDrill.Should().BeTrue();
        var drillRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            drillEval.Workspaces.Single(),
            drillEval,
            hasTenantContext: true,
            isSuperAdminImmune: isImmuneDrill,
            includeCandidateTrace: true,
            effectiveTenantId: childTenantId
        );
        drillRes.EffectiveHomeRoute.Should().Be("/crm");
        drillRes.EffectiveHomeSource.Should().Be("WorkspaceHome");
        drillRes.IsEnforced.Should().BeFalse();
        drillRes.RoleCandidates.Should().ContainSingle(c => c.Outcome == "SkippedImmune");

        // With personal preference, Tenant Super Admin uses Tier 2 PersonalOverride
        var personalPref = AdminWorkspaceEntryPreference.Create(
            adminId,
            childTenantId.ToString("D"),
            CrmWs.Id,
            crmDeals.Id
        );
        var drillPrefEval = drillEval with { AdminWorkspaceEntryPreferences = [personalPref] };
        var drillPrefRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            drillPrefEval.Workspaces.Single(),
            drillPrefEval,
            hasTenantContext: true,
            isSuperAdminImmune: isImmuneDrill,
            effectiveTenantId: childTenantId
        );
        drillPrefRes.EffectiveHomeRoute.Should().Be("/crm/deals");
        drillPrefRes.EffectiveHomeSource.Should().Be("PersonalOverride");

        // MembershipMode strips Super Admin immunity -> RoleEnforced wins
        var isImmuneMember = AdminLandingResolutionService.ComputeIsSuperAdminImmune(
            drillPrefEval,
            childTenantId,
            homeTenantId,
            isSuperAdmin: true,
            isSystemProtectedAdmin: false,
            isMembershipContext: true
        );
        isImmuneMember.Should().BeFalse();
        var memberRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            drillPrefEval.Workspaces.Single(),
            drillPrefEval,
            hasTenantContext: true,
            isSuperAdminImmune: isImmuneMember,
            effectiveTenantId: childTenantId
        );
        memberRes.EffectiveHomeRoute.Should().Be("/crm/leads");
        memberRes.EffectiveHomeSource.Should().Be("RoleEnforced");
    }

    [Fact]
    public void CrossWorkspaceItem_Or_RevokedPermission_GracefullySuspends_AndAutoRecoversOnRestore()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var crmLeads = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads", order: 1);
        var crmDeals = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals", order: 2);
        var venueItem = Leaf(
            "venue-bookings",
            "/venue/bookings",
            VenueWs,
            "venue.bookings",
            order: 1
        );

        var enforcedRole = CreateRole("CROSS_WS", "Cross WS", priority: 1, tenantId);
        // Enforced policy targets a menu item belonging to VenueWs while attached to CrmWs -> suspended!
        var crossWorkspacePolicy = RoleWorkspaceEntryPolicy.Create(
            enforcedRole.Id,
            CrmWs.Id,
            venueItem.Id,
            isEnforced: true
        );
        // Personal preference targets crmDeals (initially unauthorized)
        var personalPref = AdminWorkspaceEntryPreference.Create(
            adminId,
            tenantId.ToString("D"),
            CrmWs.Id,
            crmDeals.Id
        );

        var suspendedEval = BuildEval(
            [CrmWs, VenueWs],
            [crmLeads, crmDeals, venueItem],
            [enforcedRole],
            adminId,
            tenantId,
            permissions: ["crm.leads.view", "venue.bookings.view"],
            rolePolicies: [crossWorkspacePolicy],
            adminPrefs: [personalPref]
        );
        var crmWsEval = suspendedEval.Workspaces.Single(w => w.Workspace.Key == "crm");

        var suspendedRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            crmWsEval,
            suspendedEval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            includeCandidateTrace: true,
            effectiveTenantId: tenantId
        );
        suspendedRes.EffectiveHomeRoute.Should().Be("/crm/leads");
        suspendedRes.EffectiveHomeSource.Should().Be("FirstAuthorizedLeaf");
        suspendedRes.WasFallbackApplied.Should().BeTrue();
        suspendedRes.FallbackReason.Should().Be("target_unavailable");
        suspendedRes.RoleCandidates.Should().ContainSingle(c => c.Outcome == "SkippedInvalid");

        // Restore crm.deals.view permission without touching DB rows -> PersonalOverride auto-recovers
        var recoveredEval = BuildEval(
            [CrmWs, VenueWs],
            [crmLeads, crmDeals, venueItem],
            [enforcedRole],
            adminId,
            tenantId,
            permissions: ["crm.leads.view", "crm.deals.view", "venue.bookings.view"],
            rolePolicies: [crossWorkspacePolicy],
            adminPrefs: [personalPref]
        );
        var recoveredRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            recoveredEval.Workspaces.Single(w => w.Workspace.Key == "crm"),
            recoveredEval,
            hasTenantContext: true,
            isSuperAdminImmune: false,
            effectiveTenantId: tenantId
        );
        recoveredRes.EffectiveHomeRoute.Should().Be("/crm/deals");
        recoveredRes.EffectiveHomeSource.Should().Be("PersonalOverride");
        recoveredRes.WasFallbackApplied.Should().BeTrue(); // Higher enforced cross-workspace policy still logged fallback
    }

    [Fact]
    public async Task PostLoginCascade_DelegatesWorkspaceAndSingleAutoLaunch_WhileExplicitMenuAndDeepLinkWin()
    {
        var tenantId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var crmHome = Leaf("crm-home", "/crm", CrmWs, "crm.home", order: 1);
        var crmLeads = Leaf("crm-leads", "/crm/leads", CrmWs, "crm.leads", order: 2);
        var crmDeals = Leaf("crm-deals", "/crm/deals", CrmWs, "crm.deals", order: 3);

        var role = new Role
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            NameEn = "Sales",
            NameAr = "مبيعات",
            Code = "SALES",
            Priority = 5,
            DefaultLandingTarget = "workspace:crm",
            IsActive = true,
        };
        var crmPolicy = RoleWorkspaceEntryPolicy.Create(
            role.Id,
            CrmWs.Id,
            crmLeads.Id,
            isEnforced: true
        );

        var user = CreateCurrentUser(
            adminId,
            tenantId,
            ["crm.home.view", "crm.leads.view", "crm.deals.view"]
        );
        var eval = BuildEval(
            [CrmWs],
            [crmHome, crmLeads, crmDeals],
            [role],
            adminId,
            tenantId,
            permissions: ["crm.home.view", "crm.leads.view", "crm.deals.view"],
            rolePolicies: [crmPolicy]
        );
        var svc = new AdminLandingResolutionService(
            NullLogger<AdminLandingResolutionService>.Instance
        );

        // workspace:crm login target delegates into 6-tier CRM entry -> /crm/leads
        var wsRes = await svc.ResolveAsync(eval, null, user, tenantId);
        wsRes.Route.Should().Be("/crm/leads");
        wsRes.SourceReason.Should().Be("RoleDefault");

        // SingleWorkspaceAutoLaunch delegates into 6-tier CRM entry -> /crm/leads
        var noTargetRole = CreateRole("SALES_NONE", "Sales None", priority: 5, tenantId);
        var autoPolicy = RoleWorkspaceEntryPolicy.Create(
            noTargetRole.Id,
            CrmWs.Id,
            crmLeads.Id,
            isEnforced: true
        );
        var singleEval = eval with
        {
            ScopedRoles = [noTargetRole],
            RoleWorkspaceEntryPolicies = [autoPolicy],
        };
        var autoRes = await svc.ResolveAsync(singleEval, null, user, tenantId);
        autoRes.Route.Should().Be("/crm/leads");
        autoRes.SourceReason.Should().Be("SingleWorkspaceAutoLaunch");

        // Explicit menu:<slug> on login beats RoleWorkspaceEntryPolicy
        var pref = new AdminPreference
        {
            AdminId = adminId,
            StartupPreferencesJson = StartupPreferencesHelper.ApplyAndSerialize(
                null,
                tenantId.ToString("D"),
                "menu:crm-deals",
                clearTarget: false,
                out _
            ),
        };
        var menuRes = await svc.ResolveAsync(singleEval, pref, user, tenantId);
        menuRes.Route.Should().Be("/crm/deals");
        menuRes.SourceReason.Should().Be("AdminPreference");

        // Explicit ?redirect= deep link beats RoleWorkspaceEntryPolicy
        var redirectRes = await svc.ResolveAsync(
            singleEval,
            null,
            user,
            tenantId,
            redirectPath: "/crm/deals"
        );
        redirectRes.Route.Should().Be("/crm/deals");
        redirectRes.SourceReason.Should().Be("ExplicitDeepLink");
    }

    [Fact]
    public void PlatformContext_And_HiddenTenantMenuOverride_FollowContextKey_AndRecoverOnUnhide()
    {
        var adminId = Guid.NewGuid();
        var platOverview = Leaf(
            "plat-home",
            "/platform/overview",
            AdminWs,
            "plat.overview",
            order: 1
        );
        var platTenants = Leaf(
            "plat-tenants",
            "/platform/tenants",
            AdminWs,
            "tenants.view",
            order: 2
        );
        var platBilling = Leaf(
            "plat-billing",
            "/platform/billing",
            AdminWs,
            "billing.view",
            order: 3
        );

        var platformPref = AdminWorkspaceEntryPreference.Create(
            adminId,
            AdminWorkspaceEntryPreference.PlatformContextKey,
            AdminWs.Id,
            platTenants.Id
        );
        var hiddenOverride = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = platTenants.Id,
            AdminId = adminId,
            Scope = MenuOverrideScope.User,
            IsHidden = true,
        };

        // Visible PersonalOverride in platform context selects platTenants
        var evalVisible = BuildEval(
            [AdminWs],
            [platOverview, platTenants, platBilling],
            [],
            adminId,
            effectiveTenantId: null,
            permissions: ["plat.overview.view", "tenants.view", "billing.view"],
            adminPrefs: [platformPref]
        );
        var visibleRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            evalVisible.Workspaces.Single(),
            evalVisible,
            hasTenantContext: false,
            isSuperAdminImmune: false,
            effectiveTenantId: null
        );
        visibleRes.EffectiveHomeRoute.Should().Be("/platform/tenants");
        visibleRes.EffectiveHomeSource.Should().Be("PersonalOverride");

        // When TenantMenuOverride hides preferred leaf, non-destructive suspension falls back to PlatformHomeRoute Tier 4
        var evalHidden = BuildEval(
            [AdminWs],
            [platOverview, platTenants, platBilling],
            [],
            adminId,
            effectiveTenantId: null,
            permissions: ["plat.overview.view", "tenants.view", "billing.view"],
            adminPrefs: [platformPref],
            overrides: [hiddenOverride]
        );
        var hiddenRes = AdminLandingResolutionService.ComputeWorkspaceEntry(
            evalHidden.Workspaces.Single(),
            evalHidden,
            hasTenantContext: false,
            isSuperAdminImmune: false,
            effectiveTenantId: null
        );
        hiddenRes.EffectiveHomeRoute.Should().Be("/platform/overview");
        hiddenRes.EffectiveHomeSource.Should().Be("WorkspaceHome");
        hiddenRes.WasFallbackApplied.Should().BeTrue();
        hiddenRes.FallbackReason.Should().Be("target_unavailable");
    }

    private static Role CreateRole(string code, string name, int priority, Guid? tenantId) =>
        new()
        {
            Id = Guid.NewGuid(),
            Code = code,
            NameEn = name,
            NameAr = name,
            Priority = priority,
            TenantId = tenantId,
            IsActive = true,
        };

    private static MenuItem Leaf(
        string slug,
        string href,
        Workspace ws,
        string resource,
        int order
    ) =>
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
            Order = order,
            IsActive = true,
        };

    private static ICurrentUser CreateCurrentUser(
        Guid adminId,
        Guid? tenantId,
        string[] permissions
    )
    {
        var cu = Substitute.For<ICurrentUser>();
        cu.Id.Returns(adminId);
        cu.IsAuthenticated.Returns(true);
        cu.TenantId.Returns(tenantId);
        cu.ClaimTenantId.Returns(tenantId);
        cu.ContextTenantId.Returns(tenantId);
        cu.Permissions.Returns(new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase));
        return cu;
    }

    private static MenuAccessEvaluationResult BuildEval(
        Workspace[] workspaces,
        MenuItem[] items,
        Role[] scopedRoles,
        Guid adminId,
        Guid? effectiveTenantId,
        string[] permissions,
        RoleWorkspaceEntryPolicy[]? rolePolicies = null,
        AdminWorkspaceEntryPreference[]? adminPrefs = null,
        TenantMenuOverride[]? overrides = null,
        bool isSuperAdmin = false,
        Guid? claimTenantId = null
    )
    {
        var fc = Substitute.For<IFeatureChecker>();
        fc.GetEnabledFlagsAsync(
                Arg.Any<Guid>(),
                Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new HashSet<string>(
                    ["CRM.Enabled", "Venue.Enabled"],
                    StringComparer.OrdinalIgnoreCase
                )
            );

        var overrideDict = (overrides ?? []).ToDictionary(o => o.MenuItemId);
        var evaluator = new MenuAccessEvaluator();
        var evaluated = evaluator
            .EvaluateAsync(
                new MenuAccessEvaluationContext(
                    AdminId: adminId,
                    EffectiveTenantId: effectiveTenantId,
                    ClaimTenantId: claimTenantId ?? effectiveTenantId,
                    IsSuperAdmin: isSuperAdmin,
                    IsSystemProtectedAdmin: false,
                    EnabledWorkspaces: workspaces,
                    ActiveMenuItems: items,
                    AdminPermissions: new HashSet<string>(
                        permissions,
                        StringComparer.OrdinalIgnoreCase
                    ),
                    PlatformOnlyPermissions: new HashSet<string>(StringComparer.OrdinalIgnoreCase),
                    ExplicitlyHiddenByRole: new HashSet<Guid>(),
                    OverridesByMenuItemId: overrideDict,
                    FeatureChecker: fc
                ),
                CancellationToken.None
            )
            .GetAwaiter()
            .GetResult();

        return evaluated with
        {
            ScopedRoles = scopedRoles,
            RoleWorkspaceEntryPolicies = rolePolicies ?? [],
            AdminWorkspaceEntryPreferences = adminPrefs ?? [],
        };
    }
}
