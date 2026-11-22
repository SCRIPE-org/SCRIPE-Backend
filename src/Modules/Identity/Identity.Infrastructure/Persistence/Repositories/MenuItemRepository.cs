using Core.Application.Abstractions;
using Core.Domain.Specifications;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Menu Item Repository component within the identity, billing, or system layers.
/// </summary>
public class MenuItemRepository : Repository<MenuItem, Guid>, IMenuItemRepository
{
    private const string ActiveMenuItemsCacheKey = "Identity:StaticCatalog:MenuItems:Active";
    private static readonly TimeSpan StaticCatalogTtl = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache? _memoryCache;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;

    /// <summary>
    /// Initializes a new instance of <see cref="MenuItemRepository"/>.
    /// </summary>
    public MenuItemRepository(
        IdentityDbContext context,
        IMemoryCache? memoryCache = null,
        IStaticNavigationCatalogInvalidator? catalogInvalidator = null
    )
        : base(context)
    {
        _memoryCache = memoryCache;
        _catalogInvalidator = catalogInvalidator;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MenuItem>> GetAllActiveAsync(CancellationToken ct = default)
    {
        if (
            _memoryCache is not null
            && _memoryCache.TryGetValue(
                ActiveMenuItemsCacheKey,
                out IReadOnlyList<MenuItem>? cached
            )
            && cached is not null
        )
        {
            return cached.ToList();
        }

        var items = await AsNoTracking()
            .Where(new ActiveAndNotDeletedSpec<MenuItem>())
            .OrderBy(m => m.Order)
            .ToListAsync(ct);

        if (_memoryCache is not null)
        {
            var options = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = StaticCatalogTtl,
            };
            if (_catalogInvalidator is not null)
                options.AddExpirationToken(_catalogInvalidator.GetMenuItemsChangeToken());

            _memoryCache.Set<IReadOnlyList<MenuItem>>(ActiveMenuItemsCacheKey, items, options);
        }

        return items.ToList();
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
        if (string.IsNullOrWhiteSpace(slug))
            return null;

        var normalized = slug.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .FirstOrDefaultAsync(m => !m.IsDeleted && m.Slug.ToLower() == normalized, ct);
    }

    /// <inheritdoc />
    public async Task<bool> SlugExistsAsync(
        string slug,
        Guid? excludeId = null,
        CancellationToken ct = default
    )
    {
        if (string.IsNullOrWhiteSpace(slug))
            return false;

        var normalized = slug.Trim().ToLowerInvariant();
        return await AsNoTracking()
            .AnyAsync(
                m =>
                    !m.IsDeleted
                    && m.Slug.ToLower() == normalized
                    && (!excludeId.HasValue || m.Id != excludeId.Value),
                ct
            );
    }
}
