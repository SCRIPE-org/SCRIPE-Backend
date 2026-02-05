namespace Identity.Application.DTOs.Role;

/// <summary>
/// Response DTO for role list (GET list)
/// </summary>
public sealed record RoleListResponse(
    string Id,
    string NameEn,
    string Code,
    string? TenantName,
    bool IsSystem,
    int PermissionCount
);
