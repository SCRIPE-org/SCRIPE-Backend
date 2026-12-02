using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository contract for managing per-administrator personal workspace start-page preferences
/// (<see cref="AdminWorkspaceEntryPreference"/>) scoped by operating context.
/// </summary>
public interface IAdminWorkspaceEntryPreferenceRepository
{
    /// <summary>
    /// Gets all active (non-deleted) workspace entry preferences for an administrator in a specific context
    /// (<c>"platform"</c> or lowercase tenant GUID <c>"D"</c>), read-only.
    /// </summary>
    Task<IReadOnlyList<AdminWorkspaceEntryPreference>> GetByAdminAndContextAsync(
        Guid adminId,
        string contextKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets all active (non-deleted) workspace entry preferences across all contexts for an administrator (read-only).
    /// </summary>
    Task<IReadOnlyList<AdminWorkspaceEntryPreference>> GetByAdminIdAsync(
        Guid adminId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked active preference for <paramref name="adminId"/>, <paramref name="contextKey"/>, and <paramref name="workspaceId"/>.
    /// </summary>
    Task<AdminWorkspaceEntryPreference?> GetAsync(
        Guid adminId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets a tracked preference including soft-deleted rows for <paramref name="adminId"/>, <paramref name="contextKey"/>,
    /// and <paramref name="workspaceId"/>, supporting safe in-place reactivation under <c>UX_ADMIN_WS_ENTRY_PREF</c>.
    /// </summary>
    Task<AdminWorkspaceEntryPreference?> GetIncludingDeletedAsync(
        Guid adminId,
        string contextKey,
        Guid workspaceId,
        CancellationToken ct = default
    );

    /// <summary>Adds a new administrator workspace entry preference record to the persistence context.</summary>
    Task AddAsync(AdminWorkspaceEntryPreference preference, CancellationToken ct = default);

    /// <summary>Removes (soft-deletes via DbContext interceptor) an administrator workspace entry preference record.</summary>
    void Remove(AdminWorkspaceEntryPreference preference);
}
