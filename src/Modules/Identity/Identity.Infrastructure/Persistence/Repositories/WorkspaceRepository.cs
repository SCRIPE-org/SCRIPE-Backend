using Core.Application.Abstractions;
using Core.Infrastructure.Persistence;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Infrastructure.Persistence.Repositories;

/// <summary>
/// Defines utility methods and parameters for the Workspace Repository component within the identity, billing, or system layers.
/// </summary>
public class WorkspaceRepository : Repository<Workspace, Guid>, IWorkspaceRepository
{
    private const string EnabledWorkspacesCacheKey = "Identity:StaticCatalog:Workspaces:Enabled";
    private static readonly TimeSpan StaticCatalogTtl = TimeSpan.FromSeconds(60);

    private readonly IMemoryCache? _memoryCache;
    private readonly IStaticNavigationCatalogInvalidator? _catalogInvalidator;

    /// <summary>
    /// Initializes a new instance of <see cref="WorkspaceRepository"/>.
    /// </summary>
    public WorkspaceRepository(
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
    public async Task<Workspace?> GetByKeyAsync(
        string key,
        CancellationToken cancellationToken = default
    )
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(w => w.Key == key && !w.IsDeleted, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<List<Workspace>> GetAllEnabledAsync(
        CancellationToken cancellationToken = default
    )
    {
        if (
            _memoryCache is not null
            && _memoryCache.TryGetValue(EnabledWorkspacesCacheKey, out List<Workspace>? cached)
            && cached is not null
        )
        {
            return cached.ToList();
        }

        var items = await AsNoTracking()
            .Where(w => !w.IsDeleted && w.IsEnabled)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(cancellationToken);

        if (_memoryCache is not null)
        {
            var options = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = StaticCatalogTtl,
            };
            if (_catalogInvalidator is not null)
                options.AddExpirationToken(_catalogInvalidator.GetWorkspacesChangeToken());

            _memoryCache.Set(EnabledWorkspacesCacheKey, items, options);
        }

        return items.ToList();
    }

    /// <inheritdoc />
    public new async Task<List<Workspace>> GetAllAsync(
        CancellationToken cancellationToken = default
    )
    {
        return await AsNoTracking()
            .Where(w => !w.IsDeleted)
            .OrderBy(w => w.SortOrder)
            .ThenBy(w => w.NameEn)
            .ToListAsync(cancellationToken);
    }
}
