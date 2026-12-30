using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for managing per-operator personal workspace start-page preferences
/// (<see cref="UserWorkspaceEntryPreference"/>) scoped by operating context.
/// </summary>
public interface IUserWorkspaceEntryPreferenceRepository
{
    /// <summary>
    /// Gets all active (non-deleted) workspace entry preferences for an operator in a specific context
    /// (<c>"platform"</c> or lowercase tenant GUID <c>"D"</c>), read-only.
    /// </summary>
    Task<IReadOnlyList<UserWorkspaceEntryPreference>> GetByUserAndContextAsync(
        Guid userId,
        string contextKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets all active (non-deleted) workspace entry preferences across all contexts for an operator (read-only).
    /// </summary>
    Task<IReadOnlyList<UserWorkspaceEntryPreference>> GetByUserIdAsync(
        Guid userId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked active preference for <paramref name="userId"/>, <paramref name="contextKey"/>, and <paramref name="workspaceId"/>.
    /// </summary>
    Task<UserWorkspaceEntryPreference?> GetAsync(
        Guid userId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked preference including soft-deleted rows for <paramref name="userId"/>, <paramref name="contextKey"/>,
    /// and <paramref name="workspaceId"/>, supporting safe in-place reactivation under <c>UX_USER_WS_ENTRY_PREF</c>.
    /// </summary>
    Task<UserWorkspaceEntryPreference?> GetIncludingDeletedAsync(
        Guid userId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>Adds a new operator workspace entry preference record to the persistence context.</summary>
    Task AddAsync(UserWorkspaceEntryPreference preference, CancellationToken ct = default);

    /// <summary>Removes (soft-deletes via DbContext interceptor) an operator workspace entry preference record.</summary>
    void Remove(UserWorkspaceEntryPreference preference);
}
