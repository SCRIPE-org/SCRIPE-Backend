using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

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
                    ),
                    new(
                        Slug: "plugins-execution-logs",
                        NameEn: "Execution Logs",
                        NameAr: "سجلات التنفيذ",
                        Route: "/plugins/logs",
                        Icon: "ScrollText",
                        SortOrder: 3,
                        Resource: "plugins_execution_logs",
                        FeatureFlag: "Plugins.MarketplaceBrowse"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
