using Core.Application.Abstractions;

namespace Entitlements.Application;

/// <summary>
/// Registers Entitlements' 7 entity types: the 5 tenant-owned Tier 2 plan/subscription
/// monetization entities (data a tenant creates and manages for its own end-users), plus
/// 2 platform-owned entities (onboarding questions, onboarding recommendation
/// rules -- platform user catalog data, not tenant business data). Not the platform-level
/// Tier 1 Edition/Feature catalog, which is platform infrastructure, not custom-fields-
/// eligible business data, and stays unregistered by design. Ships its own catalog per the
/// pattern CoreEntityTypeCatalog.cs documents for modules beyond the foundational three
/// (OrganizationCore/Contacts/Hrms).
/// </summary>
public sealed class EntitlementsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register(
            "entitlements.tenant-plan",
            "Entitlements",
            "Tenant Plan",
            "خطة المستأجر",
            "tenant_plans"
        );
        // hasFrontendScreen: false — registered since Phase 5, but no screen sets
        // entityTypeKey: "entitlements.tenant-plan-promotion" for custom fields
        // (verified 2026-08-15: only TenantPlanPromotionsController's own REST
        // routes and useTenantPlanPromotionsViewModel's own CRUD calls reference
        // tenant-plan-promotions; neither wires the customFields entityTypeKey).
        // Works over the values API today. Same pattern as tenant-payment-gateway
        // above.
        registry.Register(
            "entitlements.tenant-plan-promotion",
            "Entitlements",
            "Tenant Plan Promotion",
            "عرض ترويجي لخطة المستأجر",
            "tenant_plan_promotions",
            hasFrontendScreen: false
        );
        registry.Register(
            "entitlements.tenant-feature-definition",
            "Entitlements",
            "Tenant Feature Definition",
            "تعريف ميزة المستأجر",
            "tenant_feature_definitions"
        );
        registry.Register(
            "entitlements.customer-account-subscription",
            "Entitlements",
            "Customer Account Subscription",
            "اشتراك المستخدم",
            "customer_account_subscriptions"
        );
        // hasFrontendScreen: false — registered since Phase 5, but no screen was
        // ever found for it in the frontend sweep. Works over the values API today.
        registry.Register(
            "entitlements.tenant-payment-gateway",
            "Entitlements",
            "Tenant Payment Gateway",
            "بوابة دفع المستأجر",
            "tenant_payment_gateways",
            hasFrontendScreen: false
        );
        registry.Register(
            "entitlements.onboarding-question",
            "Entitlements",
            "Onboarding Question",
            "سؤال الإعداد",
            "onboarding_questions"
        );
        registry.Register(
            "entitlements.onboarding-rule",
            "Entitlements",
            "Onboarding Recommendation Rule",
            "قاعدة توصية الإعداد",
            "onboarding_rules"
        );
    }
}
