using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for managing per-role workspace entry start-page policies (<see cref="RoleWorkspaceEntryPolicy"/>).
/// </summary>
public interface IRoleWorkspaceEntryPolicyRepository
{
    /// <summary>
    /// Gets all active (non-deleted) workspace entry policies for a single role, ordered deterministically,
    /// including <see cref="RoleWorkspaceEntryPolicy.Workspace"/> and <see cref="RoleWorkspaceEntryPolicy.MenuItem"/> navigations (read-only).
    /// </summary>
    Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets all active (non-deleted) workspace entry policies across a batch of role IDs for read-only
    /// menu and landing evaluation.
    /// </summary>
    Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdsAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked active policy for the given <paramref name="roleId"/> and <paramref name="workspaceId"/>, or <c>null</c>.
    /// </summary>
    Task<RoleWorkspaceEntryPolicy?> GetAsync(
        Guid roleId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked policy including soft-deleted rows for the given <paramref name="roleId"/> and <paramref name="workspaceId"/>,
    /// supporting safe in-place reactivation under <c>UX_ROLE_WS_ENTRY_POL</c>.
    /// </summary>
    Task<RoleWorkspaceEntryPolicy?> GetIncludingDeletedAsync(
        Guid roleId,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets all tracked policies for a single role, including soft-deleted rows, enabling atomic diff/reactivation
    /// during bulk policy upserts.
    /// </summary>
    Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdIncludingDeletedAsync(
        Guid roleId,
        CancellationToken ct = default
    );

    /// <summary>Adds a new workspace entry policy record to the persistence context.</summary>
    Task AddAsync(RoleWorkspaceEntryPolicy policy, CancellationToken ct = default);

    /// <summary>Removes (soft-deletes via DbContext interceptor) a workspace entry policy record.</summary>
    void Remove(RoleWorkspaceEntryPolicy policy);
}
