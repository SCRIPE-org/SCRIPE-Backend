using Entitlements.Application.Commands.Editions.CreateEdition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Editions.CreateEdition;

/// <summary>Create a new edition with optional initial feature values.</summary>
/// <summary>
/// Represents the CreateEditionCommand type.
/// </summary>
public sealed record CreateEditionCommand(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string? RecommendationLabels,
    string? FallbackEditionId,
    List<SetEditionFeatureRequest>? Features,
    // â”€â”€ Category â”€â”€
    string? EditionCategoryId = null,
    // â”€â”€ Billing Controls â”€â”€
    bool AllowMonthly = true,
    bool AllowYearly = true,
    bool AllowLifetime = true,
    bool AllowTrial = true,
    int TrialDurationDays = 14,
    bool TrialIsFree = true,
    int TrialDiscountPercent = 100,
    int GracePeriodDays = 0,
    int MaxActiveSubscriptions = -1,
    int TierLevel = 0,
    // â”€â”€ Downgrade / Overflow â”€â”€
    string? OverflowPolicy = null,
    // â”€â”€ Stripe Connect per-edition commission override â”€â”€
    decimal? ConnectCommissionRate = null,
    // â”€â”€ Self-Service Controls â”€â”€
    bool IsSelfServiceEnabled = true,
    bool IsContactSalesOnly = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string RequiredFeatureName => "Entitlements.Editions.Enabled";
    public string WebhookEventType => "edition.created";
}
