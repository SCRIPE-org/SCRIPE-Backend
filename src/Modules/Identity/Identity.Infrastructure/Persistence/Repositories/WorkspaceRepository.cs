using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Repository implementation for managing database operations on Workspace entities.
/// </summary>
public class WorkspaceRepository : Repository<Workspace, Guid>, IWorkspaceRepository
{
    public WorkspaceRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Workspace?> GetByKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key == key && !w.IsDeleted, cancellationToken);
    }

    public async Task<List<Workspace>> GetAllEnabledAsync(CancellationToken cancellationToken = default)
    {
        return await AsNoTracking()
            .Where(w => !w.IsDeleted && w.IsEnabled)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(cancellationToken);
    }

    public new async Task<List<Workspace>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await AsNoTracking()
            .Where(w => !w.IsDeleted)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(cancellationToken);
    }
}
