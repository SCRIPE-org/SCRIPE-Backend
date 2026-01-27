namespace Core.Application.Abstractions;

/// <summary>
/// Service to check tenant hierarchy relationships.
/// Used by PermissionChecker to determine if a user can access a tenant based on hierarchy.
/// </summary>
public interface ITenantHierarchyService
{
    /// <summary>
    /// Checks if targetTenantId is a descendant of (or same as) parentTenantId.
    /// Uses HierarchyPath for efficient checking without recursion.
    /// </summary>
    Task<bool> IsDescendantOrSameAsync(
        Guid parentTenantId,
        Guid targetTenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets the hierarchy path for a tenant (cached if possible).
    /// </summary>
    Task<string?> GetHierarchyPathAsync(Guid tenantId, CancellationToken ct = default);
}
