namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role list items (no embedded permissions)
/// Permissions are fetched separately on detail page
/// </summary>
public sealed record RoleListItemResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    string? TenantName,
    bool IsSystem,
    int Priority,
    bool IsActive,
    DateTime CreatedAt,
    IReadOnlyList<string> GroupNamesEn,
    IReadOnlyList<string> GroupNamesAr,
    string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false,
    bool IsTenantSuperAdmin = false,
    bool IsPermissionLocked = false
);
