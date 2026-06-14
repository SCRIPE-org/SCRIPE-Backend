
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
            PlatformHomeRoute: "/entitlements/billing-dashboard" // Platform context: revenue dashboard
        );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP 3: Entitlements
            // ═══════════════════════════════════════════════════
            new(
                Slug: "entitlements-group",
                NameEn: "Entitlements",
                NameAr: "الاستحقاقات",
                Icon: "Crown",
                SortOrder: 3,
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
                    // Slug "subscriptions-overview" matches the old seeder slug exactly
                    new(
                        Slug: "subscriptions-overview",
                        NameEn: "Subscriptions",
                        NameAr: "الاشتراكات",
                        Route: "/entitlements/subscriptions",
                        Icon: "CreditCard",
                        SortOrder: 4,
                        Resource: "subscriptions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "invoices",
                        NameEn: "Invoices",
                        NameAr: "الفواتير",
                        Route: "/entitlements/invoices",
                        Icon: "Receipt",
                        SortOrder: 5,
                        Resource: "invoices"
                    ),
                    new(
                        Slug: "billing-dashboard",
                        NameEn: "Revenue Dashboard",
                        NameAr: "لوحة الإيرادات",
                        Route: "/entitlements/billing-dashboard",
                        Icon: "DollarSign",
                        SortOrder: 6,
                        Resource: "billing",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "revenue-analytics",
                        NameEn: "Revenue Analytics",
                        NameAr: "تحليلات الإيرادات",
                        Route: "/entitlements/analytics",
                        Icon: "LineChart",
                        SortOrder: 7,
                        Resource: "revenue_analytics",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 4: Payments
            // ═══════════════════════════════════════════════════
            new(
                Slug: "payments-group",
                NameEn: "Payments",
                NameAr: "عمليات الدفع",
                Icon: "CreditCard",
                SortOrder: 4,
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
                        Slug: "stripe-connect",
                        NameEn: "Stripe Connect",
                        NameAr: "Stripe Connect",
                        Route: "/entitlements/stripe-connect",
                        Icon: "CreditCard",
                        SortOrder: 2,
                        Resource: "stripe_connect",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "platform-stripe",
                        NameEn: "Stripe Account",
                        NameAr: "حساب Stripe",
                        Route: "/entitlements/platform-stripe",
                        Icon: "Wallet",
                        SortOrder: 3,
                        Resource: "platform_stripe",
                        RequiresPlatformContext: true
                    ),
                    // Slug "commissions-dashboard" matches old seeder slug exactly
                    new(
                        Slug: "commissions-dashboard",
                        NameEn: "Commissions",
                        NameAr: "العمولات",
                        Route: "/entitlements/commissions",
                        Icon: "BarChart3",
                        SortOrder: 4,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "commission-ledger",
                        NameEn: "Commission Ledger",
                        NameAr: "سجل العمولات",
                        Route: "/entitlements/commission-ledger",
                        Icon: "ScrollText",
                        SortOrder: 5,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                    new(
                        Slug: "commission-invoices",
                        NameEn: "Commission Invoices",
                        NameAr: "فواتير العمولات",
                        Route: "/entitlements/commission-invoices",
                        Icon: "Receipt",
                        SortOrder: 6,
                        Resource: "commissions",
                        RequiresPlatformContext: true
                    ),
                    // ── 7. Payment Hub ───────────────────────────────────────
                    // Central hub for all payment config (gateway + Stripe + connect)
                    new(
                        Slug: "payment-hub",
                        NameEn: "Payment Hub",
                        NameAr: "مركز الدفع",
                        Route: "/entitlements/payment-hub",
                        Icon: "Landmark",
                        SortOrder: 7,
                        Resource: "payment_gateways",
                        RequiresPlatformContext: true
                    ),
                }.AsReadOnly()
            ),
            // ═══════════════════════════════════════════════════
            //  GROUP 5: Sales CRM
            //  Platform-only: leads pipeline, contact sales management.
            //  Route must match the Next.js page at:
            //    src/app/(modules)/(entitlements)/entitlements/leads/page.tsx
            // ═══════════════════════════════════════════════════
            new(
                Slug: "sales-crm-group",
                NameEn: "Sales CRM",
                NameAr: "إدارة المبيعات",
                Icon: "Users2",
                SortOrder: 5,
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
            //  GROUP 6: Onboarding & Plans
            //  Platform-only: Intelligence Engine question and rule management.
            // ═══════════════════════════════════════════════════
            new(
                Slug: "onboarding-group",
                NameEn: "Onboarding & Plans",
                NameAr: "الإعداد والخطط",
                Icon: "Sparkles",
                SortOrder: 6,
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
