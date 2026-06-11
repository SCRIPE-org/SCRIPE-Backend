using Entitlements.Application.Commands.Promotions.CreateEditionPromotion;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Promotions.CreateEditionPromotion;

/// <summary>Create a new promotion for an edition.</summary>
public sealed record CreateEditionPromotionCommand(
    string EditionId,
    string Name,
    string? Description,
    string Type, // "Percentage" or "FixedAmount"
    decimal DiscountValue,
    string? DiscountCurrency, // Required for FixedAmount
    int DurationDays,
    string? ApplicableCycle, // "Monthly", "Yearly", etc. or null for all
    string? PromoCode,
    bool RequiresCode,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int? MaxRedemptions,
    bool FirstTimeOnly
) : ICommand<string>, IWebhookEmitter
{
    public string WebhookEventType => "promotion.created";
}
