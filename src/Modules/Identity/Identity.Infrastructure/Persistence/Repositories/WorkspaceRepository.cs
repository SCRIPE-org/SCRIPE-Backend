using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class WorkspaceRepository : Repository<Workspace, Guid>, IWorkspaceRepository
{
    public WorkspaceRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<Workspace?> GetByKeyAsync(string key, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key == key && !w.IsDeleted, ct);
    }

    public async Task<List<Workspace>> GetAllEnabledAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(w => !w.IsDeleted && w.IsEnabled)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(ct);
    }

    public async Task<List<Workspace>> GetAllAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(w => !w.IsDeleted)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(ct);
    }
}
