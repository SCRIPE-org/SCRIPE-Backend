using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat TenantSubscription list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class SubscriptionListMapModel
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string EditionId { get; set; } = string.Empty;
    public string EditionName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string ExpiryBehavior { get; set; } = string.Empty;
    public string? FallbackEditionName { get; set; }
    public bool IsDowngraded { get; set; }
    public string? DowngradedFromEditionName { get; set; }
    public string? DowngradedFromType { get; set; }
    public DateTime? DowngradedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Currency { get; set; } = string.Empty;
    public decimal BaseAmount { get; set; }
    public decimal AdjustmentAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalAmountUsd { get; set; }
    public decimal ExchangeRateToUsd { get; set; }
    public string? AppliedPromotionName { get; set; }
    public decimal PromotionDiscount { get; set; }
    public string RefundType { get; set; } = string.Empty;
    public decimal RefundAmount { get; set; }
    public DateTime? RefundedAt { get; set; }
    public string? RefundReason { get; set; }
    public string? GatewayCustomerId { get; set; }
    public string? GatewaySubscriptionId { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="TenantSubscription"/> list items.
/// </summary>
public sealed class SubscriptionListMapDto
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string EditionId { get; set; } = string.Empty;
    public string EditionName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDateTime)
    )]
    public DateTime StartDate { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityNullableDateTime)
    )]
    public DateTime? EndDate { get; set; }

    public string ExpiryBehavior { get; set; } = string.Empty;
    public string? FallbackEditionName { get; set; }
    public bool IsDowngraded { get; set; }
    public string? DowngradedFromEditionName { get; set; }
    public string? DowngradedFromType { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityNullableDateTime)
    )]
    public DateTime? DowngradedAt { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDateTime)
    )]
    public DateTime CreatedAt { get; set; }

    public string Currency { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal BaseAmount { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal AdjustmentAmount { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal TotalAmount { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal TotalAmountUsd { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal ExchangeRateToUsd { get; set; }

    public string? AppliedPromotionName { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal PromotionDiscount { get; set; }

    public string RefundType { get; set; } = string.Empty;

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityDecimal)
    )]
    public decimal RefundAmount { get; set; }

    [AstraValueConverter(
        typeof(SubscriptionListMaps),
        nameof(SubscriptionListMaps.IdentityNullableDateTime)
    )]
    public DateTime? RefundedAt { get; set; }

    public string? RefundReason { get; set; }
    public string? GatewayCustomerId { get; set; }
    public string? GatewaySubscriptionId { get; set; }
}

/// <summary>
/// Compile-time source-generated list mapper for <see cref="TenantSubscription"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class SubscriptionListMaps
{
    /// <summary>
    /// Maps a <see cref="SubscriptionListMapModel"/> to a <see cref="SubscriptionListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial SubscriptionListMapDto ToDto(this SubscriptionListMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for <see cref="decimal"/>.
    /// </summary>
    public static decimal IdentityDecimal(decimal value) => value;

    /// <summary>
    /// Converts a domain <see cref="TenantSubscription"/> entity into a flat <see cref="SubscriptionListMapModel"/>.
    /// </summary>
    public static SubscriptionListMapModel ToListModel(
        this TenantSubscription entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new SubscriptionListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            TenantId = ids.Encrypt(entity.TenantId),
            EditionId = ids.Encrypt(entity.EditionId),
            EditionName = entity.Edition?.Name ?? "[Deleted Edition]",
            Type = entity.Type.ToString(),
            Status = entity.Status.ToString(),
            StartDate = entity.StartDate,
            EndDate = entity.EndDate,
            ExpiryBehavior = entity.ExpiryBehavior.ToString(),
            FallbackEditionName =
                entity.Edition?.FallbackEdition != null
                    ? entity.Edition.FallbackEdition.Name
                    : null,
            IsDowngraded = entity.DowngradedFromEditionId.HasValue,
            DowngradedFromEditionName = entity.DowngradedFromEdition?.Name,
            DowngradedFromType = entity.DowngradedFromType?.ToString(),
            DowngradedAt = entity.DowngradedAt,
            CreatedAt = entity.CreatedAt,
            Currency = entity.Currency.ToString(),
            BaseAmount = entity.BaseAmount,
            AdjustmentAmount = entity.AdjustmentAmount,
            TotalAmount = entity.TotalAmount,
            TotalAmountUsd = entity.TotalAmountUsd,
            ExchangeRateToUsd = entity.ExchangeRateToUsd,
            AppliedPromotionName = entity.AppliedPromotionName,
            PromotionDiscount = entity.PromotionDiscount,
            RefundType = entity.RefundType.ToString(),
            RefundAmount = entity.RefundAmount,
            RefundedAt = entity.RefundedAt,
            RefundReason = entity.RefundReason,
            GatewayCustomerId = entity.GatewayCustomerId,
            GatewaySubscriptionId = entity.GatewaySubscriptionId,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="TenantSubscription"/> entity to <see cref="SubscriptionListResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static SubscriptionListResponse ToListResponse(
        this TenantSubscription entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToListModel(ids).ToDto();
        return new SubscriptionListResponse(
            dto.Id,
            dto.TenantId,
            dto.EditionId,
            dto.EditionName,
            dto.Type,
            dto.Status,
            dto.StartDate,
            dto.EndDate,
            dto.ExpiryBehavior,
            dto.FallbackEditionName,
            dto.IsDowngraded,
            dto.DowngradedFromEditionName,
            dto.DowngradedFromType,
            dto.DowngradedAt,
            dto.CreatedAt,
            dto.Currency,
            dto.BaseAmount,
            dto.AdjustmentAmount,
            dto.TotalAmount,
            dto.TotalAmountUsd,
            dto.ExchangeRateToUsd,
            dto.AppliedPromotionName,
            dto.PromotionDiscount,
            dto.RefundType,
            dto.RefundAmount,
            dto.RefundedAt,
            dto.RefundReason,
            dto.GatewayCustomerId,
            dto.GatewaySubscriptionId
        );
    }
}
