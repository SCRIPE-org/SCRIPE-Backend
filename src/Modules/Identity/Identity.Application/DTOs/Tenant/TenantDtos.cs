using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// DTO for creating a tenant (POST)
/// </summary>
public sealed record CreateTenantRequest(
    [Required] [MaxLength(200)] string Name,
    [Required] [MaxLength(50)] string Code,
    string? ParentTenantId, // Encrypted
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address
);

/// <summary>
/// DTO for updating a tenant (PUT)
/// </summary>
public sealed record UpdateTenantRequest(
    [Required] [MaxLength(200)] string Name,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address,
    bool? IsActive
);

/// <summary>
/// DTO for tenant response (GET)
/// </summary>
public sealed record TenantResponse(
    string Id,
    string Name,
    string Code,
    string? ParentTenantId,
    string? ParentTenantName,
    int HierarchyLevel,
    string? Description,
    string? Address,
    bool IsActive,
    DateTime CreatedAt,
    int ChildCount,
    int AdminCount
);

/// <summary>
/// DTO for tenant list response
/// </summary>
public sealed record TenantListResponse(
    string Id,
    string Name,
    string Code,
    string? ParentTenantName,
    int HierarchyLevel,
    bool IsActive
);

/// <summary>
/// DTO for tenant hierarchy tree
/// </summary>
public sealed record TenantTreeNode(
    string Id,
    string Name,
    string Code,
    int HierarchyLevel,
    IReadOnlyList<TenantTreeNode> Children
);
