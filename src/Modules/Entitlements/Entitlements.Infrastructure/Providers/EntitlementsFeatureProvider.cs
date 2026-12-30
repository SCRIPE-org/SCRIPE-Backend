using Core.Application.Abstractions.Seeding;

namespace Entitlements.Infrastructure.Providers;

/// <summary>
/// Entitlements module feature provider.
///
/// Declares ONLY the feature definitions owned by the Entitlements module:
///   - Entitlements.*  — billing, subscriptions, editions, overrides, analytics
///
/// ⚠ Each module owns its own IModuleFeatureProvider:
///   Identity.*  / Tenancy.*  → IdentityFeatureProvider  (Identity.Infrastructure)
///   Compliance.*             → ComplianceFeatureProvider (Compliance.Infrastructure)
///   Plugins.*                → PluginsFeatureProvider    (Plugins.Infrastructure)
///   Marketplace.*            → MarketplaceFeatureProvider(Marketplace.Infrastructure)
///   Communication.*          → CommunicationFeatureProvider (Communication.Infrastructure)
///   Media.*                  → MediaFeatureProvider (Media.Infrastructure)
///
/// Discovered automatically by FeatureSeeder via IModuleFeatureProvider DI pattern.
/// Registered as Singleton in Entitlements.Infrastructure DependencyInjection.cs.
///
/// FeatureDefinition(Key, NameEn, NameAr, DescriptionEn?, DescriptionAr?, ValueType, DefaultValue, Category, SortOrder)
/// </summary>
public sealed class EntitlementsFeatureProvider : IModuleFeatureProvider
{
    public string ModuleName => "Entitlements";

    public IReadOnlyList<FeatureDefinition> GetFeatures() =>
        [
            // ═══════════════════════════════════════════════════════════════
            //  ENTITLEMENTS MODULE — Billing, Subscriptions, Editions
            // ═══════════════════════════════════════════════════════════════
            new(
                "Entitlements.Enabled",
                "Entitlements Module",
                "وحدة الاستحقاقات",
                "Enable entitlements management module",
                null,
                "Boolean",
                "false",
                "Modules",
                400
            ),
            new(
                "Entitlements.Features.Enabled",
                "Feature Management",
                "إدارة الميزات",
                "Enable feature catalog management",
                null,
                "Boolean",
                "false",
                "Modules",
                401
            ),
            new(
                "Entitlements.Editions.Enabled",
                "Edition Management",
                "إدارة الإصدارات",
                "Enable editions with feature bundles",
                null,
                "Boolean",
                "false",
                "Modules",
                402
            ),
            new(
                "Entitlements.Bundles.Enabled",
                "Bundle Management",
                "إدارة الحزم",
                "Enable permission bundle management",
                null,
                "Boolean",
                "false",
                "Modules",
                403
            ),
            new(
                "Entitlements.Subscriptions.Enabled",
                "Subscription Management",
                "إدارة الاشتراكات",
                "Enable tenant subscription management",
                null,
                "Boolean",
                "false",
                "Modules",
                404
            ),
            new(
                "Entitlements.Billing.Enabled",
                "Billing Management",
                "إدارة الفوترة",
                "Enable billing and invoice management",
                null,
                "Boolean",
                "false",
                "Modules",
                405
            ),
            new(
                "Entitlements.Billing.Export.Enabled",
                "Invoice Export",
                "تصدير الفواتير",
                "Allow exporting invoices as PDF or CSV",
                null,
                "Boolean",
                "false",
                "Modules",
                406
            ),
            new(
                "Entitlements.TenantOverrides.Enabled",
                "Feature Overrides",
                "تجاوزات الميزات",
                "Allow per-tenant feature override (custom deals)",
                null,
                "Boolean",
                "false",
                "Modules",
                407
            ),
            new(
                "Entitlements.TenantPlans.Enabled",
                "Tenant Plans",
                "خطط المستأجر",
                "Enable tenant subscription plan management",
                null,
                "Boolean",
                "false",
                "Modules",
                408
            ),
            new(
                "Entitlements.CustomerAccountSubscriptions.Enabled",
                "Customer Account Subscriptions",
                "اشتراكات المستخدمين",
                "Enable customer account subscription management for tenant plans",
                null,
                "Boolean",
                "false",
                "Modules",
                409
            ),
            new(
                "Entitlements.StripeConnect.Enabled",
                "Stripe Connect",
                "Stripe Connect",
                "Enable Stripe Connect account management",
                null,
                "Boolean",
                "false",
                "Modules",
                410
            ),
            new(
                "Entitlements.TenantStripeConnect.Enabled",
                "Tenant Stripe Connect",
                "Stripe Connect للمستأجر",
                "Enable tenant self-service Stripe Connect management",
                null,
                "Boolean",
                "false",
                "Modules",
                411
            ),
            new(
                "Entitlements.Commissions.Enabled",
                "Commission Management",
                "إدارة العمولات",
                "Enable commission tracking and management",
                null,
                "Boolean",
                "false",
                "Modules",
                412
            ),
            new(
                "Entitlements.Analytics.Enabled",
                "Revenue Analytics",
                "تحليلات الإيرادات",
                "Enable revenue analytics dashboards",
                null,
                "Boolean",
                "false",
                "Modules",
                413
            ),
            new(
                "Entitlements.TenantGateways.Enabled",
                "Tenant Payment Gateways",
                "بوابات دفع المستأجر",
                "Enable tenant self-service payment gateway configuration",
                null,
                "Boolean",
                "false",
                "Modules",
                414
            ),
            new(
                "Entitlements.TenantPlans.MaxPerTenant",
                "Max Tenant Plans",
                "الحد الأقصى لخطط المستأجر",
                "Maximum plans a tenant can create (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                415
            ),
            new(
                "Entitlements.CustomerAccountSubscriptions.MaxPerTenant",
                "Max Customer Account Subscriptions",
                "الحد الأقصى لاشتراكات المستخدمين",
                "Maximum customer account subscriptions per tenant (-1 = unlimited, 0 = none)",
                null,
                "Numeric",
                "0",
                "Quotas",
                416
            ),
            new(
                "Entitlements.OnboardingEngine.Enabled",
                "Onboarding Engine",
                "محرك الإعداد",
                "Enable the Intelligence Engine onboarding question and recommendation rule management",
                null,
                "Boolean",
                "false",
                "Modules",
                417
            ),
        ];
}
