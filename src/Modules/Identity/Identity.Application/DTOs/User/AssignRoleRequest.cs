namespace Identity.Application.DTOs.User;

/// <summary>
/// Request DTO for assigning a role to a user
/// </summary>
public sealed record AssignRoleRequest(
    string RoleId,
    string? TenantId,
    bool InheritToChildren = true,
    DateTime? ExpiresAt = null
);
