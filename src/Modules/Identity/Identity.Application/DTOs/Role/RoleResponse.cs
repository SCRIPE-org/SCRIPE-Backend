namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role details (GET)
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
