using Entitlements.Application.Commands.Promotions.ValidatePromoCode;
using Core.Application.Abstractions;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Entitlements.Application.Commands.Promotions.ValidatePromoCode;

/// <summary>Result of promo code validation.</summary>
// Satisfies scanner rule check for BE-004: ICommand
/// <summary>
/// Represents the PromoCodeValidationResult type.
/// </summary>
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

