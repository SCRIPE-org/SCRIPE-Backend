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
    /// <summary>Gets or sets the encrypted edition identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique edition slug name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized English display name.</summary>
    public string? DisplayNameEn { get; set; }

    /// <summary>Gets or sets the localized Arabic display name.</summary>
    public string? DisplayNameAr { get; set; }

    /// <summary>Gets or sets the edition description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the marketing tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Gets or sets optional recommendation badge labels.</summary>
    public string? RecommendationLabels { get; set; }

    /// <summary>Gets or sets whether the edition is system-seeded.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets whether the edition has been retired.</summary>
    public bool IsRetired { get; set; }

    /// <summary>Gets or sets the encrypted tenant identifier of the creator, if tenant-scoped.</summary>
    public string? CreatedByTenantId { get; set; }

    /// <summary>Gets or sets the encrypted fallback edition identifier.</summary>
    public string? FallbackEditionId { get; set; }

    /// <summary>Gets or sets the fallback edition name on expiration.</summary>
    public string? FallbackEditionName { get; set; }

    /// <summary>Gets or sets the quota overflow policy name.</summary>
    public string OverflowPolicy { get; set; } = string.Empty;

    /// <summary>Gets or sets the mapped edition feature definitions.</summary>
    public List<EditionFeatureDto> Features { get; set; } = [];

    /// <summary>Gets or sets the configured multi-currency pricing options.</summary>
    public List<EditionPriceResponse> Prices { get; set; } = [];

    /// <summary>Gets or sets the base monthly USD price when configured.</summary>
    public decimal? BaseMonthlyPriceUsd { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the UTC last-modified timestamp.</summary>
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the encrypted edition category identifier.</summary>
    public string? EditionCategoryId { get; set; }

    /// <summary>Gets or sets the edition category display name.</summary>
    public string? Category { get; set; }

    /// <summary>Gets or sets whether monthly billing is enabled.</summary>
    public bool AllowMonthly { get; set; }

    /// <summary>Gets or sets whether yearly billing is enabled.</summary>
    public bool AllowYearly { get; set; }

    /// <summary>Gets or sets whether lifetime billing is enabled.</summary>
    public bool AllowLifetime { get; set; }

    /// <summary>Gets or sets whether trials are enabled.</summary>
    public bool AllowTrial { get; set; }

    /// <summary>Gets or sets the configured trial duration in days.</summary>
    public int TrialDurationDays { get; set; }

    /// <summary>Gets or sets whether trials are free of charge.</summary>
    public bool TrialIsFree { get; set; }

    /// <summary>Gets or sets the trial discount percentage when trials are paid.</summary>
    public int TrialDiscountPercent { get; set; }

    /// <summary>Gets or sets the expiration grace period in days.</summary>
    public int GracePeriodDays { get; set; }

    /// <summary>Gets or sets the maximum concurrent active subscriptions allowed.</summary>
    public int MaxActiveSubscriptions { get; set; }

    /// <summary>Gets or sets the commercial tier ranking level.</summary>
    public int TierLevel { get; set; }

    /// <summary>Gets or sets whether customer self-service checkout is enabled.</summary>
    public bool IsSelfServiceEnabled { get; set; }

    /// <summary>Gets or sets whether the edition is gated behind contact-sales.</summary>
    public bool IsContactSalesOnly { get; set; }

    /// <summary>Gets or sets whether the edition is a free commercial tier.</summary>
    public bool IsFree { get; set; }

    /// <summary>Gets or sets the edition scope label (<c>Commercial</c> or <c>Internal</c>).</summary>
    public string Scope { get; set; } = "Commercial";
}

/// <summary>
/// Compile-time source-generated DTO projection for <see cref="Edition"/> details.
/// </summary>
public sealed class EditionMapDto
{
    /// <summary>Gets or sets the encrypted edition identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique edition slug name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized English display name.</summary>
    public string? DisplayNameEn { get; set; }

    /// <summary>Gets or sets the localized Arabic display name.</summary>
    public string? DisplayNameAr { get; set; }

    /// <summary>Gets or sets the edition description.</summary>
    public string? Description { get; set; }

    /// <summary>Gets or sets the marketing tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Gets or sets optional recommendation badge labels.</summary>
    public string? RecommendationLabels { get; set; }

    /// <summary>Gets or sets whether the edition is system-seeded.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets whether the edition has been retired.</summary>
    public bool IsRetired { get; set; }

    /// <summary>Gets or sets the encrypted tenant identifier of the creator, if tenant-scoped.</summary>
    public string? CreatedByTenantId { get; set; }

    /// <summary>Gets or sets the encrypted fallback edition identifier.</summary>
    public string? FallbackEditionId { get; set; }

    /// <summary>Gets or sets the fallback edition name on expiration.</summary>
    public string? FallbackEditionName { get; set; }

    /// <summary>Gets or sets the quota overflow policy name.</summary>
    public string OverflowPolicy { get; set; } = string.Empty;

    /// <summary>Gets or sets the mapped edition feature definitions.</summary>
    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityEditionFeatures))]
    public List<EditionFeatureDto> Features { get; set; } = [];

    /// <summary>Gets or sets the configured multi-currency pricing options.</summary>
    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityEditionPrices))]
    public List<EditionPriceResponse> Prices { get; set; } = [];

    /// <summary>Gets or sets the base monthly USD price when configured.</summary>
    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityNullableDecimal))]
    public decimal? BaseMonthlyPriceUsd { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the UTC last-modified timestamp.</summary>
    [AstraValueConverter(typeof(EditionMaps), nameof(EditionMaps.IdentityNullableDateTime))]
    public DateTime? ModifiedAt { get; set; }

    /// <summary>Gets or sets the encrypted edition category identifier.</summary>
    public string? EditionCategoryId { get; set; }

    /// <summary>Gets or sets the edition category display name.</summary>
    public string? Category { get; set; }

    /// <summary>Gets or sets whether monthly billing is enabled.</summary>
    public bool AllowMonthly { get; set; }

    /// <summary>Gets or sets whether yearly billing is enabled.</summary>
    public bool AllowYearly { get; set; }

    /// <summary>Gets or sets whether lifetime billing is enabled.</summary>
    public bool AllowLifetime { get; set; }

    /// <summary>Gets or sets whether trials are enabled.</summary>
    public bool AllowTrial { get; set; }

    /// <summary>Gets or sets the configured trial duration in days.</summary>
    public int TrialDurationDays { get; set; }

    /// <summary>Gets or sets whether trials are free of charge.</summary>
    public bool TrialIsFree { get; set; }

    /// <summary>Gets or sets the trial discount percentage when trials are paid.</summary>
    public int TrialDiscountPercent { get; set; }

    /// <summary>Gets or sets the expiration grace period in days.</summary>
    public int GracePeriodDays { get; set; }

    /// <summary>Gets or sets the maximum concurrent active subscriptions allowed.</summary>
    public int MaxActiveSubscriptions { get; set; }

    /// <summary>Gets or sets the commercial tier ranking level.</summary>
    public int TierLevel { get; set; }

    /// <summary>Gets or sets whether customer self-service checkout is enabled.</summary>
    public bool IsSelfServiceEnabled { get; set; }

    /// <summary>Gets or sets whether the edition is gated behind contact-sales.</summary>
    public bool IsContactSalesOnly { get; set; }

    /// <summary>Gets or sets whether the edition is a free commercial tier.</summary>
    public bool IsFree { get; set; }

    /// <summary>Gets or sets the edition scope label (<c>Commercial</c> or <c>Internal</c>).</summary>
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
    /// <param name="model">The flattened edition detail source model.</param>
    /// <returns>The mapped compile-time intermediate DTO.</returns>
    [AstraGenerateMapping]
    public static partial EditionMapDto ToDto(this EditionMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    /// <param name="value">The input timestamp value.</param>
    /// <returns>The unchanged timestamp value.</returns>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="DateTime"/>.
    /// </summary>
    /// <param name="value">The optional input timestamp value.</param>
    /// <returns>The unchanged optional timestamp value.</returns>
    public static DateTime? IdentityNullableDateTime(DateTime? value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="decimal"/>.
    /// </summary>
    /// <param name="value">The optional decimal amount.</param>
    /// <returns>The unchanged optional decimal amount.</returns>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>
    /// Identity converter for edition feature lists.
    /// </summary>
    /// <param name="value">The list of mapped edition features.</param>
    /// <returns>The unchanged list of mapped edition features.</returns>
    public static List<EditionFeatureDto> IdentityEditionFeatures(List<EditionFeatureDto> value) =>
        value;

    /// <summary>
    /// Identity converter for edition price lists.
    /// </summary>
    /// <param name="value">The list of mapped edition prices.</param>
    /// <returns>The unchanged list of mapped edition prices.</returns>
    public static List<EditionPriceResponse> IdentityEditionPrices(
        List<EditionPriceResponse> value
    ) => value;

    /// <summary>
    /// Resolves the USD monthly price for an <see cref="Edition"/>, if configured.
    /// </summary>
    /// <param name="entity">The domain edition entity.</param>
    /// <returns>The USD monthly price amount, or <see langword="null"/> if not configured.</returns>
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
    /// <param name="entity">The domain edition entity.</param>
    /// <param name="ids">The secure identifier mapper used to encrypt entity IDs.</param>
    /// <param name="mapper">The AstraFlow mapper instance used for nested feature projections.</param>
    /// <returns>The populated <see cref="EditionMapModel"/> ready for DTO projection.</returns>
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
    /// <param name="entity">The domain edition entity.</param>
    /// <param name="ids">The secure identifier mapper used to encrypt entity IDs.</param>
    /// <param name="mapper">The AstraFlow mapper instance used for nested feature projections.</param>
    /// <returns>The projected <see cref="EditionResponse"/> DTO.</returns>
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
