using Core.Application.Abstractions.Seeding;

namespace Media.Infrastructure.Providers;

/// <summary>
/// Media module menu provider.
///
/// Declares an isolated workspace for Media in the Nexus primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "media"  |  SORT ORDER: 10 (adjust as needed)
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// TO MERGE INTO ADMIN WORKSPACE: Change Key to "admin", NameEn to "Administration",
/// NameAr to "الإدارة", Icon to "ShieldCheck", SortOrder to 1, ColorHue to 270.
/// </summary>
public sealed class MediaMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Media";

    public WorkspaceDefinition Workspace => new(
        Key: "media",
        NameEn: "Media",
        NameAr: "Media",
        Icon: "LayoutGrid",
        SortOrder: 10,
        ColorHue: 136,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly
        ,
        FeatureFlag: "Media.Access"
        ,
        HomeRoute: "/media"
                    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Medias Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "media-group",
                NameEn: "Media",
                NameAr: "Media",
                Icon: "LayoutGrid",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "medias", NameEn: "Medias",
                        NameAr: "Medias",
                        Route: "/medias", Icon: "List", SortOrder: 1,
                        Resource: "medias"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
