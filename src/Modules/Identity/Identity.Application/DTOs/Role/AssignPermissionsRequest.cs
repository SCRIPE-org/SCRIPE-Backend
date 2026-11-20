namespace Identity.Application.DTOs.Role;

/// <summary>
/// Request DTO for assigning permissions to a role
/// </summary>
public sealed record AssignPermissionsRequest(IReadOnlyList<PermissionAssignment> Permissions);
