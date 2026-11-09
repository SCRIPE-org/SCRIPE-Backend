using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Entitlements.Application.Queries.Promotions.GetEditionPromotions;
using Entitlements.Domain.Interfaces;

namespace Entitlements.Application.Queries.Promotions.GetEditionPromotions;

/// <summary>Response DTO for edition promotions.</summary>
/// <summary>
/// Represents the EditionPromotionResponse type.
/// </summary>
public sealed record EditionPromotionResponse(
    string Id,
    string EditionId,
    string Name,
    string? Description,
    string Type,
    decimal DiscountValue,
    string? DiscountCurrency,
    int DurationDays,
    string? ApplicableCycle,
    bool RequiresCode,
    string? PromoCode,
    DateTime? ValidFrom,
    DateTime? ValidUntil,
    int? MaxRedemptions,
    int CurrentRedemptions,
    bool FirstTimeOnly,
    bool IsActive,
    DateTime CreatedAt
);
