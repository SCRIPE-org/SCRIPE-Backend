using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.UserGroup;

/// <summary>
/// Response DTO for user group list items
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

/// <summary>
/// Response DTO for user group detail (includes members, roles, restrictions)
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
    IReadOnlyList<UserGroupRestrictionResponse> Restrictions
);

/// <summary>
/// Response DTO for a member in a user group
/// </summary>
public sealed record UserGroupMemberResponse(
    string AdminId,
    string? FirstName,
    string? LastName,
    string Username,
    string? Email,
    bool IsActive
);

/// <summary>
/// Response DTO for a role assigned to a user group
/// </summary>
public sealed record UserGroupRoleResponse(
    string RoleId,
    string NameEn,
    string NameAr,
    string Code,
    int PermissionCount
);

/// <summary>
/// Response DTO for a restriction in a user group
/// </summary>
public sealed record UserGroupRestrictionResponse(
    string PermissionCode,
    IReadOnlyList<string> RestrictedFields
);

/// <summary>
/// Request DTO for creating a new user group
/// </summary>
public sealed record CreateUserGroupRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [Required] [MaxLength(50)] string Code,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    [Required] [MinLength(1)] IReadOnlyList<string> RoleIds,
    string? TenantId
);

/// <summary>
/// Request DTO for updating a user group
/// </summary>
public sealed record UpdateUserGroupRequest(
    [Required] [MaxLength(100)] string NameEn,
    [Required] [MaxLength(100)] string NameAr,
    [MaxLength(500)] string? DescriptionEn,
    [MaxLength(500)] string? DescriptionAr,
    [Required] [MinLength(1)] IReadOnlyList<string> RoleIds,
    bool IsActive
)
{
    public byte[]? RowVersion { get; set; }
}

/// <summary>
/// Request DTO for adding members to a user group
/// </summary>
public sealed record AddMembersRequest([Required] IReadOnlyList<string> AdminIds);

/// <summary>
/// Request DTO for setting roles on a user group
/// </summary>
public sealed record SetGroupRolesRequest([Required] IReadOnlyList<string> RoleIds);

/// <summary>
/// Request DTO for setting restrictions on a user group
/// </summary>
public sealed record SetGroupRestrictionsRequest(
    [Required] IReadOnlyList<GroupRestrictionDto> Restrictions
);

/// <summary>
/// DTO for a single group restriction entry
/// </summary>
public sealed record GroupRestrictionDto(
    [Required] [MaxLength(100)] string PermissionCode,
    [Required] IReadOnlyList<string> RestrictedFields
);

/// <summary>
/// Lightweight DTO for admin's group membership (used in admin detail)
/// </summary>
public sealed record AdminGroupMembershipResponse(
    string GroupId,
    string GroupName,
    string GroupCode
);
