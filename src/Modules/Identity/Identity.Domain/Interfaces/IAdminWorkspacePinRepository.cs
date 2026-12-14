namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for admin workspace pins.
/// All queries are scoped by (AdminId, TenantId) — each admin has isolated
/// pin sets per tenant context. TenantId = null means platform-level pins.
/// </summary>
public interface IAdminWorkspacePinRepository
{
    /// <summary>
    /// Returns all active (<c>!IsDeleted</c>) pinned workspace entries for an admin in a
    /// specific tenant context, ordered by SortOrder ascending.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.AdminWorkspacePin>> GetByAdminIdAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the active (<c>!IsDeleted</c>) pin record for a specific
    /// admin+tenant+workspace combination, or null if not actively pinned.
    /// </summary>
    Task<Identity.Domain.Entities.AdminWorkspacePin?> GetAsync(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the tracked pin record (including soft-deleted rows) for a specific
    /// admin+tenant+workspace combination, or null if no row exists.
    /// </summary>
    Task<Identity.Domain.Entities.AdminWorkspacePin?> GetIncludingDeletedAsync(
        Guid adminId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns true if the admin has any pin row (including soft-deleted rows) in the given
    /// tenant context, so unpinning the last workspace prevents bootstrap re-pinning on next login.
    /// </summary>
    Task<bool> HasAnyPinsAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Reads active (<c>!IsDeleted</c>) pins and overall pin-history presence from one snapshot.
    /// </summary>
    Task<AdminWorkspacePinSnapshot> GetSnapshotForAdminAsync(
        Guid adminId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new pin.</summary>
    Task AddAsync(Identity.Domain.Entities.AdminWorkspacePin pin, CancellationToken ct = default);

    /// <summary>Marks a pin for removal (soft-deleted by <c>BaseDbContext</c> on save).</summary>
    void Remove(Identity.Domain.Entities.AdminWorkspacePin pin);

    /// <summary>
    /// Returns the next available SortOrder computed from active (<c>!IsDeleted</c>) pins only
    /// for a given admin in a given tenant context (max active SortOrder + 10).
    /// </summary>
    Task<int> GetNextSortOrderAsync(Guid adminId, Guid? tenantId, CancellationToken ct = default);
}
