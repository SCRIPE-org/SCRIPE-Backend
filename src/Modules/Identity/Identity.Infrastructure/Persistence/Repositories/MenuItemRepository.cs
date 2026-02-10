using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

public class MenuItemRepository : Repository<MenuItem, Guid>, IMenuItemRepository
{
    public MenuItemRepository(IdentityDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<MenuItem>> GetAllActiveAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(m => !m.IsDeleted && m.IsActive)
            .OrderBy(m => m.Order)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<MenuItem>> GetAllIncludingInactiveAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking().Where(m => !m.IsDeleted).OrderBy(m => m.Order).ToListAsync(ct);
    }

    public async Task<MenuItem?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(m => m.Slug == slug && !m.IsDeleted, ct);
    }

    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .AnyAsync(
                m =>
                    m.Slug == slug
                    && !m.IsDeleted
                    && (!excludeId.HasValue || m.Id != excludeId.Value),
                ct
            );
    }
}
