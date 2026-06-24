using Entitlements.Application.Commands.Editions.UpdateEdition;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Entitlements.Application.DTOs;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Editions.UpdateEdition;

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
    // ── Category ──
    string? EditionCategoryId = null,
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
    // ── Stripe Connect per-edition commission override ──
    decimal? ConnectCommissionRate = null,
    // ── Self-Service Controls ──
    bool? IsSelfServiceEnabled = null,
    bool? IsContactSalesOnly = null
) : ICommand, IInvalidatesCache, IWebhookEmitter
{
    public byte[]? RowVersion { get; set; }

    public string[] CachePrefixesToInvalidate => ["Editions:"];
    public string WebhookEventType => "edition.updated";
}
