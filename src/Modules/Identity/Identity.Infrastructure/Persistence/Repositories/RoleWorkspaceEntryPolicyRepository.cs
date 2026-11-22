using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// EF Core repository implementation for <see cref="RoleWorkspaceEntryPolicy"/>.
/// </summary>
public class RoleWorkspaceEntryPolicyRepository : IRoleWorkspaceEntryPolicyRepository
{
    private readonly IdentityDbContext _context;

    /// <summary>
    /// Initializes a new instance of <see cref="RoleWorkspaceEntryPolicyRepository"/>.
    /// </summary>
    public RoleWorkspaceEntryPolicyRepository(IdentityDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        return await _context
            .RoleWorkspaceEntryPolicies.AsNoTracking()
            .Include(p => p.Workspace)
            .Include(p => p.MenuItem)
            .Where(p => p.RoleId == roleId && !p.IsDeleted)
            .OrderBy(p => p.WorkspaceId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdsAsync(
        IEnumerable<Guid> roleIds,
        CancellationToken ct = default
    )
    {
        var ids = roleIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await _context
            .RoleWorkspaceEntryPolicies.AsNoTracking()
            .Include(p => p.Workspace)
            .Include(p => p.MenuItem)
            .Where(p => ids.Contains(p.RoleId) && !p.IsDeleted)
            .OrderBy(p => p.RoleId)
            .ThenBy(p => p.WorkspaceId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<RoleWorkspaceEntryPolicy?> GetAsync(
        Guid roleId,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        return await _context.RoleWorkspaceEntryPolicies.FirstOrDefaultAsync(
            p => p.RoleId == roleId && p.WorkspaceId == workspaceId && !p.IsDeleted,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<RoleWorkspaceEntryPolicy?> GetIncludingDeletedAsync(
        Guid roleId,
        Guid workspaceId,
        CancellationToken ct = default
    )
    {
        return await _context.RoleWorkspaceEntryPolicies.FirstOrDefaultAsync(
            p => p.RoleId == roleId && p.WorkspaceId == workspaceId,
            ct
        );
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RoleWorkspaceEntryPolicy>> GetByRoleIdIncludingDeletedAsync(
        Guid roleId,
        CancellationToken ct = default
    )
    {
        return await _context
            .RoleWorkspaceEntryPolicies.Where(p => p.RoleId == roleId)
            .OrderBy(p => p.WorkspaceId)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task AddAsync(RoleWorkspaceEntryPolicy policy, CancellationToken ct = default)
    {
        await _context.RoleWorkspaceEntryPolicies.AddAsync(policy, ct);
    }

    /// <inheritdoc />
    public void Remove(RoleWorkspaceEntryPolicy policy)
    {
        _context.RoleWorkspaceEntryPolicies.Remove(policy);
    }
}
