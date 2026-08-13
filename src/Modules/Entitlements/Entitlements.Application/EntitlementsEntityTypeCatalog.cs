using Core.Application.Abstractions;

namespace Entitlements.Application;

/// <summary>
/// Registers Entitlements' 4 tenant-owned entity types (Tier 2 plan/subscription
/// monetization data a tenant creates and manages for its own end-users -- not the
/// platform-level Tier 1 Edition/Feature catalog, which is platform infrastructure,
/// not tenant-owned business data, and stays unregistered by design). Ships its own
/// catalog per the pattern CoreEntityTypeCatalog.cs documents for modules beyond the
/// foundational three (OrganizationCore/PartyKernel/Hrms).
/// </summary>
public sealed class EntitlementsEntityTypeCatalog : IEntityTypeCatalog
{
    public void Register(IEntityTypeRegistry registry)
    {
        registry.Register("entitlements.tenant-plan", "Entitlements", "Tenant Plan", "خطة المستأجر", "tenant_plans");
        registry.Register("entitlements.tenant-feature-definition", "Entitlements", "Tenant Feature Definition", "تعريف ميزة المستأجر", "tenant_feature_definitions");
        registry.Register("entitlements.user-subscription", "Entitlements", "User Subscription", "اشتراك المستخدم", "user_subscriptions");
        registry.Register("entitlements.tenant-payment-gateway", "Entitlements", "Tenant Payment Gateway", "بوابة دفع المستأجر", "tenant_payment_gateways");
    }
}
