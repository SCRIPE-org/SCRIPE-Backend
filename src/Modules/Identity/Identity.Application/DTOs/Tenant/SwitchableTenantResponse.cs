namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Summary DTO for an active, non-suspended tenant authorized for context switching or drill-down.
/// </summary>
public sealed record SwitchableTenantResponse(
    string Id,
    string Name,
    string Code,
    string Slug,
    string Status,
    int HierarchyLevel,
    string? ParentId,
    bool IsActive,
    bool IsSuspended
);
