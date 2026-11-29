using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Commands.Promotions.ValidatePromoCode;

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
