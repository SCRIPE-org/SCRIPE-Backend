using Core.Application.Abstractions.Seeding;

namespace Plugins.Infrastructure.Providers;

/// <summary>
/// Declares the Plugins module navigation menu items for the dedicated Plugins workspace.
///
/// WORKSPACE: "admin" — a dedicated workspace that appears as its own icon
/// in the primary navigation rail alongside Admin, Marketplace, etc.
///
/// CONTEXT GATING (RequiresPlatformContext / RequiresTenantContext):
///   - Plugin Catalog + Installed Plugins → RequiresTenantContext = true
///     These items are only shown when a tenant is selected/drilled-into.
///     Tenant admins use these to browse and manage plugins for their org.
///   - Plugin Definitions → RequiresPlatformContext = true
///     Only super-admins register new plugin definitions. This item is only
///     visible when operating in platform admin context (no tenant selected).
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
    /// Places Plugins in its own dedicated workspace.
    /// Icon: "Puzzle", indigo hue (250), sort order 8.
    /// </summary>
    public WorkspaceDefinition Workspace =>
        new(
            Key: "plugins",
            NameEn: "Plugins & Extensions",
            NameAr: "الإضافات والتوسعات",
            Icon: "Puzzle",
            SortOrder: 8,
            ColorHue: 250,
            ColorChroma: 0.20,
            HomeRoute: "/plugins/catalog",          // Tenant context: browse & install
            PlatformHomeRoute: "/plugins/definitions" // Platform context: registry management
        );

    /// <summary>
    /// Returns the Plugins menu structure split into two context groups:
    ///
    /// TENANT CONTEXT (RequiresTenantContext = true):
    ///   1. Plugin Catalog     — browse the catalog (requires MarketplaceBrowse)
    ///   2. Installed Plugins  — manage tenant installs (requires MarketplaceBrowse)
    ///
    /// PLATFORM CONTEXT (RequiresPlatformContext = true):
    ///   3. Plugin Definitions — register/manage definitions (requires CustomDevelop)
    /// </summary>
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ── GROUP: Tenant Operations (visible when a tenant is selected) ────
            new(
                Slug: "plugins-tenant-group",
                NameEn: "Plugin Store",
                NameAr: "متجر الإضافات",
                Icon: "Store",
                SortOrder: 1,
                FeatureFlag: "Plugins.MarketplaceBrowse",
                RequiresTenantContext: true,
                Children: new List<MenuItemDefinition>
                {
                    // ── 1. Plugin Catalog ──────────────────────────────────────
                    new(
                        Slug: "plugins-catalog",
                        NameEn: "Plugin Catalog",
                        NameAr: "كتالوج الإضافات",
                        Route: "/plugins/catalog",
                        Icon: "Store",
                        SortOrder: 1,
                        Resource: "plugins_catalog",
                        FeatureFlag: "Plugins.MarketplaceBrowse",
                        RequiresTenantContext: true
                    ),
                    // ── 2. Installed Plugins ───────────────────────────────────
                    new(
                        Slug: "plugins-installed",
                        NameEn: "Installed Plugins",
                        NameAr: "الإضافات المثبتة",
                        Route: "/plugins/installed",
                        Icon: "PackageCheck",
                        SortOrder: 2,
                        Resource: "plugins_installed",
                        FeatureFlag: "Plugins.MarketplaceBrowse",
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),

            // ── GROUP: Platform Operations (visible in platform admin context) ──
            new(
                Slug: "plugins-platform-group",
                NameEn: "Plugin Registry",
                NameAr: "سجل الإضافات",
                Icon: "Code2",
                SortOrder: 2,
                FeatureFlag: "Plugins.CustomDevelop",
                RequiresPlatformContext: true,
                Children: new List<MenuItemDefinition>
                {
                    // ── 3. Plugin Definitions (platform / developer use) ───────
                    new(
                        Slug: "plugins-definitions",
                        NameEn: "Plugin Definitions",
                        NameAr: "تعريفات الإضافات",
                        Route: "/plugins/definitions",
                        Icon: "FileCode2",
                        SortOrder: 1,
                        Resource: "plugins_definition",
                        FeatureFlag: "Plugins.CustomDevelop",
                        RequiresPlatformContext: true
                    ),
                    // ── 4. Platform Execution Logs ─────────────────────────────
                    new(
                        Slug: "plugins-logs",
                        NameEn: "Execution Logs",
                        NameAr: "سجلات التنفيذ",
                        Route: "/plugins/logs",
                        Icon: "Terminal",
                        SortOrder: 2,
                        Resource: "plugins_execution_logs",
                        FeatureFlag: "Plugins.CustomDevelop",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
