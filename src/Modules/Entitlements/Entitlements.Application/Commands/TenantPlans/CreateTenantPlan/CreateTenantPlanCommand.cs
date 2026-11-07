using Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.TenantPlans.CreateTenantPlan;

/// <summary>Create a new tenant plan with optional features and pricing.</summary>
/// <summary>
/// Represents the CreateTenantPlanCommand type.
/// </summary>
public sealed record CreateTenantPlanCommand(
    string TenantId,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    bool IsPublic,
    string? BadgeText,
    string? Color,
    string? IconName,
    int? MaxSubscribers,
    int MaxUsers,
    bool AllowMonthly,
    bool AllowYearly,
    bool AllowLifetime,
    bool AllowTrial,
    bool IsSelfServiceEnabled,
    bool IsContactSalesOnly,
    int TrialDays,
    int GracePeriodDays,
    string? FallbackPlanId,
    int TierLevel,
    int SortOrder,
    IReadOnlyList<UpsertTenantPlanFeatureRequest>? Features,
    IReadOnlyList<UpsertTenantPlanPriceRequest>? Prices
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["TenantPlans:"];
    public string RequiredFeatureName => "Entitlements.TenantPlans.Enabled";
    public string WebhookEventType => "tenant_plan.created";
}
