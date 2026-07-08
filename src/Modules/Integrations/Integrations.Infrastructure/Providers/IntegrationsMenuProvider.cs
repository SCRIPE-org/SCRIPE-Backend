using Core.Application.Abstractions.Seeding;

namespace Integrations.Infrastructure.Providers;

/// <summary>
/// Integrations module menu provider.
///
/// Declares an isolated workspace for Integrations in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "integrations"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class IntegrationsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Integrations";

    public WorkspaceDefinition Workspace => new(
        Key: "integrations",
        NameEn: "Integrations",
        NameAr: "Integrations",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 171,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "Integrations.Access"
        ,
        HomeRoute: "/integrations"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Integration Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "integrations-group",
                NameEn: "Integrations",
                NameAr: "Integrations",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "integrations", NameEn: "Integrations",
                        NameAr: "Integrations",
                        Route: "/integrations", Icon: "List", SortOrder: 1,
                        Resource: "integrations"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
