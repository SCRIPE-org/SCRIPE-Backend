namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role permission
/// </summary>
public sealed record RolePermissionResponse(
    string PermissionId,
    string PermissionCode,
    string? DescriptionEn,
    string? DescriptionAr,
    string Scope,
    IReadOnlyList<string> RestrictedFields,
    string? RecordScope = null
);
