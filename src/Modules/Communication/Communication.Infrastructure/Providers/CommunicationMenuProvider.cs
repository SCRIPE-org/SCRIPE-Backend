using Core.Application.Abstractions.Seeding;

namespace Communication.Infrastructure.Providers;

/// <summary>
/// Communication module menu provider.
///
/// Declares an isolated workspace for Communication in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "communication"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class CommunicationMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Communication";

    public WorkspaceDefinition Workspace => new(
        Key: "communication",
        NameEn: "Communication",
        NameAr: "الاتصالات",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 205,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "Communication.Access"
        ,
        HomeRoute: "/communication"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP:  Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "communication-group",
                NameEn: "Communication",
                NameAr: "الاتصالات",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
