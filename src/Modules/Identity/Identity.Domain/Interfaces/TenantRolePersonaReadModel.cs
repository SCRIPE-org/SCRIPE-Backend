namespace Identity.Domain.Interfaces;

/// <summary>
/// Read-only projection of a role persona available in the current tenant or platform scope.
/// </summary>
public sealed record TenantRolePersonaReadModel(
    Guid RoleId,
    string RoleName,
    string? Description,
    bool IsSystemRole,
    IReadOnlyList<string> PermissionCodes
);
