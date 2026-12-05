namespace Core.Application.Abstractions.Seeding;

/// <summary>
/// Immutable definition of a platform feature/entitlement flag, provided by an IModuleFeatureProvider.
/// Features control what capabilities tenants can access based on their subscription edition.
/// </summary>
/// <param name="Key">Unique dot-namespaced key (e.g. "Identity.MaxAdminsPerTenant"). Used as natural key for sync.</param>
/// <param name="NameEn">English display name.</param>
/// <param name="NameAr">Arabic display name.</param>
/// <param name="DescriptionEn">Optional English description.</param>
/// <param name="DescriptionAr">Optional Arabic description.</param>
/// <param name="ValueType">"Boolean", "Numeric", or "String".</param>
/// <param name="DefaultValue">Default value when no edition override exists.</param>
/// <param name="Category">Optional UI grouping category.</param>
/// <param name="SortOrder">Display order within category.</param>
/// <param name="IsMarketingOnly">If true, this feature is for display purposes only (e.g. "24/7 Support") and is not enforced at runtime.</param>
/// <summary>
/// Represents the FeatureDefinition type.
/// </summary>
public sealed record FeatureDefinition(
    string Key,
    string NameEn,
    string NameAr,
    string? DescriptionEn = null,
    string? DescriptionAr = null,
    string ValueType = "Boolean",
    string DefaultValue = "true",
    string? Category = null,
    int SortOrder = 0,
    bool IsMarketingOnly = false,
    IReadOnlyList<string>? RenamedFrom = null
);
