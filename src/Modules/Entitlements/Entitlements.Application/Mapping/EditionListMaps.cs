using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat Edition list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class EditionListMapModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DisplayNameEn { get; set; }
    public string? DisplayNameAr { get; set; }
    public string? Tagline { get; set; }
    public string? RecommendationLabels { get; set; }
    public bool IsSystem { get; set; }
    public bool IsRetired { get; set; }
    public string? FallbackEditionName { get; set; }
    public int FeatureCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public decimal? BaseMonthlyPriceUsd { get; set; }
    public string? EditionCategoryId { get; set; }
    public string? Category { get; set; }
    public bool AllowMonthly { get; set; }
    public bool AllowYearly { get; set; }
    public bool AllowLifetime { get; set; }
    public bool AllowTrial { get; set; }
    public int TierLevel { get; set; }
    public int MaxActiveSubscriptions { get; set; }
    public bool IsSelfServiceEnabled { get; set; }
    public bool IsContactSalesOnly { get; set; }
    public bool IsFree { get; set; }
    public string Scope { get; set; } = "Commercial";
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Edition"/> list items.
/// </summary>
public sealed class EditionListMapDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DisplayNameEn { get; set; }
    public string? DisplayNameAr { get; set; }
    public string? Tagline { get; set; }
    public string? RecommendationLabels { get; set; }
    public bool IsSystem { get; set; }
    public bool IsRetired { get; set; }
    public string? FallbackEditionName { get; set; }
    public int FeatureCount { get; set; }

    [AstraValueConverter(typeof(EditionListMaps), nameof(EditionListMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(EditionListMaps), nameof(EditionListMaps.IdentityNullableDecimal))]
    public decimal? BaseMonthlyPriceUsd { get; set; }

    public string? EditionCategoryId { get; set; }
    public string? Category { get; set; }
    public bool AllowMonthly { get; set; }
    public bool AllowYearly { get; set; }
    public bool AllowLifetime { get; set; }
    public bool AllowTrial { get; set; }
    public int TierLevel { get; set; }
    public int MaxActiveSubscriptions { get; set; }
    public bool IsSelfServiceEnabled { get; set; }
    public bool IsContactSalesOnly { get; set; }
    public bool IsFree { get; set; }
    public string Scope { get; set; } = "Commercial";
}

/// <summary>
/// Compile-time source-generated list mapper for <see cref="Edition"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class EditionListMaps
{
    /// <summary>
    /// Maps an <see cref="EditionListMapModel"/> to an <see cref="EditionListMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial EditionListMapDto ToDto(this EditionListMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="decimal"/>.
    /// </summary>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Edition"/> entity into a flat <see cref="EditionListMapModel"/>.
    /// </summary>
    public static EditionListMapModel ToListModel(this Edition entity, SecureIdMapper ids)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);

        return new EditionListMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            DisplayNameEn = entity.DisplayNameEn,
            DisplayNameAr = entity.DisplayNameAr,
            Tagline = entity.Tagline,
            RecommendationLabels = entity.RecommendationLabels,
            IsSystem = entity.IsSystem,
            IsRetired = entity.IsRetired,
            FallbackEditionName =
                entity.FallbackEdition != null ? entity.FallbackEdition.Name : null,
            FeatureCount =
                entity.Features != null
                    ? entity.Features.Count(ef =>
                        !ef.IsDeleted
                        && !string.IsNullOrWhiteSpace(ef.Value)
                        && ef.Value != "false"
                        && ef.Value != "0"
                    )
                    : 0,
            CreatedAt = entity.CreatedAt,
            BaseMonthlyPriceUsd = EditionMaps.ResolveBaseMonthlyPriceUsd(entity),
            EditionCategoryId = ids.Encrypt(entity.EditionCategoryId),
            Category = entity.EditionCategory?.DisplayNameEn,
            AllowMonthly = entity.AllowMonthly,
            AllowYearly = entity.AllowYearly,
            AllowLifetime = entity.AllowLifetime,
            AllowTrial = entity.AllowTrial,
            TierLevel = entity.TierLevel,
            MaxActiveSubscriptions = entity.MaxActiveSubscriptions,
            IsSelfServiceEnabled = entity.IsSelfServiceEnabled,
            IsContactSalesOnly = entity.IsContactSalesOnly,
            IsFree = entity.IsFree,
            Scope = entity.Scope.ToString(),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Edition"/> entity to <see cref="EditionListResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static EditionListResponse ToListResponse(this Edition entity, SecureIdMapper ids)
    {
        var dto = entity.ToListModel(ids).ToDto();
        return new EditionListResponse(
            dto.Id,
            dto.Name,
            dto.DisplayNameEn,
            dto.DisplayNameAr,
            dto.Tagline,
            dto.RecommendationLabels,
            dto.IsSystem,
            dto.IsRetired,
            dto.FallbackEditionName,
            dto.FeatureCount,
            dto.CreatedAt,
            dto.BaseMonthlyPriceUsd,
            dto.EditionCategoryId,
            dto.Category,
            dto.AllowMonthly,
            dto.AllowYearly,
            dto.AllowLifetime,
            dto.AllowTrial,
            dto.TierLevel,
            dto.MaxActiveSubscriptions,
            dto.IsSelfServiceEnabled,
            dto.IsContactSalesOnly,
            dto.IsFree,
            dto.Scope
        );
    }
}
