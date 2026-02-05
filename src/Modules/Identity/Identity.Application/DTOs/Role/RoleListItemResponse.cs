namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role list items (no embedded permissions)
/// Permissions are fetched separately on detail page
/// </summary>
public sealed record RoleListItemResponse(
    string Id,
    string Name,
    string? NameEn,
    string? NameAr,
    string Code,
    string? Description,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    string? TenantName,
    bool IsSystem,
    int Priority,
    bool IsActive,
    DateTime CreatedAt
);
