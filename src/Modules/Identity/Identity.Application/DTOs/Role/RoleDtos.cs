using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Role;

/// <summary>
/// DTO for creating a new role (POST)
/// </summary>
public sealed record CreateRoleRequest(
    [Required] [MaxLength(100)] string Name,
    [Required] [MaxLength(50)] string Code,
    [MaxLength(500)] string? Description,
    string? TenantId, // Encrypted
    int Priority = 0
);

/// <summary>
/// DTO for updating a role (PUT)
/// </summary>
public sealed record UpdateRoleRequest(
    [Required] [MaxLength(100)] string Name,
    [MaxLength(500)] string? Description,
    int Priority
);

/// <summary>
/// DTO for role response (GET)
/// </summary>
public sealed record RoleResponse(
    string Id,
    string Name,
    string Code,
    string? Description,
    string? TenantId,
    string? TenantName,
    bool IsSystem,
    int Priority,
    bool IsActive,
    DateTime CreatedAt,
    IReadOnlyList<RolePermissionResponse> Permissions
);

/// <summary>
/// DTO for role list response
/// </summary>
public sealed record RoleListResponse(
    string Id,
    string Name,
    string Code,
    string? TenantName,
    bool IsSystem,
    int PermissionCount
);

/// <summary>
/// DTO for role permission in response
/// </summary>
public sealed record RolePermissionResponse(
    string PermissionId,
    string PermissionCode,
    string? Description,
    string Scope,
    IReadOnlyList<string> RestrictedFields
);

/// <summary>
/// DTO for assigning permissions to a role
/// </summary>
public sealed record AssignPermissionsRequest(IReadOnlyList<PermissionAssignment> Permissions);

/// <summary>
/// DTO for single permission assignment
/// </summary>
public sealed record PermissionAssignment(
    string PermissionId,
    string? ScopeOverride,
    IReadOnlyList<string>? RestrictedFields
);
