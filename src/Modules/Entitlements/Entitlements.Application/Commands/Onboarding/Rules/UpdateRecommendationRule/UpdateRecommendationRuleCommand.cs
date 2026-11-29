using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Onboarding.Rules.UpdateRecommendationRule;

/// <summary>
/// Command payload record used to execute state changes for update recommendation rule command.
/// Contains fields such as Id, Name, EditionCategoryId, ConditionJson.
/// </summary>
/// <remarks>
/// FLS write-path enforcement resource key -- matches the "onboardingrules" key
/// <c>RestrictedFieldsAuthorizationFilter</c> derives from <c>OnboardingRulesController</c>
/// (lowercased controller name minus the "Controller" suffix; no <c>[Resource]</c> override).
/// Guards <c>Name</c>, <c>ReasonEn</c>, <c>ReasonAr</c> -- all three are mandatory, non-nullable
/// fields <c>UpdateRecommendationRuleCommandHandler</c> always assigns unconditionally, so for
/// these the per-property check degenerates to "reject once restricted" -- the same effect as a
/// blanket check, but precise for the command's other (unrestricted) fields.
/// </remarks>
/// <summary>
/// Represents the UpdateRecommendationRuleCommand type.
/// </summary>
public sealed record UpdateRecommendationRuleCommand(
    string Id,
    string Name,
    string? EditionCategoryId,
    string ConditionJson,
    int? RecommendedTierLevel,
    int ScoreBonus,
    string ReasonEn,
    string ReasonAr,
    int Priority
) : ICommand, IInvalidatesCache, IWebhookEmitter, IHasRestrictableFields, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["RecommendationRules:"];
    public string WebhookEventType => "recommendation_rule.updated";

    public string RestrictableResource => "onboardingrules";
}
