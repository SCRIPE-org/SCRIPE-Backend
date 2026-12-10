using Core.Application.Abstractions.Seeding;

namespace CatalogPricing.Infrastructure.Providers;

/// <summary>
/// Sovereign workspace and navigation menu provider for the CatalogPricing module.
/// Contributes the standalone "catalog-pricing" module workspace while preserving Venue's own
/// operational commercial menu items inside <c>VenueMenuProvider</c>.
/// </summary>
public sealed class CatalogPricingMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "CatalogPricing";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "catalog-pricing",
            NameEn: "Catalog & Pricing",
            NameAr: "الكتالوج والتسعير",
            Icon: "Tag",
            SortOrder: 31,
            ColorHue: 28,
            ColorChroma: 0.16,
            Type: WorkspaceType.Module,
            ContextScope: WorkspaceContextScope.TenantOnly,
            FeatureFlag: "CatalogPricing.Enabled",
            HomeRoute: "/catalog-pricing"
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            new(
                Slug: "catalog-pricing-group-commercial",
                NameEn: "Catalog & Pricing",
                NameAr: "الكتالوج والتسعير",
                Icon: "Tag",
                Route: null,
                SortOrder: 10,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "catalog-pricing-overview",
                        NameEn: "Overview",
                        NameAr: "نظرة عامة",
                        Route: "/catalog-pricing",
                        Icon: "LayoutDashboard",
                        Resource: "catalog-pricing.view-commercials",
                        SortOrder: 1
                    ),
                    new(
                        Slug: "catalog-pricing-offerings",
                        NameEn: "Offerings",
                        NameAr: "العروض",
                        Route: "/catalog-pricing/offerings",
                        Icon: "Package",
                        Resource: "catalog-pricing.view-commercials",
                        SortOrder: 2
                    ),
                    new(
                        Slug: "catalog-pricing-quotes",
                        NameEn: "Price Quotes",
                        NameAr: "عروض الأسعار",
                        Route: "/catalog-pricing/quotes",
                        Icon: "Calculator",
                        Resource: "catalog-pricing.calculate-quote",
                        SortOrder: 3
                    ),
                }
            ),
        };
}
