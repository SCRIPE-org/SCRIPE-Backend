using Core.Application.Abstractions.Seeding;

namespace OrganizationCore.Infrastructure.Providers;

/// <summary>
/// OrganizationCore module menu provider.
///
/// Declares an isolated workspace for OrganizationCore in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "organization-core"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
///
/// NO FRONTEND YET — INTENTIONAL CURRENT DESIGN, NOT AN OVERSIGHT. Classified
/// `Backend-Only (With Deferred UI)` / "Future Release 1.x UI track" in
/// global_audit/SCRIPE_Deferred_Module_and_Capability_Completion_Registry.md;
/// tracked as finding F-08 in SCRIPE_System_Recovery_Master_Ledger.md. The
/// workspace home page and all 6 entity list pages (legal entities, business
/// units, branches, sites, departments, teams) below were declared here with
/// no matching frontend page — dead navigation, caught by
/// scan-menu-route-parity.mjs — so the routes are intentionally left
/// undeclared (workspace has no home page; GetMenuItems below is empty)
/// until a real frontend module ships. Also feature-flag-gated off by
/// default today (OrganizationCore.Access = "false"), so no tenant currently
/// sees this workspace regardless.
/// </summary>
public sealed class OrganizationCoreMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "OrganizationCore";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "organization-core",
            NameEn: "Organization",
            NameAr: "الهيكل التنظيمي",
            Icon: "LayoutGrid",
            SortOrder: 10,
            ColorHue: 236,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "OrganizationCore.Access"
        // HomeRoute intentionally omitted (defaults to null) — see class doc above.
        );

    // No menu items declared — see class doc above. All 6 entities' routes
    // (legal-entities/business-units/branches/sites/departments/teams) have
    // no matching frontend page yet.
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() => Array.Empty<MenuItemDefinition>();
}
