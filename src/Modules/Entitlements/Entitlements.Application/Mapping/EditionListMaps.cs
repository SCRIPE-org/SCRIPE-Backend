using AstraFlow.Mapper;
using Entitlements.Application.DTOs;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Flat Edition list projection model structured for zero-allocation compile-time mapping via AstraFlow [AstraGenerateMapping].
/// </summary>
public sealed class EditionListMapModel
{
    /// <summary>Gets or sets the encrypted edition identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique edition slug name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized English display name.</summary>
    public string? DisplayNameEn { get; set; }

    /// <summary>Gets or sets the localized Arabic display name.</summary>
    public string? DisplayNameAr { get; set; }

    /// <summary>Gets or sets the marketing tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Gets or sets optional recommendation badge labels.</summary>
    public string? RecommendationLabels { get; set; }

    /// <summary>Gets or sets whether the edition is system-seeded.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets whether the edition has been retired.</summary>
    public bool IsRetired { get; set; }

    /// <summary>Gets or sets the fallback edition name on expiration.</summary>
    public string? FallbackEditionName { get; set; }

    /// <summary>Gets or sets the count of active enabled features on the edition.</summary>
    public int FeatureCount { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the base monthly USD price when configured.</summary>
    public decimal? BaseMonthlyPriceUsd { get; set; }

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

    /// <summary>Gets or sets the commercial tier ranking level.</summary>
    public int TierLevel { get; set; }

    /// <summary>Gets or sets the maximum concurrent active subscriptions allowed.</summary>
    public int MaxActiveSubscriptions { get; set; }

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
/// Compile-time source-generated DTO projection for <see cref="Edition"/> list items.
/// </summary>
public sealed class EditionListMapDto
{
    /// <summary>Gets or sets the encrypted edition identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the unique edition slug name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the localized English display name.</summary>
    public string? DisplayNameEn { get; set; }

    /// <summary>Gets or sets the localized Arabic display name.</summary>
    public string? DisplayNameAr { get; set; }

    /// <summary>Gets or sets the marketing tagline.</summary>
    public string? Tagline { get; set; }

    /// <summary>Gets or sets optional recommendation badge labels.</summary>
    public string? RecommendationLabels { get; set; }

    /// <summary>Gets or sets whether the edition is system-seeded.</summary>
    public bool IsSystem { get; set; }

    /// <summary>Gets or sets whether the edition has been retired.</summary>
    public bool IsRetired { get; set; }

    /// <summary>Gets or sets the fallback edition name on expiration.</summary>
    public string? FallbackEditionName { get; set; }

    /// <summary>Gets or sets the count of active enabled features on the edition.</summary>
    public int FeatureCount { get; set; }

    /// <summary>Gets or sets the UTC creation timestamp.</summary>
    [AstraValueConverter(typeof(EditionListMaps), nameof(EditionListMaps.IdentityDateTime))]
    public DateTime CreatedAt { get; set; }

    /// <summary>Gets or sets the base monthly USD price when configured.</summary>
    [AstraValueConverter(typeof(EditionListMaps), nameof(EditionListMaps.IdentityNullableDecimal))]
    public decimal? BaseMonthlyPriceUsd { get; set; }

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

    /// <summary>Gets or sets the commercial tier ranking level.</summary>
    public int TierLevel { get; set; }

    /// <summary>Gets or sets the maximum concurrent active subscriptions allowed.</summary>
    public int MaxActiveSubscriptions { get; set; }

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
/// Compile-time source-generated list mapper for <see cref="Edition"/> using AstraFlow 2.4.7 Roslyn generator.
/// </summary>
public static partial class EditionListMaps
{
    /// <summary>
    /// Maps an <see cref="EditionListMapModel"/> to an <see cref="EditionListMapDto"/> at compile time.
    /// </summary>
    /// <param name="model">The flattened edition list source model.</param>
    /// <returns>The mapped compile-time intermediate DTO.</returns>
    [AstraGenerateMapping]
    public static partial EditionListMapDto ToDto(this EditionListMapModel model);

    /// <summary>
    /// Identity converter for <see cref="DateTime"/>.
    /// </summary>
    /// <param name="value">The input timestamp value.</param>
    /// <returns>The unchanged timestamp value.</returns>
    public static DateTime IdentityDateTime(DateTime value) => value;

    /// <summary>
    /// Identity converter for nullable <see cref="decimal"/>.
    /// </summary>
    /// <param name="value">The optional decimal amount.</param>
    /// <returns>The unchanged optional decimal amount.</returns>
    public static decimal? IdentityNullableDecimal(decimal? value) => value;

    /// <summary>
    /// Converts a domain <see cref="Edition"/> entity into a flat <see cref="EditionListMapModel"/>.
    /// </summary>
    /// <param name="entity">The domain edition entity.</param>
    /// <param name="ids">The secure identifier mapper used to encrypt entity IDs.</param>
    /// <returns>The populated <see cref="EditionListMapModel"/> ready for DTO projection.</returns>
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
    /// <param name="entity">The domain edition entity.</param>
    /// <param name="ids">The secure identifier mapper used to encrypt entity IDs.</param>
    /// <returns>The projected <see cref="EditionListResponse"/> DTO.</returns>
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
