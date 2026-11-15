using Core.Application.Abstractions.Seeding;

namespace Analytics.Infrastructure.Providers;

/// <summary>
/// Analytics module menu provider.
///
/// MERGED INTO ADMIN WORKSPACE (was a standalone "analytics" workspace with a
/// single menu item). Now contributes an "Analytics" group to the shared
/// "admin" workspace, alongside Identity/Communication/Integrations.
/// The WorkspaceSeeder de-duplicates Workspace metadata by Key — it groups all
/// providers by Key and keeps only the FIRST-registered one's fields (see
/// WorkspaceSeeder.SyncAsync, GroupBy(w => w.Key).Select(g => g.First())).
/// Identity registers before Analytics in ModuleRegistration.cs, so
/// IdentityMenuProvider's admin definition always wins; this record mirrors it
/// exactly (byte-for-byte) so the shared upsert is a safe no-op regardless of
/// provider registration order.
///
/// The real "Analytics.Access" edition feature flag (see AnalyticsFeatureProvider,
/// actively enforced by EditionSeeder + AnalyticsQueries) moved from the
/// workspace level down to this group's MenuItemDefinition.FeatureFlag — the
/// admin workspace itself is not feature-gated, but GetAuthorizedNavigationQueryHandler still
/// enforces per-item FeatureFlag (IsVisible), so entitlement gating is preserved.
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
/// </summary>
public sealed class AnalyticsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Analytics";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/overview"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Analytics (nests near admin's Dashboard group;
            //  icon matches the existing "Analytics" Dashboard entry)
            // ═══════════════════════════════════════════════════
            new(
                Slug: "analytics-group",
                NameEn: "Analytics",
                NameAr: "التحليلات",
                Icon: "TrendingUp",
                SortOrder: 3,
                FeatureFlag: "Analytics.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "analytics-events",
                        NameEn: "Event Stream",
                        NameAr: "تدفق الأحداث",
                        Route: "/analytics/events",
                        Icon: "Activity",
                        SortOrder: 1,
                        Resource: "analytics-events",
                        FeatureFlag: "Analytics.Enabled"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
