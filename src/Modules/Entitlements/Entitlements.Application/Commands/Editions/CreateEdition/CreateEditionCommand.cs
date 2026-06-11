using Entitlements.Application.Commands.Editions.CreateEdition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.CreateEdition;

/// <summary>Create a new edition with optional initial feature values.</summary>
public sealed record CreateEditionCommand(
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string? RecommendationLabels,
    string? FallbackEditionId,
    List<SetEditionFeatureRequest>? Features,
    // ── Category ──
    string? EditionCategoryId = null,
    // ── Billing Controls ──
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
    // ── Downgrade / Overflow ──
    string? OverflowPolicy = null,
    // ── Stripe Connect per-edition commission override ──
    decimal? ConnectCommissionRate = null,
    // ── Self-Service Controls ──
    bool IsSelfServiceEnabled = true,
    bool IsContactSalesOnly = false
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string RequiredFeatureName => "Entitlements.Editions.Enabled";
    public string WebhookEventType => "edition.created";
}
