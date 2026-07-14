using Core.Application.Abstractions.Seeding;

namespace WorkManagement.Infrastructure.Providers;

/// <summary>
/// WorkManagement module menu provider.
///
/// Declares an isolated workspace for WorkManagement in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "work-management"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class WorkManagementMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "WorkManagement";

    public WorkspaceDefinition Workspace => new(
        Key: "work-management",
        NameEn: "WorkManagement",
        NameAr: "WorkManagement",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 148,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "WorkManagement.Access"
        ,
        HomeRoute: "/workmanagement"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: WorkItem Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "work-management-group",
                NameEn: "WorkManagement",
                NameAr: "WorkManagement",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "work-items", NameEn: "WorkItems",
                        NameAr: "WorkItems",
                        Route: "/work-items", Icon: "List", SortOrder: 1,
                        Resource: "work-items"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
