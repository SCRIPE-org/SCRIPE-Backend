using AstraFlow.Mapper;
using Core.Domain.Enums;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat Edition projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class EditionMapModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DisplayNameEn { get; set; }
    public string? DisplayNameAr { get; set; }
    public string? Description { get; set; }
    public string? Tagline { get; set; }
    public string? RecommendationLabels { get; set; }
    public bool IsSystem { get; set; }
    public bool IsRetired { get; set; }
    public string? CreatedByTenantId { get; set; }
    public string? FallbackEditionId { get; set; }
    public string? FallbackEditionName { get; set; }
    public string OverflowPolicy { get; set; } = string.Empty;
    public List<EditionFeatureDto> Features { get; set; } = [];
    public List<EditionPriceResponse> Prices { get; set; } = [];
    public decimal? BaseMonthlyPriceUsd { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? EditionCategoryId { get; set; }
    public string? Category { get; set; }
    public bool AllowMonthly { get; set; }
    public bool AllowYearly { get; set; }
    public bool AllowLifetime { get; set; }
    public bool AllowTrial { get; set; }
    public int TrialDurationDays { get; set; }
    public bool TrialIsFree { get; set; }
    public int TrialDiscountPercent { get; set; }
    public int GracePeriodDays { get; set; }
    public int MaxActiveSubscriptions { get; set; }
    public int TierLevel { get; set; }
    public bool IsSelfServiceEnabled { get; set; }
    public bool IsContactSalesOnly { get; set; }
    public bool IsFree { get; set; }
    public string Scope { get; set; } = "Commercial";
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Edition"/> details.
/// </summary>
public sealed class EditionMapDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? DisplayNameEn { get; set; }
    public string? DisplayNameAr { get; set; }
    public string? Description { get; set; }
    public string? Tagline { get; set; }
    public string? RecommendationLabels { get; set; }
    public bool IsSystem { get; set; }
    public bool IsRetired { get; set; }
    public string? CreatedByTenantId { get; set; }
    public string? FallbackEditionId { get; set; }
    public string? FallbackEditionName { get; set; }
    public string OverflowPolicy { get; set; } = string.Empty;

    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityEditionFeatures))]
    public List<EditionFeatureDto> Features { get; set; } = [];

    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityEditionPrices))]
    public List<EditionPriceResponse> Prices { get; set; } = [];

    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityNullableDecimal))]
    public decimal? BaseMonthlyPriceUsd { get; set; }

    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    public string? EditionCategoryId { get; set; }
    public string? Category { get; set; }
    public bool AllowMonthly { get; set; }
    public bool AllowYearly { get; set; }
    public bool AllowLifetime { get; set; }
    public bool AllowTrial { get; set; }
    public int TrialDurationDays { get; set; }
    public bool TrialIsFree { get; set; }
    public int TrialDiscountPercent { get; set; }
    public int GracePeriodDays { get; set; }
    public int MaxActiveSubscriptions { get; set; }
    public int TierLevel { get; set; }
    public bool IsSelfServiceEnabled { get; set; }
    public bool IsContactSalesOnly { get; set; }
    public bool IsFree { get; set; }
    public string Scope { get; set; } = "Commercial";
}

/// <summary>
/// Compile-time source-generated detail mapper for <see cref="Edition"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class EditionMaps
{
    /// <summary>
    /// Maps an <see cref="EditionMapModel"/> to an <see cref="EditionMapDto"/> at compile time.
    /// </summary>
    [AstraGenerateMapping]
    public static partial EditionMapDto ToDto(this EditionMapModel model);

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
    /// Identity converter for edition feature lists.
    /// </summary>
    public static List<EditionFeatureDto> IdentityEditionFeatures(List<EditionFeatureDto> value) =>
        value;

    /// <summary>
    /// Identity converter for edition price lists.
    /// </summary>
    public static List<EditionPriceResponse> IdentityEditionPrices(
        List<EditionPriceResponse> value
    ) => value;

    /// <summary>
    /// Resolves the USD monthly price for an <see cref="Edition"/>, if configured.
    /// </summary>
    public static decimal? ResolveBaseMonthlyPriceUsd(Edition entity) =>
        entity.Prices != null
            ? entity
                .Prices.Where(p =>
                    p.Currency == Currency.USD && p.BillingCycle == BillingCycle.Monthly
                )
                .Select(p => (decimal?)p.Amount)
                .FirstOrDefault()
            : null;

    /// <summary>
    /// Converts a domain <see cref="Edition"/> entity into a flat <see cref="EditionMapModel"/>.
    /// </summary>
    public static EditionMapModel ToModel(this Edition entity, SecureIdMapper ids, IMapper mapper)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ArgumentNullException.ThrowIfNull(ids);
        ArgumentNullException.ThrowIfNull(mapper);

        return new EditionMapModel
        {
            Id = ids.Encrypt(entity.Id),
            Name = entity.Name,
            DisplayNameEn = entity.DisplayNameEn,
            DisplayNameAr = entity.DisplayNameAr,
            Description = entity.Description,
            Tagline = entity.Tagline,
            RecommendationLabels = entity.RecommendationLabels,
            IsSystem = entity.IsSystem,
            IsRetired = entity.IsRetired,
            CreatedByTenantId = ids.Encrypt(entity.CreatedByTenantId),
            FallbackEditionId = ids.Encrypt(entity.FallbackEditionId),
            FallbackEditionName =
                entity.FallbackEdition != null ? entity.FallbackEdition.Name : null,
            OverflowPolicy = entity.OverflowPolicy.ToString(),
            Features = mapper.Map<List<EditionFeatureDto>>(
                entity.Features.Where(ef => !ef.IsDeleted)
            ),
            Prices =
                entity.Prices != null
                    ? entity
                        .Prices.Select(p => new EditionPriceResponse(
                            ids.Encrypt(p.EditionId),
                            p.Currency.ToString(),
                            p.BillingCycle.ToString(),
                            p.Amount
                        ))
                        .ToList()
                    : new List<EditionPriceResponse>(),
            BaseMonthlyPriceUsd = ResolveBaseMonthlyPriceUsd(entity),
            CreatedAt = entity.CreatedAt,
            ModifiedAt = entity.ModifiedAt,
            EditionCategoryId = ids.Encrypt(entity.EditionCategoryId),
            Category = entity.EditionCategory?.DisplayNameEn,
            AllowMonthly = entity.AllowMonthly,
            AllowYearly = entity.AllowYearly,
            AllowLifetime = entity.AllowLifetime,
            AllowTrial = entity.AllowTrial,
            TrialDurationDays = entity.TrialDurationDays,
            TrialIsFree = entity.TrialIsFree,
            TrialDiscountPercent = entity.TrialDiscountPercent,
            GracePeriodDays = entity.GracePeriodDays,
            MaxActiveSubscriptions = entity.MaxActiveSubscriptions,
            TierLevel = entity.TierLevel,
            IsSelfServiceEnabled = entity.IsSelfServiceEnabled,
            IsContactSalesOnly = entity.IsContactSalesOnly,
            IsFree = entity.IsFree,
            Scope = entity.Scope.ToString(),
        };
    }

    /// <summary>
    /// Maps a domain <see cref="Edition"/> entity to <see cref="EditionResponse"/> via <see cref="ToDto"/>.
    /// </summary>
    public static EditionResponse ToResponse(
        this Edition entity,
        SecureIdMapper ids,
        IMapper mapper
    )
    {
        var dto = entity.ToModel(ids, mapper).ToDto();
        return new EditionResponse(
            dto.Id,
            dto.Name,
            dto.DisplayNameEn,
            dto.DisplayNameAr,
            dto.Description,
            dto.Tagline,
            dto.RecommendationLabels,
            dto.IsSystem,
            dto.IsRetired,
            dto.CreatedByTenantId,
            dto.FallbackEditionId,
            dto.FallbackEditionName,
            dto.OverflowPolicy,
            dto.Features,
            dto.Prices,
            dto.BaseMonthlyPriceUsd,
            dto.CreatedAt,
            dto.ModifiedAt,
            dto.EditionCategoryId,
            dto.Category,
            dto.AllowMonthly,
            dto.AllowYearly,
            dto.AllowLifetime,
            dto.AllowTrial,
            dto.TrialDurationDays,
            dto.TrialIsFree,
            dto.TrialDiscountPercent,
            dto.GracePeriodDays,
            dto.MaxActiveSubscriptions,
            dto.TierLevel,
            dto.IsSelfServiceEnabled,
            dto.IsContactSalesOnly,
            dto.IsFree,
            dto.Scope
        );
    }
}
