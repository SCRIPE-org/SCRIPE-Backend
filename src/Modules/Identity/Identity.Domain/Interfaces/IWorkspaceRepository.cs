using Core.Domain.Abstractions;
using Identity.Domain.Entities;

namespace Identity.Domain.Interfaces;

/// <summary>
/// Repository for Workspace entities.
/// Follows the standard repository pattern — implementations live in Identity.Infrastructure.
/// </summary>
public interface IWorkspaceRepository : IRepository<Workspace, Guid>
{
    /// <summary>
    /// Finds a workspace by its stable natural key (e.g. "admin", "crm").
    /// Returns null if not found.
    /// </summary>
    Task<Workspace?> GetByKeyAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Returns all enabled workspaces ordered by SortOrder ascending.
    /// Used by the Workspace API endpoint and the WorkspaceProvider.
    /// </summary>
    Task<List<Workspace>> GetAllEnabledAsync(CancellationToken ct = default);
    new

        /// <summary>
        /// Returns all workspaces (including disabled) for the SuperAdmin management page.
        /// </summary>
        Task<List<Workspace>> GetAllAsync(CancellationToken ct = default);
}
