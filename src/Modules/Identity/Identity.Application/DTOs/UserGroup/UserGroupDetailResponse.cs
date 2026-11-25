namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for user group detail (includes members, roles, restrictions).
/// </summary>
public sealed record UserGroupDetailResponse(
    string Id,
    string NameEn,
    string NameAr,
    string Code,
    string? DescriptionEn,
    string? DescriptionAr,
    string? TenantId,
    string? TenantName,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    IReadOnlyList<UserGroupMemberResponse> Members,
    IReadOnlyList<UserGroupRoleResponse> Roles,
    IReadOnlyList<UserGroupRestrictionResponse> Restrictions,
    byte[]? RowVersion = null
);
