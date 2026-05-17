using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

/// <summary>
/// Declares the Plugins module navigation menu items for the admin workspace sidebar.
/// Includes Plugin Catalog, Installed Plugins, and Plugin Definitions entries,
/// all gated by the appropriate Plugins feature flags.
///
/// FEATURE GATING:
///   - "Plugins.MarketplaceBrowse"  → Catalog and Installed Plugins items
///   - "Plugins.CustomDevelop"      → Definitions management (platform team)
/// </summary>
public sealed class PluginsMenuProvider : IModuleMenuProvider
{
    /// <summary>Gets the module name used for menu item grouping and sync scoping.</summary>
    public string ModuleName => "Plugins";

    /// <summary>
    /// Places Plugins under the shared admin workspace at sort order 7.
    /// Icon: "ShieldCheck", purple hue (270).
    /// </summary>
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

    /// <summary>
    /// Returns the Plugins menu group with three children:
    /// 1. Plugin Catalog     — browse/install (requires MarketplaceBrowse)
    /// 2. Installed Plugins  — manage tenant installs (requires MarketplaceBrowse)
    /// 3. Plugin Definitions — register/manage definitions (requires CustomDevelop)
    /// </summary>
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
                    // ── 1. Plugin Catalog ─────────────────────────────────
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
                    // ── 2. Installed Plugins ──────────────────────────────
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
                    // ── 3. Plugin Definitions (platform / developer use) ──
                    new(
                        Slug: "plugins-definitions",
                        NameEn: "Plugin Definitions",
                        NameAr: "تعريفات الإضافات",
                        Route: "/plugins/definitions",
                        Icon: "Code2",
                        SortOrder: 3,
                        Resource: "plugins_definition",
                        FeatureFlag: "Plugins.CustomDevelop"
                    )
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
