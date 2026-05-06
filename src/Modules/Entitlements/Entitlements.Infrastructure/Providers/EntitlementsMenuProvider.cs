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
/// </summary>
public sealed class EntitlementsMenuProvider : IModuleMenuProvider
{
    public string ModuleName => "Entitlements";

    public WorkspaceDefinition Workspace => new(
        Key: "admin",
        NameEn: "Administration",
        NameAr: "الإدارة",
        Icon: "ShieldCheck",
        SortOrder: 1,
        ColorHue: 270,
        ColorChroma: 0.22
    );

    public IReadOnlyList<MenuItemDefinition> GetMenuItems() =>
        new List<MenuItemDefinition>
        {
            // ═══════════════════════════════════════════════════
            //  GROUP: Entitlements
            // ═══════════════════════════════════════════════════
            new(
                Slug: "entitlements-group",
                NameEn: "Entitlements",
                NameAr: "الاستحقاقات",
                Icon: "Layers",
                SortOrder: 3,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "features", NameEn: "Features", NameAr: "الميزات",
                        Route: "/features", Icon: "Zap", SortOrder: 1, Resource: "features"),
                    new(Slug: "editions", NameEn: "Editions", NameAr: "الإصدارات",
                        Route: "/editions", Icon: "Star", SortOrder: 2, Resource: "editions"),
                    new(Slug: "subscriptions", NameEn: "Subscriptions", NameAr: "الاشتراكات",
                        Route: "/subscriptions", Icon: "CreditCard", SortOrder: 3,
                        Resource: "subscriptions"),
                    new(Slug: "revenue-analytics", NameEn: "Revenue Analytics",
                        NameAr: "تحليلات الإيرادات",
                        Route: "/revenue-analytics", Icon: "TrendingUp", SortOrder: 4,
                        Resource: "revenue_analytics"),
                    new(Slug: "stripe-connect", NameEn: "Stripe Connect", NameAr: "Stripe Connect",
                        Route: "/stripe-connect", Icon: "Plug", SortOrder: 5,
                        Resource: "stripe_connect"),
                    new(Slug: "commissions", NameEn: "Commissions", NameAr: "العمولات",
                        Route: "/commissions", Icon: "Percent", SortOrder: 6,
                        Resource: "commissions"),
                }.AsReadOnly()
            ),

            // ═══════════════════════════════════════════════════
            //  GROUP: Payments
            // ═══════════════════════════════════════════════════
            new(
                Slug: "payments-group",
                NameEn: "Payments",
                NameAr: "المدفوعات",
                Icon: "Wallet",
                SortOrder: 4,
                Children: new List<MenuItemDefinition>
                {
                    new(Slug: "invoices", NameEn: "Invoices", NameAr: "الفواتير",
                        Route: "/invoices", Icon: "FileText", SortOrder: 1, Resource: "invoices"),
                    new(Slug: "transactions", NameEn: "Transactions", NameAr: "المعاملات",
                        Route: "/transactions", Icon: "ArrowLeftRight", SortOrder: 2,
                        Resource: "transactions"),
                    new(Slug: "coupons", NameEn: "Coupons", NameAr: "القسائم",
                        Route: "/coupons", Icon: "Tag", SortOrder: 3, Resource: "coupons"),
                }.AsReadOnly()
            ),
        }.AsReadOnly();
}
