using Core.Application.Abstractions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Services;

/// <summary>
/// Answers existence checks for the 8 Entitlements entity types registered in
/// <see cref="EntitlementsEntityTypeCatalog"/>. Tenant scoping is handled by
/// each repository's underlying DbContext (automatic EF query filter on the entity's
/// own <c>TenantId</c> column, same as every other read in this module) -- the
/// explicit <c>tenantId</c> parameter is accepted for interface consistency but the
/// ambient filter already does the real enforcement. Leads/OnboardingQuestion/
/// RecommendationRule are platform-owned (no TenantId column at all), so existence
/// there is a plain by-Id lookup with no tenant filter to rely on.
/// </summary>
public sealed class EntitlementsEntityExistenceChecker(
    ITenantPlanRepository tenantPlans,
    ITenantPlanPromotionRepository tenantPlanPromotions,
    ITenantFeatureDefinitionRepository tenantFeatureDefinitions,
    IUserSubscriptionRepository userSubscriptions,
    ITenantPaymentGatewayRepository tenantPaymentGateways,
    IPlatformLeadRepository leads,
    IOnboardingQuestionRepository onboardingQuestions,
    IRecommendationRuleRepository onboardingRules
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "entitlements.tenant-plan",
        "entitlements.tenant-plan-promotion",
        "entitlements.tenant-feature-definition",
        "entitlements.user-subscription",
        "entitlements.tenant-payment-gateway",
        "entitlements.lead",
        "entitlements.onboarding-question",
        "entitlements.onboarding-rule",
    ];

    public async Task<bool> ExistsAsync(string entityTypeKey, Guid entityId, Guid? tenantId, CancellationToken ct)
    {
        return entityTypeKey switch
        {
            "entitlements.tenant-plan" => await tenantPlans.GetByIdAsync(entityId, ct) is not null,
            "entitlements.tenant-plan-promotion" => await tenantPlanPromotions.GetByIdAsync(entityId, ct) is not null,
            "entitlements.tenant-feature-definition" => await tenantFeatureDefinitions.GetByIdAsync(entityId, ct) is not null,
            "entitlements.user-subscription" => await userSubscriptions.GetByIdAsync(entityId, ct) is not null,
            "entitlements.tenant-payment-gateway" => await tenantPaymentGateways.GetByIdAsync(entityId, ct) is not null,
            "entitlements.lead" => await leads.GetByIdAsync(entityId, ct) is not null,
            "entitlements.onboarding-question" => await onboardingQuestions.GetByIdAsync(entityId, ct) is not null,
            "entitlements.onboarding-rule" => await onboardingRules.GetByIdAsync(entityId, ct) is not null,
            _ => false,
        };
    }
}
