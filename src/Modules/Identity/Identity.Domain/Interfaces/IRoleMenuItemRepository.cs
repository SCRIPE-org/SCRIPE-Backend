using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Interface detailing the abstract methods and method signatures for handling role menu item repository actions.
/// </summary>
public interface IRoleMenuItemRepository
{
    /// <summary>
    /// Get all role menu items for the given role IDs.
    /// </summary>
    Task<IReadOnlyList<RoleMenuItem>> GetByRoleIdsAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Set visibility for a role-menu item pair. Creates or updates the record.
    /// </summary>
    Task SetVisibilityAsync(
        Guid roleId,
        Guid menuItemId,
        bool isVisible,
        CancellationToken ct = default
    );

    /// <summary>
    /// Remove a role-menu item visibility override (revert to auto-inherit).
    /// </summary>
    Task RemoveAsync(Guid roleId, Guid menuItemId, CancellationToken ct = default);

    /// <summary>
    /// Bulk set role menu visibility for a role.
    /// </summary>
    Task BulkSetVisibilityAsync(
        Guid roleId,
        IEnumerable<(Guid MenuItemId, bool IsVisible)> items,
        CancellationToken ct = default
    );
}
