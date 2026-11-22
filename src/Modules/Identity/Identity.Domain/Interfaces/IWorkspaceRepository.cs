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
    Task<Workspace?> GetByKeyAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all enabled workspaces ordered by SortOrder ascending.
    /// Used by the Workspace API endpoint and the WorkspaceProvider.
    /// </summary>
    Task<List<Workspace>> GetAllEnabledAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all workspaces (including disabled) for the SuperAdmin management page.
    /// </summary>
    new Task<List<Workspace>> GetAllAsync(CancellationToken cancellationToken = default);
}
