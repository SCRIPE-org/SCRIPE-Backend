using System.Linq.Expressions;
using Academy.Application.Abstractions;
using Core.Domain.Primitives;
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// Academy repository implementation wrapping AcademyDbContext.
/// </summary>
public sealed class AcademyRepository<TEntity>
    : Repository<TEntity, Guid>,
        IAcademyRepository<TEntity>
    where TEntity : Entity<Guid>
{
    public AcademyRepository(AcademyDbContext context)
        : base(context) { }

    public Task<TEntity?> FirstOrDefaultIgnoreFiltersAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    ) => AsNoTrackingIgnoreFilters().FirstOrDefaultAsync(predicate, ct);

    public async Task<IReadOnlyDictionary<Guid, TEntity>?> FindByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        if (ids.Count == 0)
            return new Dictionary<Guid, TEntity>();

        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToList();
        if (distinctIds.Count == 0)
            return new Dictionary<Guid, TEntity>();

        var result = new Dictionary<Guid, TEntity>(distinctIds.Count);
        foreach (var batch in distinctIds.Chunk(500))
        {
            var chunkRows = await AsNoTracking().Where(e => batch.Contains(e.Id)).ToListAsync(ct);
            foreach (var row in chunkRows)
                result.TryAdd(row.Id, row);
        }

        return result;
    }
}
