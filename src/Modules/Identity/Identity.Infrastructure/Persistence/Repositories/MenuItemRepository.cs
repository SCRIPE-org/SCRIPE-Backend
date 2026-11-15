using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Menu Item Repository component within the identity, billing, or system layers.
/// </summary>
public class MenuItemRepository : Repository<MenuItem, Guid>, IMenuItemRepository
{
    /// <summary>
    /// Initializes a new instance of <see cref="MenuItemRepository"/>.
    /// </summary>
    public MenuItemRepository(IdentityDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuItem>> GetAllActiveAsync(CancellationToken ct = default)
    {
        return await AsNoTracking()
            .Where(new ActiveAndNotDeletedSpec<MenuItem>())
            .OrderBy(m => m.Order)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuItem>> GetAllIncludingInactiveAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTracking()
            .Where(new NotDeletedSpec<MenuItem>())
            .OrderBy(m => m.Order)
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<MenuItem?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        return await AsNoTracking().FirstOrDefaultAsync(m => m.Slug == slug && !m.IsDeleted, ct);
    }

    /// <inheritdoc />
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
