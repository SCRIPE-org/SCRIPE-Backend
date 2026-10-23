
using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Entitlements module menu provider.
///
/// Declares the "billing" workspace — the primary billing, plans, payments,
/// and revenue management workspace shown in the Nexus primary rail.
///
/// WORKSPACE KEY: "billing"  |  SORT ORDER: 3
/// COLOR: OKLCH hue 270 (violet)
///
/// SLUG CANON: Slugs here are the stable natural keys used for smart-sync.
/// They MUST match the slugs in MenuItemSeeder so that the upsert is idempotent.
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
            ContextScope: WorkspaceContextScope.PlatformOnly,
            HomeRoute: "/entitlements/billing-hub",             // Platform-only workspace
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
                Icon: "CircleDollarSign",
                SortOrder: 1,
                Children: new List<MenuItemDefinition>
                {
                    new(
                        Slug: "billing-hub",
                        NameEn: "Billing Hub",
                        NameAr: "مركز الفوترة والخطط",
                        Route: "/entitlements/billing-hub",
                        Icon: "LayoutDashboard",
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
                        Resource: "invoices",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "revenue-analytics",
                        NameEn: "Revenue Analytics",
                        NameAr: "تحليلات الإيرادات",
                        Route: "/entitlements/analytics",
                        Icon: "TrendingUp",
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
                Icon: "Package",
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
                        Icon: "WalletCards",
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
                        Icon: "BadgePercent",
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
                        Icon: "ReceiptText",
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
                Icon: "Target",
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
                Icon: "Rocket",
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
