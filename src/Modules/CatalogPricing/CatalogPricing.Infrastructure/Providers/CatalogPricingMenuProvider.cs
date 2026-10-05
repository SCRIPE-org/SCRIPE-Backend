using Core.Application.Abstractions.Seeding;

namespace CatalogPricing.Infrastructure.Providers;

/// <summary>
/// CatalogPricing module menu provider.
///
/// Contributes to the single shared "venue" workspace (Key: "venue") alongside
/// <c>FacilityOperationsMenuProvider</c> and <c>ResourceSchedulingBookingMenuProvider</c> — matches
/// their shipped Slice A/B precedent exactly (the generator's own default template declares an
/// isolated "catalog-pricing" workspace, which would fragment a single operator's venue surface
/// across two primary-rail entries; corrected here to the established convention). The
/// <c>WorkspaceSeeder</c> smart-syncs (upserts) by <c>Workspace.Key</c>, so multiple providers
/// declaring the identical "venue" definition is safe and expected.
///
/// The focused resource-pricing page is deliberately an operational configuration surface rather
/// than a generic catalog CRUD area. Server-side commands retain the stronger three-permission
/// configuration check; this menu resource controls only visibility.
/// </summary>
public sealed class CatalogPricingMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CatalogPricing";

    public WorkspaceDefinition Workspace => new(
        Key: "venue",
        NameEn: "Venue",
        NameAr: "المنشآت",
        Icon: "LayoutGrid",
        SortOrder: 30,
        ColorHue: 342,
        ColorChroma: 0.18,
        Type: WorkspaceType.Module,
        ContextScope: WorkspaceContextScope.TenantOnly,
        FeatureFlag: "CatalogPricing.Enabled",
        HomeRoute: "/venue"
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "venue-resource-pricing",
                NameEn: "Resource Pricing",
                NameAr: "تسعير الموارد",
                Icon: "BadgeDollarSign",
                Route: "/venue/pricing",
                Resource: "catalog-pricing.view-commercials",
                FeatureFlag: "CatalogPricing.Enabled",
                SortOrder: 70),
        }.AsReadOnly();
}
