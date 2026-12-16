using Core.Application.Abstractions.Seeding;

namespace WorkManagement.Infrastructure.Providers;

/// <summary>
/// WorkManagement module menu provider.
///
/// MERGED INTO HRMS WORKSPACE (was a standalone "work-management" workspace
/// with a single menu item). No dedicated "Operations" workspace exists yet,
/// and HRMS is the closest operational relative, so this now contributes a
/// "Work Management" group to the shared "hrms" workspace instead of admin.
/// HrmsMenuProvider.cs itself is NOT modified — this file only nests under it.
///
/// The WorkspaceSeeder de-duplicates Workspace metadata by Key — it groups all
/// providers by Key and keeps only the FIRST-registered one's fields (see
/// WorkspaceSeeder.SyncAsync, GroupBy(w => w.Key).Select(g => g.First())).
/// Hrms registers before WorkManagement in ModuleRegistration.cs, so
/// HrmsMenuProvider's hrms definition always wins; this record mirrors it
/// exactly (byte-for-byte) so the shared upsert is a safe no-op regardless of
/// provider registration order.
///
/// The real "WorkManagement.Access" edition feature flag (see
/// WorkManagementFeatureProvider, actively enforced by EditionSeeder) moved
/// from the workspace level down to this group's MenuItemDefinition.FeatureFlag.
/// GetAuthorizedNavigationQueryHandler enforces both: the outer "hrms" workspace still needs
/// Hrms.Access to be visible/unlocked at all, and this group additionally needs
/// WorkManagement.Access (per-item FeatureFlag is enforced in IsVisible) — so
/// tenant entitlement gating for Work Items is preserved, now double-scoped
/// under HRMS rather than gated purely standalone.
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
/// </summary>
public sealed class WorkManagementMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "WorkManagement";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "hrms",
            NameEn: "Staff Management",
            NameAr: "إدارة الموارد البشرية",
            Icon: "Users",
            SortOrder: 10,
            ColorHue: 179,
            ColorChroma: 0.18,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "Hrms.Access",
            HomeRoute: "/hrms"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Work Management (nests right after hrms's
            //  only existing group, "Staff Management" at SortOrder 1)
            // ═══════════════════════════════════════════════════
            new(
                Slug: "work-management-group",
                NameEn: "Work Management",
                NameAr: "إدارة العمل",
                Icon: "ListTodo",
                SortOrder: 2,
                FeatureFlag: "WorkManagement.Access",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "work-items",
                        NameEn: "Work Items",
                        NameAr: "عناصر العمل",
                        Route: "/work-items",
                        Icon: "List",
                        SortOrder: 1,
                        Resource: "work-items"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
