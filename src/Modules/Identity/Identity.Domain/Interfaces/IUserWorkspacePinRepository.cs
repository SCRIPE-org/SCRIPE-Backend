namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for user workspace pins.
/// All queries are scoped by (UserId, TenantId) — each user has isolated
/// pin sets per tenant context. TenantId = null means platform-level pins.
/// </summary>
public interface IUserWorkspacePinRepository
{
    /// <summary>
    /// Returns all active (<c>!IsDeleted</c>) pinned workspace entries for a user in a
    /// specific tenant context, ordered by SortOrder ascending.
    /// </summary>
    Task<IReadOnlyList<Identity.Domain.Entities.UserWorkspacePin>> GetByUserIdAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the active (<c>!IsDeleted</c>) pin record for a specific
    /// user+tenant+workspace combination, or null if not actively pinned.
    /// </summary>
    Task<Identity.Domain.Entities.UserWorkspacePin?> GetAsync(
        Guid userId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns the tracked pin record (including soft-deleted rows) for a specific
    /// user+tenant+workspace combination, or null if no row exists.
    /// </summary>
    Task<Identity.Domain.Entities.UserWorkspacePin?> GetIncludingDeletedAsync(
        Guid userId,
        Guid? tenantId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Returns true if the user has any pin row (including soft-deleted rows) in the given
    /// tenant context, so unpinning the last workspace prevents bootstrap re-pinning on next login.
    /// </summary>
    Task<bool> HasAnyPinsAsync(Guid userId, Guid? tenantId, CancellationToken ct = default);

    /// <summary>
    /// Reads active (<c>!IsDeleted</c>) pins and overall pin-history presence from one snapshot.
    /// </summary>
    Task<UserWorkspacePinSnapshot> GetSnapshotForUserAsync(
        Guid userId,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>Persists a new pin.</summary>
    Task AddAsync(Identity.Domain.Entities.UserWorkspacePin pin, CancellationToken ct = default);

    /// <summary>Marks a pin for removal (soft-deleted by <c>BaseDbContext</c> on save).</summary>
    void Remove(Identity.Domain.Entities.UserWorkspacePin pin);

    /// <summary>
    /// Returns the next available SortOrder computed from active (<c>!IsDeleted</c>) pins only
    /// for a given user in a given tenant context (max active SortOrder + 10).
    /// </summary>
    Task<int> GetNextSortOrderAsync(Guid userId, Guid? tenantId, CancellationToken ct = default);
}
