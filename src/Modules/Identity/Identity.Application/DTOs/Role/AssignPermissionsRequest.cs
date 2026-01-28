namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for assigning permissions to a role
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
