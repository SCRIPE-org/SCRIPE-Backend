namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant list (GET list)
/// </summary>
public sealed record TenantListResponse(
    string Id,
    string Name,
    string Code,
    string? ParentTenantName,
    int HierarchyLevel,
    bool IsActive
);
