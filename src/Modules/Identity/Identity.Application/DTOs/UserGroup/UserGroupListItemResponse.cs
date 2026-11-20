namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for user group list items.
/// </summary>
public sealed record UserGroupListItemResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    string? TenantName,
    bool IsActive,
    int MemberCount,
    int RoleCount,
    DateTime CreatedAt
);
