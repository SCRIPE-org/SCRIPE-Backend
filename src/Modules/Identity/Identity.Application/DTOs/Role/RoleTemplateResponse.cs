namespace Identity.Application.DTOs.Role;

/// <summary>
/// Read-only descriptor of an enterprise role template available to the caller's tenant edition.
/// </summary>
public sealed record RoleTemplateResponse(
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
    int MatchedPermissionCount
);
