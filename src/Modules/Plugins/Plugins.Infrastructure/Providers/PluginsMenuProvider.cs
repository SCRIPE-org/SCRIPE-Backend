using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

/// <summary>
/// Declares the Plugins module navigation menu items for the admin workspace sidebar.
/// Includes Plugin Catalog and Installed Plugins entries gated by feature flags.
/// </summary>
public sealed class PluginsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Plugins";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "plugins-group",
                NameEn: "Plugins & Extensions",
                NameAr: "الإضافات والتوسعات",
                Icon: "Puzzle",
                SortOrder: 7,
                FeatureFlag: "Plugins.MarketplaceBrowse",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "plugins-catalog",
                        NameEn: "Plugin Catalog",
                        NameAr: "كتالوج الإضافات",
                        Route: "/plugins/catalog",
                        Icon: "Store",
                        SortOrder: 1,
                        Resource: "plugins_catalog",
                        FeatureFlag: "Plugins.MarketplaceBrowse"
                    ),
                    new(
                        Slug: "plugins-installed",
                        NameEn: "Installed Plugins",
                        NameAr: "الإضافات المثبتة",
                        Route: "/plugins/installed",
                        Icon: "PackageCheck",
                        SortOrder: 2,
                        Resource: "plugins_installed",
                        FeatureFlag: "Plugins.MarketplaceBrowse"
                    )
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
