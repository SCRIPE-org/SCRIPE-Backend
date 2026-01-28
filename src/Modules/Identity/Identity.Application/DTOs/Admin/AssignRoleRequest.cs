namespace Identity.Application.DTOs.Admin;

/// <summary>
/// Request DTO for assigning a role to an admin
/// </summary>
public sealed record AssignRoleRequest(
    string RoleId,
    string? TenantId,
    bool InheritToChildren = true,
    DateTime? ExpiresAt = null
);
