using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module menu provider.
///
/// Declares an isolated workspace for CustomFields in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "custom-fields"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class CustomFieldsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CustomFields";

    public WorkspaceDefinition Workspace => new(
        Key: "custom-fields",
        NameEn: "CustomFields",
        NameAr: "CustomFields",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 165,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "CustomFields.Access"
        ,
        HomeRoute: "/customfields"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: CustomField Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "custom-fields-group",
                NameEn: "CustomFields",
                NameAr: "CustomFields",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "custom-fields", NameEn: "CustomFields",
                        NameAr: "CustomFields",
                        Route: "/custom-fields", Icon: "List", SortOrder: 1,
                        Resource: "custom-fields"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
