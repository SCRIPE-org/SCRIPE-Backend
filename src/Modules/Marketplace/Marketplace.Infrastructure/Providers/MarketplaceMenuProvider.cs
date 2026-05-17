using Core.Application.Abstractions.Seeding;

namespace Marketplace.Infrastructure.Providers;

/// <summary>
/// Marketplace module menu provider.
///
/// Declares an isolated workspace for Marketplace in the NEXORA primary rail.
/// Each workspace gets its own secondary-rail navigation, fully isolated from
/// the admin workspace unless you set Workspace.Key = "admin".
///
/// WORKSPACE KEY: "marketplace"  |  SORT ORDER: 10
///
/// MENU SMART-SYNC: The MenuItemSeeder uses Slug as the natural sync key.
/// New items are inserted; existing items update metadata but preserve
/// admin-set overrides (IsSystem = false on the MenuItem entity).
///
/// FEATURE GATING: All items and groups carry FeatureFlag = "Marketplace.Enabled".
/// When the feature is off for a tenant edition the entire Marketplace workspace
/// disappears from navigation automatically — no custom rendering logic needed.
/// </summary>
public sealed class MarketplaceMenuProvider : IModuleMenuProvider
{
    /// <summary>Gets the module name used for menu item grouping and sync scoping.</summary>
    public string ModuleName => "Marketplace";

    /// <summary>
    /// Defines the Marketplace workspace for the primary navigation rail.
    /// Workspace key: "marketplace", sort order: 10, blue hue (220).
    /// </summary>
    public WorkspaceDefinition Workspace => new(
        Key: "marketplace",
        NameEn: "Marketplace",
        NameAr: "المتجر",
        Icon: "Store",
        SortOrder: 10,
        ColorHue: 220,
        ColorChroma: 0.18
    );

    /// <summary>
    /// Returns the complete menu structure for the Marketplace workspace.
    /// Groups: Marketplace Management (Listings, Categories, Submissions),
    /// Developers (Profiles, Reviews), Financials (Purchases, Payouts).
    /// All groups AND children carry FeatureFlag = "Marketplace.Enabled".
    /// </summary>
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Marketplace Management
            // ═══════════════════════════════════════════════════
            new(
                Slug: "marketplace-group",
                NameEn: "Marketplace",
                NameAr: "المتجر",
                Icon: "Store",
                SortOrder: 1,
                FeatureFlag: "Marketplace.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "marketplace-app-listings",
                        NameEn: "App Listings",
                        NameAr: "قائمة التطبيقات",
                        Icon: "LayoutGrid",
                        Route: "/marketplace/app-listings",
                        Resource: "applistings",
                        SortOrder: 1,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                    new(
                        Slug: "marketplace-categories",
                        NameEn: "Categories",
                        NameAr: "الفئات",
                        Icon: "Tag",
                        Route: "/marketplace/categories",
                        Resource: "applistings",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                    new(
                        Slug: "marketplace-submissions",
                        NameEn: "Submissions",
                        NameAr: "التقديمات",
                        Icon: "Upload",
                        Route: "/marketplace/submissions",
                        Resource: "appsubmissions",
                        SortOrder: 3,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP: Developers
            // ═══════════════════════════════════════════════════
            new(
                Slug: "marketplace-developers-group",
                NameEn: "Developers",
                NameAr: "المطورون",
                Icon: "Code",
                SortOrder: 2,
                FeatureFlag: "Marketplace.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "marketplace-developer-profiles",
                        NameEn: "Developer Profiles",
                        NameAr: "ملفات المطورين",
                        Icon: "UserCircle",
                        Route: "/marketplace/developer-profiles",
                        Resource: "developerprofiles",
                        SortOrder: 1,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                    new(
                        Slug: "marketplace-reviews",
                        NameEn: "App Reviews",
                        NameAr: "التقييمات",
                        Icon: "Star",
                        Route: "/marketplace/reviews",
                        Resource: "appreviews",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP: Financials
            // ═══════════════════════════════════════════════════
            new(
                Slug: "marketplace-financials-group",
                NameEn: "Financials",
                NameAr: "الشؤون المالية",
                Icon: "DollarSign",
                SortOrder: 3,
                FeatureFlag: "Marketplace.Enabled",
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "marketplace-purchases",
                        NameEn: "Purchases",
                        NameAr: "المشتريات",
                        Icon: "ShoppingCart",
                        Route: "/marketplace/purchases",
                        Resource: "apppurchases",
                        SortOrder: 1,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                    new(
                        Slug: "marketplace-payouts",
                        NameEn: "Developer Payouts",
                        NameAr: "مدفوعات المطورين",
                        Icon: "Wallet",
                        Route: "/marketplace/payouts",
                        Resource: "developerpayouts",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled"
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
