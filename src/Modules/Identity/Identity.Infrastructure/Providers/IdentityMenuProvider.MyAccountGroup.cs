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
            // No RequiresTenantContext on the group header; each of the 8 tenant-scoped
            // self-service billing, branding, and domain children below explicitly sets
            // RequiresTenantContext: true so MenuAccessEvaluator cascades accurately.
            // Personal profile/sessions/notifications live under /account/* (outside this group).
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
                    Slug: "customer-account-subscriptions",
                    NameEn: "Customer Account Subscriptions",
                    NameAr: "اشتراكات المستخدمين",
                    Route: "/entitlements/customer-account-subscriptions",
                    Icon: "UserCheck",
                    SortOrder: 8,
                    Resource: "customer_account_subscriptions",
                    FeatureFlag: "Entitlements.CustomerAccountSubscriptions.Enabled",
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
