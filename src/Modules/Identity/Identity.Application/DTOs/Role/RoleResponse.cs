namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role details (GET)
/// </summary>
public sealed record RoleResponse(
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
    IReadOnlyList<RolePermissionResponse> Permissions,
    IReadOnlyList<string> GroupNamesEn,
    IReadOnlyList<string> GroupNamesAr,
    string? DefaultLandingTarget = null,
    bool IsLandingEnforced = false,
    byte[]? RowVersion = null,
    bool IsTenantSuperAdmin = false,
    bool IsPermissionLocked = false
);
