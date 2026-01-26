using System.ComponentModel.DataAnnotations;

namespace Identity.Application.DTOs.Site;

/// <summary>
/// DTO for creating a site (POST)
/// </summary>
public sealed record CreateSiteRequest(
    [Required][MaxLength(200)] string Name,
    [Required][MaxLength(50)] string Code,
    string? ParentSiteId,  // Encrypted
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address
);

/// <summary>
/// DTO for updating a site (PUT)
/// </summary>
public sealed record UpdateSiteRequest(
    [Required][MaxLength(200)] string Name,
    [MaxLength(500)] string? Description,
    [MaxLength(500)] string? Address,
    bool? IsActive
);

/// <summary>
/// DTO for site response (GET)
/// </summary>
public sealed record SiteResponse(
    string Id,
    string Name,
    string Code,
    string? ParentSiteId,
    string? ParentSiteName,
    int HierarchyLevel,
    string? Description,
    string? Address,
    bool IsActive,
    DateTime CreatedAt,
    int ChildCount,
    int AdminCount
);

/// <summary>
/// DTO for site list response
/// </summary>
public sealed record SiteListResponse(
    string Id,
    string Name,
    string Code,
    string? ParentSiteName,
    int HierarchyLevel,
    bool IsActive
);

/// <summary>
/// DTO for site hierarchy tree
/// </summary>
public sealed record SiteTreeNode(
    string Id,
    string Name,
    string Code,
    int HierarchyLevel,
    IReadOnlyList<SiteTreeNode> Children
);
