namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for admin workspace pins.
/// </summary>
public interface IAdminWorkspacePinRepository
{
    /// <summary>
    /// Returns all pinned workspace IDs for an admin, ordered by SortOrder ascending.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the pin record for a specific admin+workspace combination, or null if not pinned.
    /// </summary>
    Task<Identity.Domain.Entities.AdminWorkspacePin?> GetAsync(
        Guid adminId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns true if the admin has at least one pin already (used for default-pin logic).
    /// </summary>
    Task<bool> HasAnyPinsAsync(Guid adminId, CancellationToken ct = default);

    /// <summary>Persists a new pin.</summary>
    Task AddAsync(
        Identity.Domain.Entities.AdminWorkspacePin pin,
        CancellationToken ct = default
    );

    /// <summary>Permanently removes a pin (no soft delete — pin state is ephemeral).</summary>
    void Remove(Identity.Domain.Entities.AdminWorkspacePin pin);

    /// <summary>
    /// Returns the next available SortOrder for a new pin for a given admin.
    /// (max existing SortOrder + 10, to leave room for reordering)
    /// </summary>
    Task<int> GetNextSortOrderAsync(Guid adminId, CancellationToken ct = default);
}
