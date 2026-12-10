using Identity.Domain.Entities;

namespace Identity.Application.Services;

/// <summary>
/// Curated, tenant-agnostic enterprise role template descriptor with per-action <see cref="RecordScopeNames"/> resolution.
/// </summary>
public sealed record RoleTemplateDefinition(
    string Key,
    string DefaultCode,
    string Category,
    string RequiredFeatureName,
    string NameEn,
    string NameAr,
    string DescriptionEn,
    string DescriptionAr,
    string ReadScopeSummary,
    string WriteScopeSummary,
    string RecommendedForEn,
    string RecommendedForAr,
    Func<Permission, (bool Included, string? RecordScope)> ResolvePermission
);
