using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class PageDefinitionRepository : Repository<PageDefinition, Guid>, IPageDefinitionRepository
{
    public PageDefinitionRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<PageDefinition>> GetAllActiveAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted)
            .OrderBy(p => p.Order)
            .ToListAsync(ct);
    }

    public async Task<PageDefinition?> GetByHrefAsync(string href, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(p => p.Href == href && !p.IsDeleted, ct);
    }
}
