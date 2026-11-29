using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Venue.Domain.Interfaces;
using Venue.Infrastructure.Persistence;

namespace Venue.Infrastructure.Persistence.Repositories;

using Entity = Venue.Domain.Entities.MaintenanceBlock;

/// <summary>MaintenanceBlock repository implementation.</summary>
public class MaintenanceBlockRepository : Repository<Entity, Guid>, IMaintenanceBlockRepository
{
    /// <summary>Initializes a new instance of the <see cref="MaintenanceBlockRepository"/> class.</summary>
    public MaintenanceBlockRepository(VenueDbContext context)
        : base(context) { }

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetOverlappingAsync(
        Guid resourceId,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    ) =>
        await AsNoTracking()
            .Where(e => e.ResourceId == resourceId && e.StartUtc < endUtc && startUtc < e.EndUtc)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Entity>> GetOverlappingForResourcesAsync(
        IReadOnlyCollection<Guid> resourceIds,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken ct = default
    )
    {
        if (resourceIds.Count == 0)
            return Array.Empty<Entity>();
        return await AsNoTracking()
            .Where(e =>
                resourceIds.Contains(e.ResourceId) && e.StartUtc < endUtc && startUtc < e.EndUtc
            )
            .ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        Guid? resourceId = null,
        CancellationToken ct = default
    )
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = AsNoTracking().Where(e => !e.IsDeleted);
        if (resourceId.HasValue)
            query = query.Where(e => e.ResourceId == resourceId.Value);
        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(e => e.StartUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        return (items, totalCount);
    }

    /// <inheritdoc />
    public Task<int> TryAdvanceVersionAsync(
        Guid id,
        long expectedVersion,
        CancellationToken ct = default
    ) =>
        DbSet
            .Where(e => e.Id == id && e.Version == expectedVersion)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.Version, expectedVersion + 1), ct);

    /// <inheritdoc />
    public Task<Entity?> GetSnapshotAsync(Guid id, CancellationToken ct = default) =>
        AsNoTracking().FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);

    /// <inheritdoc />
    public Task<Entity?> GetForUpdateAsync(Guid id, CancellationToken ct = default) =>
        DbSet.FirstOrDefaultAsync(e => e.Id == id && !e.IsDeleted, ct);
}
