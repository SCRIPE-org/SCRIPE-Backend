using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module menu provider.
///
/// MERGED INTO ADMIN WORKSPACE (was a standalone "custom-fields" workspace with
/// a single menu item). Now contributes a "CustomFields" group to the shared
/// "admin" workspace, positioned near the System Settings group.
/// The WorkspaceSeeder de-duplicates Workspace metadata by Key — it groups all
/// providers by Key and keeps only the FIRST-registered one's fields (see
/// WorkspaceSeeder.SyncAsync, GroupBy(w => w.Key).Select(g => g.First())).
/// Identity registers before CustomFields in ModuleRegistration.cs, so
/// IdentityMenuProvider's admin definition always wins; this record mirrors it
/// exactly (byte-for-byte) so the shared upsert is a safe no-op regardless of
/// provider registration order.
///
/// The real "CustomFields.Access" edition feature flag (see
/// CustomFieldsFeatureProvider, actively enforced by EditionSeeder) moved from
/// the workspace level down to this group's MenuItemDefinition.FeatureFlag —
/// the admin workspace itself is not feature-gated, but GetMyMenuQueryHandler
/// still enforces per-item FeatureFlag (IsVisible), so entitlement gating is
/// preserved.
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
/// </summary>
public sealed class CustomFieldsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CustomFields";

    public WorkspaceDefinition Workspace => new(
        Key: "admin",
        NameEn: "Administration",
        NameAr: "الإدارة",
        Icon: "ShieldCheck",
        SortOrder: 1,
        ColorHue: 270,
        ColorChroma: 0.22,
        HomeRoute: "/overview"
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: CustomField Management (nests near admin's
            //  System Settings group, in the free slot before Media Library)
            // ═══════════════════════════════════════════════════
            new(
                Slug: "custom-fields-group",
                NameEn: "CustomFields",
                NameAr: "الحقول المخصصة",
                Icon: "FormInput",
                SortOrder: 9,
                FeatureFlag: "CustomFields.Access",
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "custom-fields", NameEn: "CustomFields",
                        NameAr: "الحقول المخصصة",
                        Route: "/custom-fields", Icon: "FormInput", SortOrder: 1,
                        Resource: "custom-fields"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
