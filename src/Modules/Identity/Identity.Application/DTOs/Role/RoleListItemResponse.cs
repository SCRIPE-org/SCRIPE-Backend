namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role list items (no embedded permissions)
/// Permissions are fetched separately on detail page
/// </summary>
public sealed record RoleListItemResponse(
    string Id,
    string Name,
    string Code,
    string? Description,
    string? TenantId,
    string? TenantName,
    bool IsSystem,
    int Priority,
    bool IsActive,
    DateTime CreatedAt
);
