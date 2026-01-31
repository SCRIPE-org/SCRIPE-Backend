namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Response DTO for tenant hierarchy tree node
/// </summary>
public sealed record TenantTreeNode(
    string Id,
    string Name,
    string Code,
    int HierarchyLevel,
    bool IsActive,
    string? Description,
    string? ParentId,
    IReadOnlyList<TenantTreeNode> Children
);
