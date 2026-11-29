using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Identity module menu provider.
///
/// Declares the "admin" workspace — the primary management workspace shown
/// in the Nexus primary rail. This workspace contains all Identity, Messaging,
/// System, and My-Account management menus.
///
/// WORKSPACE KEY: "admin"  |  SORT ORDER: 1 (appears first in the primary rail)
/// COLOR: OKLCH hue 270 (violet) — professional admin palette
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (if IsSystem = false on the MenuItem entity).
///
/// OTHER MODULES SHARING THIS WORKSPACE:
///   ComplianceMenuProvider, EntitlementsMenuProvider → same Key = "admin"
///   The WorkspaceSeeder de-duplicates by Key; all three contribute their
///   own groups/items to the same workspace secondary rail.
/// </summary>
public sealed partial class IdentityMenuProvider : IModuleMenuProvider
{
    /// <summary>
    /// Gets the owning module name for this menu provider.
    /// </summary>
    public string ModuleName => "Identity";

    /// <summary>
    /// Gets the primary administration workspace definition.
    /// </summary>
    public WorkspaceDefinition Workspace =>
        new(
            Key: "admin",
            NameEn: "Administration",
            NameAr: "الإدارة",
            Icon: "ShieldCheck",
            SortOrder: 1,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/overview"
        );

    /// <summary>
    /// Returns all Identity workspace menu groups and child navigation items.
    /// </summary>
    /// <returns>A read-only list of menu item definitions.</returns>
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        [.. GetCoreAdminMenuGroups(), GetSystemSettingsGroup(), GetMyAccountGroup()];
}
