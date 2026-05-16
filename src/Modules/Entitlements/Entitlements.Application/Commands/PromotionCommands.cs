using Core.Application.Abstractions;
using AstraFlow.Mediator;

using Core.Application.Common;
namespace Entitlements.Application.Commands;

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
) : IRequest<Result<string>>, IWebhookEmitter
{
    public string WebhookEventType => "promotion.created";
}

/// <summary>Update a promotion.</summary>
public sealed record UpdateEditionPromotionCommand(
    string PromotionId,
    string? Name,
    string? Description,
    bool? IsActive,
    DateTime? ValidUntil,
    int? MaxRedemptions
) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "promotion.updated";
}

/// <summary>Delete a promotion (soft delete).</summary>
public sealed record DeleteEditionPromotionCommand(string PromotionId) : IRequest<Result>, IWebhookEmitter
{
    public string WebhookEventType => "promotion.deleted";
}

/// <summary>Validate a promo code for an edition (check existence, validity, limits).</summary>
public sealed record ValidatePromoCodeCommand(string EditionId, string PromoCode)
    : IRequest<Result<PromoCodeValidationResult>>;

/// <summary>Result of promo code validation.</summary>
public sealed record PromoCodeValidationResult(
    bool IsValid,
    string? ErrorCode,
    string? ErrorMessage,
    string? PromotionName,
    string? DiscountType,
    decimal DiscountValue,
    string? DiscountCurrency,
    int DurationDays
);
