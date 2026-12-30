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
    ICustomerAccountSubscriptionRepository customerAccountSubscriptions,
    ITenantPaymentGatewayRepository tenantPaymentGateways,
    IOnboardingQuestionRepository onboardingQuestions,
    IRecommendationRuleRepository onboardingRules
) : IEntityExistenceChecker
{
    public IReadOnlyList<string> HandledKeys { get; } =
    [
        "entitlements.tenant-plan",
        "entitlements.tenant-plan-promotion",
        "entitlements.tenant-feature-definition",
        "entitlements.customer-account-subscription",
        "entitlements.tenant-payment-gateway",
        "entitlements.onboarding-question",
        "entitlements.onboarding-rule",
    ];

    public async Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        return entityTypeKey switch
        {
            "entitlements.tenant-plan" => await tenantPlans.GetByIdAsync(entityId, ct) is not null,
            "entitlements.tenant-plan-promotion" => await tenantPlanPromotions.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "entitlements.tenant-feature-definition" => await tenantFeatureDefinitions.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "entitlements.customer-account-subscription" => await customerAccountSubscriptions.GetByIdAsync(entityId, ct)
                is not null,
            "entitlements.tenant-payment-gateway" => await tenantPaymentGateways.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "entitlements.onboarding-question" => await onboardingQuestions.GetByIdAsync(
                entityId,
                ct
            )
                is not null,
            "entitlements.onboarding-rule" => await onboardingRules.GetByIdAsync(entityId, ct)
                is not null,
            _ => false,
        };
    }

    public async Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (entityIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        IReadOnlyList<Guid> found = entityTypeKey switch
        {
            "entitlements.tenant-plan" => (
                await tenantPlans.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "entitlements.tenant-plan-promotion" => (
                await tenantPlanPromotions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "entitlements.tenant-feature-definition" => (
                await tenantFeatureDefinitions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "entitlements.customer-account-subscription" => (
                await customerAccountSubscriptions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            // ITenantPaymentGatewayRepository does not derive from
            // IRepository<TEntity,TId> (hand-rolled interface), so it has no FindAsync to
            // translate into a single WHERE Id IN (...) query -- fall back to a SEQUENTIAL
            // per-id GetByIdAsync loop for this arm only. Still N round trips, but
            // never concurrent ones, so it does not reproduce the "second operation on this
            // context instance" bug this method exists to fix.
            "entitlements.tenant-payment-gateway" => await FindExistingSequentiallyAsync(
                entityIds,
                tenantPaymentGateways.GetByIdAsync,
                ct
            ),
            "entitlements.onboarding-question" => (
                await onboardingQuestions.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            "entitlements.onboarding-rule" => (
                await onboardingRules.FindAsync(e => entityIds.Contains(e.Id), ct)
            )
                .Select(e => e.Id)
                .ToList(),
            _ => [],
        };

        return found.ToHashSet();
    }

    private static async Task<List<Guid>> FindExistingSequentiallyAsync<T>(
        IReadOnlyCollection<Guid> entityIds,
        Func<Guid, CancellationToken, Task<T?>> getByIdAsync,
        CancellationToken ct
    )
        where T : class
    {
        var found = new List<Guid>(entityIds.Count);
        foreach (var id in entityIds)
        {
            if (await getByIdAsync(id, ct) is not null)
            {
                found.Add(id);
            }
        }
        return found;
    }
}
