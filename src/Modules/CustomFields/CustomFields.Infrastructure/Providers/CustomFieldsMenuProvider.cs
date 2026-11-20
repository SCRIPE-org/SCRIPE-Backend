using Core.Application.Abstractions.Seeding;

namespace CustomFields.Infrastructure.Providers;

/// <summary>
/// CustomFields module menu provider.
///
/// MERGED INTO ADMIN WORKSPACE (was a standalone "custom-fields" workspace with
/// a single menu item). It now contributes a "CustomFields" group to the shared
/// "admin" workspace, positioned near the System Settings group, carrying FIVE
/// children -- Fields, Field Groups, Option Sets, Entity Types, Value Types.
/// Four of those arrived in Wave 5 row 5.3's follow-up, because rows 5.2/5.4/5.5
/// had shipped their pages without ever adding the navigation; Option Sets
/// joined later for the same reason, its page having shipped screenless.
/// Every one of the five routes resolves to a real page under
/// src/app/(modules)/(workspace-custom-fields)/, and every Resource named below
/// is a resource this module actually seeds -- see CustomFieldsPermissionProvider
/// and CustomFieldOptionSetsPermissionProvider. Both halves matter: an item whose
/// route 404s is a dead link, and an item naming an unseeded resource is hidden
/// from everyone by GetAuthorizedNavigationQueryHandler and looks identical to a missing feature.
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
/// the admin workspace itself is not feature-gated, but GetAuthorizedNavigationQueryHandler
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
                    // Renamed from "CustomFields" to "Fields": the group above is already called
                    // CustomFields, so the old name rendered as "CustomFields > CustomFields". The
                    // seeder syncs by Slug, so this updates the label of the existing row rather than
                    // creating a second one -- and it leaves any admin-set override alone.
                    new(
                        Slug: "custom-fields",
                        NameEn: "Fields",
                        NameAr: "الحقول",
                        Route: "/custom-fields",
                        Icon: "FormInput",
                        SortOrder: 1,
                        Resource: "custom-fields"
                    ),
                    // ── Wave 5 rows 5.2, 5.4 and 5.5 shipped these three PAGES but never their menu
                    // entries, so they were reachable only through buttons on the Fields screen --
                    // undiscoverable, unbookmarkable from the nav, and invisible to the command
                    // palette. Added here as real siblings.
                    //
                    // Each carries the resource that actually gates its data, NOT a blanket
                    // "custom-fields": GetAuthorizedNavigationQueryHandler hides an item whose resource the caller
                    // lacks, so an over-broad resource would advertise a page that then 403s, and an
                    // under-broad one would hide a page the caller can legitimately use.
                    new(
                        Slug: "custom-field-groups",
                        NameEn: "Field Groups",
                        NameAr: "مجموعات الحقول",
                        Route: "/custom-fields/field-groups",
                        Icon: "Group",
                        SortOrder: 2,
                        Resource: "custom-field-groups"
                    ),
                    new(
                        Slug: "custom-field-option-sets",
                        NameEn: "Option Sets",
                        NameAr: "مجموعات الخيارات",
                        Route: "/custom-fields/option-sets",
                        Icon: "Layers",
                        SortOrder: 3,
                        Resource: "custom-field-option-sets"
                    ),
                    // Entity types and value types are both READ-ONLY catalogs served by the
                    // custom-fields endpoints (value types has no backend at all -- it is a static
                    // catalog), so "custom-fields" is the resource that genuinely gates them.
                    new(
                        Slug: "custom-field-entity-types",
                        NameEn: "Entity Types",
                        NameAr: "أنواع السجلات",
                        Route: "/custom-fields/entity-types",
                        Icon: "Boxes",
                        SortOrder: 4,
                        Resource: "custom-fields"
                    ),
                    new(
                        Slug: "custom-field-value-types",
                        NameEn: "Value Types",
                        NameAr: "أنواع القيم",
                        Route: "/custom-fields/value-types",
                        Icon: "ListTree",
                        SortOrder: 5,
                        Resource: "custom-fields"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
