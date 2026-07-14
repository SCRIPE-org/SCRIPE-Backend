using Core.Application.Abstractions.Seeding;

namespace Analytics.Infrastructure.Providers;

/// <summary>
/// Analytics module menu provider.
///
/// Declares an isolated workspace for Analytics in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "analytics"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class AnalyticsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Analytics";

    public WorkspaceDefinition Workspace => new(
        Key: "analytics",
        NameEn: "Analytics",
        NameAr: "التحليلات",
        Icon: "BarChart3",
        SortOrder: 10,
        ColorHue: 320,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.Both
        ,
        FeatureFlag: "Analytics.Access"
        ,
        HomeRoute: "/analytics/events"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Analytics
            // ═══════════════════════════════════════════════════
            new(
                Slug: "analytics-group",
                NameEn: "Analytics",
                NameAr: "التحليلات",
                Icon: "BarChart3",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "analytics-events", NameEn: "Event Stream",
                        NameAr: "تدفق الأحداث",
                        Route: "/analytics/events", Icon: "Activity", SortOrder: 1,
                        Resource: "analytics-events"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
