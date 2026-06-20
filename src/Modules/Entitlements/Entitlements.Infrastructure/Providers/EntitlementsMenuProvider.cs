
using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Entitlements module menu provider.
///
/// Contributes Entitlements-specific navigation groups to the "admin" workspace.
/// The WorkspaceSeeder de-duplicates by Key, so sharing Key = "admin" with
/// Identity and Compliance is safe.
///
/// WORKSPACE KEY: "admin"  |  GROUP SORT ORDERS: 3 (Entitlements), 4 (Payments)
///
/// SLUG CANON: Slugs here are the stable natural keys used for smart-sync.
/// They MUST match the slugs in MenuItemSeeder.SeedIfEmptyAsync (the fallback)
/// so that the upsert is idempotent regardless of which path runs.
/// </summary>
public sealed class EntitlementsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Entitlements";

    public WorkspaceDefinition Workspace =>
        new(
            Key: "billing",
            NameEn: "Billing & Entitlements",
            NameAr: "الفواتير والاستحقاقات",
            Icon: "CreditCard",
            SortOrder: 3,
            ColorHue: 270,
            ColorChroma: 0.22,
            HomeRoute: "/entitlements/invoices",             // Tenant context: only invoices visible
            PlatformHomeRoute: "/entitlements/billing-hub" // Platform context: billing hub
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP 1: Billing & Revenue
            // ═══════════════════════════════════════════════════
            new(
                Slug: "entitlements-group",
                NameEn: "Billing & Revenue",
                NameAr: "الفواتير والإيرادات",
                Icon: "CreditCard",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "billing-hub",
                        NameEn: "Billing Hub",
                        NameAr: "مركز الفوترة والخطط",
                        Route: "/entitlements/billing-hub",
                        Icon: "DollarSign",
                        SortOrder: 1,
                        Resource: "billing",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "invoices",
                        NameEn: "Invoices",
                        NameAr: "الفواتير",
                        Route: "/entitlements/invoices",
                        Icon: "Receipt",
                        SortOrder: 2,
                        Resource: "invoices"
                    ),
                    new(
                        Slug: "revenue-analytics",
                        NameEn: "Revenue Analytics",
                        NameAr: "تحليلات الإيرادات",
                        Route: "/entitlements/analytics",
                        Icon: "LineChart",
                        SortOrder: 3,
                        Resource: "revenue_analytics",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 2: Plans & Features
            // ═══════════════════════════════════════════════════
            new(
                Slug: "plans-features-group",
                NameEn: "Plans & Features",
                NameAr: "الخطط والميزات",
                Icon: "Crown",
                SortOrder: 2,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "editions",
                        NameEn: "Editions",
                        NameAr: "الإصدارات",
                        Route: "/entitlements/editions",
                        Icon: "Crown",
                        SortOrder: 1,
                        Resource: "editions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "edition-categories",
                        NameEn: "Edition Categories",
                        NameAr: "فئات الإصدارات",
                        Route: "/entitlements/edition-categories",
                        Icon: "Tags",
                        SortOrder: 2,
                        Resource: "editions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "features",
                        NameEn: "Features",
                        NameAr: "الميزات",
                        Route: "/entitlements/features",
                        Icon: "ToggleRight",
                        SortOrder: 3,
                        Resource: "features",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 3: Payments
            // ═══════════════════════════════════════════════════
            new(
                Slug: "payments-group",
                NameEn: "Payments",
                NameAr: "عمليات الدفع",
                Icon: "CreditCard",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "payment-gateways",
                        NameEn: "Payment Gateways",
                        NameAr: "بوابات الدفع",
                        Route: "/payment-gateways",
                        Icon: "CreditCard",
                        SortOrder: 1,
                        Resource: "payment_gateways",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "platform-stripe",
                        NameEn: "Stripe Account",
                        NameAr: "حساب Stripe",
                        Route: "/entitlements/platform-stripe",
                        Icon: "Wallet",
                        SortOrder: 2,
                        Resource: "platform_stripe",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "commissions-dashboard",
                        NameEn: "Commissions",
                        NameAr: "العمولات",
                        Route: "/entitlements/commissions",
                        Icon: "BarChart3",
                        SortOrder: 3,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "commission-ledger",
                        NameEn: "Commission Ledger",
                        NameAr: "سجل العمولات",
                        Route: "/entitlements/commission-ledger",
                        Icon: "ScrollText",
                        SortOrder: 4,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "commission-invoices",
                        NameEn: "Commission Invoices",
                        NameAr: "فواتير العمولات",
                        Route: "/entitlements/commission-invoices",
                        Icon: "Receipt",
                        SortOrder: 5,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 4: Sales CRM
            // ═══════════════════════════════════════════════════
            new(
                Slug: "sales-crm-group",
                NameEn: "Sales CRM",
                NameAr: "إدارة المبيعات",
                Icon: "Users2",
                SortOrder: 4,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "leads",
                        NameEn: "Leads",
                        NameAr: "العملاء المحتملون",
                        Route: "/entitlements/leads",
                        Icon: "UserPlus",
                        SortOrder: 1,
                        Resource: "leads",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 5: Onboarding & Setup
            // ═══════════════════════════════════════════════════
            new(
                Slug: "onboarding-group",
                NameEn: "Onboarding & Setup",
                NameAr: "الإعداد والتثبيت",
                Icon: "Sparkles",
                SortOrder: 5,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "onboarding-questions",
                        NameEn: "Onboarding Questions",
                        NameAr: "أسئلة الإعداد",
                        Route: "/entitlements/onboarding/questions",
                        Icon: "MessageCircleQuestion",
                        SortOrder: 1,
                        Resource: "onboarding_questions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "recommendation-rules",
                        NameEn: "Recommendation Rules",
                        NameAr: "قواعد التوصية",
                        Route: "/entitlements/onboarding/rules",
                        Icon: "Wand2",
                        SortOrder: 2,
                        Resource: "onboarding_rules",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
