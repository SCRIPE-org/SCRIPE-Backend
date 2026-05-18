using Core.Application.Abstractions.Seeding;

namespace Marketplace.Infrastructure.Providers;

/// <summary>
/// Marketplace module menu provider.
///
/// Declares an isolated "marketplace" workspace. The workspace is dedicated to
/// marketplace-related navigation and appears as its own icon in the primary rail.
///
/// CONTEXT GATING:
/// The Marketplace serves both platform admins and tenant admins (vendors), so menu
/// items are split by context using RequiresPlatformContext / RequiresTenantContext:
///
///   PLATFORM ADMIN CONTEXT (RequiresPlatformContext = true):
///     - App Listings management  → Platform curates the store catalog
///     - Categories management    → Platform defines taxonomy
///     - Submission Review        → Platform approves/rejects submissions
///     - Developer Profiles       → Platform verifies developers
///     - App Reviews moderation   → Platform moderates reviews
///     - Purchases overview       → Platform has visibility over all transactions
///     - Developer Payouts        → Platform processes payout transfers
///
///   TENANT ADMIN CONTEXT (RequiresTenantContext = true):
///     - My Developer Profile     → Tenant registers as a marketplace vendor
///     - My Submissions           → Tenant tracks their own app submissions
///
/// FEATURE GATING:
///   - "Marketplace.Enabled"      → All platform-side items
///   - "Marketplace.SubmitApps"   → Tenant-side submission items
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
    ///
    /// PLATFORM groups: Marketplace Management, Developers, Financials
    ///   → Only visible in platform admin context (RequiresPlatformContext = true)
    ///
    /// TENANT groups: My Developer Profile, My Submissions
    ///   → Only visible when a tenant is selected (RequiresTenantContext = true)
    /// </summary>
    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════════════════════
            //  PLATFORM CONTEXT: Marketplace Management
            //  Visible only when operating as platform super-admin
            // ═══════════════════════════════════════════════════════════════════
            new(
                Slug: "marketplace-group",
                NameEn: "Marketplace",
                NameAr: "المتجر",
                Icon: "Store",
                SortOrder: 1,
                FeatureFlag: "Marketplace.Enabled",
                RequiresPlatformContext: true,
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
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "marketplace-categories",
                        NameEn: "Categories",
                        NameAr: "الفئات",
                        Icon: "Tag",
                        Route: "/marketplace/categories",
                        Resource: "applistings",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "marketplace-submissions",
                        NameEn: "Review Submissions",
                        NameAr: "مراجعة التقديمات",
                        Icon: "ClipboardCheck",
                        Route: "/marketplace/submissions",
                        Resource: "appsubmissions",
                        SortOrder: 3,
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════════════════════
            //  PLATFORM CONTEXT: Developers
            // ═══════════════════════════════════════════════════════════════════
            new(
                Slug: "marketplace-developers-group",
                NameEn: "Developers",
                NameAr: "المطورون",
                Icon: "Code",
                SortOrder: 2,
                FeatureFlag: "Marketplace.Enabled",
                RequiresPlatformContext: true,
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
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "marketplace-reviews",
                        NameEn: "App Reviews",
                        NameAr: "التقييمات",
                        Icon: "Star",
                        Route: "/marketplace/reviews",
                        Resource: "appreviews",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════════════════════
            //  PLATFORM CONTEXT: Financials
            // ═══════════════════════════════════════════════════════════════════
            new(
                Slug: "marketplace-financials-group",
                NameEn: "Financials",
                NameAr: "الشؤون المالية",
                Icon: "DollarSign",
                SortOrder: 3,
                FeatureFlag: "Marketplace.Enabled",
                RequiresPlatformContext: true,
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
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "marketplace-payouts",
                        NameEn: "Developer Payouts",
                        NameAr: "مدفوعات المطورين",
                        Icon: "Wallet",
                        Route: "/marketplace/payouts",
                        Resource: "developerpayouts",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.Enabled",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════════════════════
            //  TENANT CONTEXT: Vendor Portal
            //  Visible only when a tenant is selected — Enterprise vendors only
            // ═══════════════════════════════════════════════════════════════════
            new(
                Slug: "marketplace-vendor-group",
                NameEn: "Vendor Portal",
                NameAr: "بوابة البائع",
                Icon: "Briefcase",
                SortOrder: 4,
                FeatureFlag: "Marketplace.SubmitApps",
                RequiresTenantContext: true,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "marketplace-my-profile",
                        NameEn: "My Developer Profile",
                        NameAr: "ملفي كمطور",
                        Icon: "UserCircle",
                        Route: "/marketplace/my-profile",
                        Resource: "developerprofiles",
                        SortOrder: 1,
                        FeatureFlag: "Marketplace.SubmitApps",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "marketplace-my-submissions",
                        NameEn: "My Submissions",
                        NameAr: "تقديماتي",
                        Icon: "Upload",
                        Route: "/marketplace/my-submissions",
                        Resource: "appsubmissions",
                        SortOrder: 2,
                        FeatureFlag: "Marketplace.SubmitApps",
                        RequiresTenantContext: true
                    ),
                    new(
                        Slug: "marketplace-my-earnings",
                        NameEn: "My Earnings",
                        NameAr: "أرباحي",
                        Icon: "Wallet",
                        Route: "/marketplace/my-earnings",
                        Resource: "apppurchases",
                        SortOrder: 3,
                        FeatureFlag: "Marketplace.Monetization",
                        RequiresTenantContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
