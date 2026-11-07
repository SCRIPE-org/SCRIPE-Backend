using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Idempotency;

namespace Entitlements.Application.Commands.Promotions.CreateEditionPromotion;

/// <summary>Create a new promotion for an edition.</summary>
/// <summary>
/// Represents the CreateEditionPromotionCommand type.
/// </summary>
public sealed record CreateEditionPromotionCommand(
    string EditionId,
    string Name,
    string? Description,
    string Type, // "Percentage" or "FixedAmount"
    decimal DiscountValue,
    string? DiscountCurrency, // Required for FixedAmount
    /// <summary>How long the discount lasts. Defaults to "Once" if omitted.</summary>
    string? DurationType,     // "Once" | "Forever" | "Months" — maps to PromotionDurationType
    /// <summary>Required when DurationType="Months". Number of months the discount repeats.</summary>
    int? DurationMonths,
    int DurationDays,         // Legacy — kept for backward compatibility; ignored when DurationType is set
    string? ApplicableCycle, // "Monthly", "Yearly", etc. or null for all
    string? PromoCode,
    bool RequiresCode,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int? MaxRedemptions,
    bool FirstTimeOnly
) : ICommand<string>, IWebhookEmitter, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string WebhookEventType => "promotion.created";
}
