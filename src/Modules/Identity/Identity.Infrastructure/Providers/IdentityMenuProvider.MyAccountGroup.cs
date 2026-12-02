using Core.Application.Abstractions.Seeding;

namespace Identity.Infrastructure.Persistence.Seeding;

/// <summary>
/// Personal My-Account workspace navigation group and child menu items.
/// </summary>
public sealed partial class IdentityMenuProvider
{
    private static MenuItemDefinition GetMyAccountGroup() =>
        // ═══════════════════════════════════════════════════
        //  GROUP 8: My Account (Tenant Self-Service)
        // ═══════════════════════════════════════════════════
        new(
            Slug: "my-account-group",
            NameEn: "My Account",
            NameAr: "حسابي",
            Icon: "Wallet",
            SortOrder: 8,
            // No RequiresTenantContext here (deliberately, not an oversight): every
            // admin -- tenant or platform, no tenant context or drilled-in -- has their
            // own profile/sessions/notifications to manage. The 8 genuinely tenant-only
            // billing self-service children below (my-stripe-account, tenant-plans, etc.)
            // are each individually flagged RequiresTenantContext, so removing it from
            // this group header only changes visibility for profile/my-sessions/
            // notifications, which had no flag of their own and relied entirely on the
            // parent's (until now, this made them wrongly invisible to a SuperAdmin
            // with no tenant context, AND created a menu-tree-vs-route-list divergence
            // since the flat route handler doesn't cascade a parent's flag to children).
            Children: new List<MenuItemDefinition>
            {
                new(
                    Slug: "my-stripe-account",
                    NameEn: "My Payment Account",
                    NameAr: "حساب الدفع الخاص بي",
                    Route: "/my-stripe-account",
                    Icon: "Landmark",
                    SortOrder: 5,
                    Resource: "tenant_stripe_connect",
                    FeatureFlag: "Entitlements.TenantStripeConnect.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "my-payment-methods",
                    NameEn: "Payment Methods",
                    NameAr: "طرق الدفع",
                    Route: "/my-payment-methods",
                    Icon: "Wallet",
                    SortOrder: 6,
                    Resource: "tenant_payment_gateways",
                    FeatureFlag: "Entitlements.TenantGateways.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "tenant-plans",
                    NameEn: "Tenant Plans",
                    NameAr: "خطط المستأجر",
                    Route: "/entitlements/tenant-plans",
                    Icon: "LayoutList",
                    SortOrder: 7,
                    Resource: "tenant_plans",
                    FeatureFlag: "Entitlements.TenantPlans.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "user-subscriptions",
                    NameEn: "User Subscriptions",
                    NameAr: "اشتراكات المستخدمين",
                    Route: "/entitlements/user-subscriptions",
                    Icon: "UserCheck",
                    SortOrder: 8,
                    Resource: "user_subscriptions",
                    FeatureFlag: "Entitlements.UserSubscriptions.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "tenant-feature-definitions",
                    NameEn: "Feature Definitions",
                    NameAr: "تعريفات الميزات",
                    Route: "/entitlements/tenant-feature-definitions",
                    Icon: "ToggleRight",
                    SortOrder: 9,
                    Resource: "tenant_feature_definitions",
                    FeatureFlag: "Entitlements.TenantPlans.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "payouts",
                    NameEn: "Payouts",
                    NameAr: "المدفوعات",
                    Route: "/entitlements/payouts",
                    Icon: "Landmark",
                    SortOrder: 10,
                    Resource: "tenant_stripe_connect.view",
                    FeatureFlag: "Entitlements.TenantStripeConnect.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "tenant-settings",
                    NameEn: "Tenant Settings",
                    NameAr: "إعدادات المستأجر",
                    Route: "/customization/branding",
                    Icon: "Building",
                    SortOrder: 11,
                    Resource: "tenant_settings",
                    FeatureFlag: "Tenancy.Settings.Enabled",
                    RequiresTenantContext: true
                ),
                new(
                    Slug: "tenant-domains",
                    NameEn: "Domains",
                    NameAr: "النطاقات",
                    Route: "/domains",
                    Icon: "Globe",
                    SortOrder: 12,
                    Resource: "tenants",
                    RequiresTenantContext: true
                ),
            }.AsReadOnly()
        );
}
