using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Identity module menu provider.
///
/// Declares the "user" workspace — the primary management workspace shown
/// in the Nexus primary rail. This workspace contains all Identity, Messaging,
/// System, and My-Account management menus.
///
/// WORKSPACE KEY: "user"  |  SORT ORDER: 1 (appears first in the primary rail)
/// COLOR: OKLCH hue 270 (violet) — professional user palette
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// user-set overrides (if IsSystem = false on the MenuItem entity).
///
/// OTHER MODULES SHARING THIS WORKSPACE:
///   Analytics, Communication, CustomFields, DataTransfer, Integrations, Media,
///   and OrganizationCore all use Key = "user". WorkspaceSeeder deduplicates
///   deterministically with Identity as the primary owner; each module contributes
///   its own groups/items to the shared "user" secondary rail.
///   Compliance ("compliance"), Entitlements ("billing"), Marketplace ("marketplace"),
///   Plugins ("plugins"), and WorkManagement ("work-management") own separate workspaces.
/// </summary>
public sealed partial class IdentityMenuProvider : IModuleMenuProvider
{
    /// <summary>
    /// Gets the owning module name for this menu provider.
    /// </summary>
    public string ModuleName => "Identity";

    /// <summary>
    /// Gets the primary management workspace definition.
    /// </summary>
    public WorkspaceDefinition Workspace =>
        new(
            Key: "user",
            NameEn: "Management",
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
        [.. GetCoreUserMenuGroups(), GetSystemSettingsGroup(), GetMyAccountGroup()];
}
