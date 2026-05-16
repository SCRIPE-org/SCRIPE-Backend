using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands;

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
    // ── Self-Service Controls ──
    bool IsSelfServiceEnabled = true,
    bool IsContactSalesOnly = false
) : IRequest<Result<string>>, IInvalidatesCache, IRequireFeature, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string RequiredFeatureName => "Entitlements.Editions.Enabled";
    public string WebhookEventType => "edition.created";
}

/// <summary>Update an existing edition's metadata.</summary>
public sealed record UpdateEditionCommand(
    string Id,
    string Name,
    string? DisplayNameEn,
    string? DisplayNameAr,
    string? Description,
    string? Tagline,
    string? RecommendationLabels,
    string? FallbackEditionId,
    string? OverflowPolicy,
    // ── Billing Controls ──
    bool? AllowMonthly = null,
    bool? AllowYearly = null,
    bool? AllowLifetime = null,
    bool? AllowTrial = null,
    int? TrialDurationDays = null,
    bool? TrialIsFree = null,
    int? TrialDiscountPercent = null,
    int? GracePeriodDays = null,
    int? MaxActiveSubscriptions = null,
    int? TierLevel = null,
    // ── Self-Service Controls ──
    bool? IsSelfServiceEnabled = null,
    bool? IsContactSalesOnly = null
) : IRequest<Result>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.updated";
}

/// <summary>Set a feature value on an edition (add or update).</summary>
public sealed record SetEditionFeatureCommand(string EditionId, string FeatureId, string Value)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_changed";
}

/// <summary>Remove a feature value from an edition.</summary>
public sealed record RemoveEditionFeatureCommand(string EditionId, string FeatureId)
    : IRequest<Result>,
        IInvalidatesCache,
        IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:", "Features:"];
    public string WebhookEventType => "edition.feature_removed";
}

/// <summary>Delete an edition (soft delete).</summary>
public sealed record DeleteEditionCommand(string Id) : IRequest<Result>, IInvalidatesCache, IWebhookEmitter
{
    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.deleted";
}
