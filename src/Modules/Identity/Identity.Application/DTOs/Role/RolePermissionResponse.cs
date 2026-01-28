namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role permission
/// </summary>
public sealed record RolePermissionResponse(
    string PermissionId,
    string PermissionCode,
    string? Description,
    string Scope,
    IReadOnlyList<string> RestrictedFields
);
