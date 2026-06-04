namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for admin workspace pins.
/// All queries are scoped by (AdminId, TenantId) — each admin has isolated
/// pin sets per tenant context. TenantId = null means platform-level pins.
/// </summary>
public interface IAdminWorkspacePinRepository
{
    /// <summary>
    /// Returns all pinned workspace IDs for an admin in a specific tenant context,
    /// ordered by SortOrder ascending.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the pin record for a specific admin+tenant+workspace combination, or null if not pinned.
    /// </summary>
    Task<Identity.Domain.Entities.AdminWorkspacePin?> GetAsync(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns true if the admin has at least one pin in the given tenant context
    /// (used for bootstrap-pin logic).
    /// </summary>
    Task<bool> HasAnyPinsAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>Persists a new pin.</summary>
    Task AddAsync(
        Identity.Domain.Entities.AdminWorkspacePin pin,
        CancellationToken ct = default
    );

    /// <summary>Permanently removes a pin (no soft delete — pin state is ephemeral).</summary>
    void Remove(Identity.Domain.Entities.AdminWorkspacePin pin);

    /// <summary>
    /// Returns the next available SortOrder for a new pin for a given admin in a given tenant context.
    /// (max existing SortOrder + 10, to leave room for reordering)
    /// </summary>
    Task<int> GetNextSortOrderAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);
}
