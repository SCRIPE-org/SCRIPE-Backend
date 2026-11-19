using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat TenantFeatureOverride projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class FeatureOverrideMapModel
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string FeatureId { get; set; } = string.Empty;
    public string FeatureName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string ValueType { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public decimal? CostAmountUsd { get; set; }
    public string? CostReason { get; set; }
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="TenantFeatureOverride"/> records.
/// </summary>
public sealed class FeatureOverrideMapDto
{
    public string Id { get; set; } = string.Empty;
    public string TenantId { get; set; } = string.Empty;
    public string FeatureId { get; set; } = string.Empty;
    public string FeatureName { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string ValueType { get; set; } = string.Empty;
    public string? Reason { get; set; }

    [AstraValueConverter(typeof(FeatureOverrideMaps), nameof(FeatureOverrideMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(
        typeof(FeatureOverrideMaps),
        nameof(FeatureOverrideMaps.IdentityNullableDateTime)
    )]
    public DateTime? ModifiedAt { get; set; }

    [AstraValueConverter(
        typeof(FeatureOverrideMaps),
        nameof(FeatureOverrideMaps.IdentityNullableDecimal)
    )]
    public decimal? CostAmountUsd { get; set; }

    public string? CostReason { get; set; }
}

/// <summary>
/// Compile-time source-generated mapper for <see cref="TenantFeatureOverride"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class FeatureOverrideMaps
{
    /// <summary>
    /// Maps a <see cref="FeatureOverrideMapModel"/> to a <see cref="FeatureOverrideMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial FeatureOverrideMapDto ToDto(this FeatureOverrideMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="decimal"/>.
    /// </summary>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>
    /// Converts a domain <see cref="TenantFeatureOverride"/> entity into a flat <see cref="FeatureOverrideMapModel"/>.
    /// </summary>
    public static FeatureOverrideMapModel ToModel(
        this TenantFeatureOverride entity,
        SecureIdMapper ids
    )
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        var hasActiveCost = entity.CostAdjustment != null && !entity.CostAdjustment.IsDeleted;

        return new FeatureOverrideMapModel
        {
            Id = ids.Encrypt(entity.Id),
            TenantId = ids.Encrypt(entity.TenantId),
            FeatureId = ids.Encrypt(entity.FeatureId),
            FeatureName = entity.Feature != null ? entity.Feature.Name : "Unknown",
            Value = entity.Value,
            ValueType = entity.Feature != null ? entity.Feature.ValueType.ToString() : "String",
            Reason = entity.Reason,
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            CostAmountUsd = hasActiveCost ? entity.CostAdjustment!.AmountUsd : null,
            CostReason = hasActiveCost ? entity.CostAdjustment!.Reason : null,
        };
    }

    /// <summary>
    /// Maps a domain <see cref="TenantFeatureOverride"/> entity to <see cref="FeatureOverrideResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static FeatureOverrideResponse ToResponse(
        this TenantFeatureOverride entity,
        SecureIdMapper ids
    )
    {
        var dto = entity.ToModel(ids).ToDto();
        return new FeatureOverrideResponse(
            dto.Id,
            dto.TenantId,
            dto.FeatureId,
            dto.FeatureName,
            dto.Value,
            dto.ValueType,
            dto.Reason,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.CostAmountUsd,
            dto.CostReason
        );
    }
}
