using Core.Domain.Primitives;

namespace Core.Domain.Abstractions;

/// <summary>
/// Full repository with both read and write operations.
/// </summary>
public interface IRepository<TEntity, TId>
    : IReadRepository<TEntity, TId>,
        IWriteRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    IQueryable<TEntity> AsQueryable();
    IQueryable<TEntity> AsNoTracking();
    IQueryable<TEntity> AsQueryableIgnoreFilters();
    IQueryable<TEntity> AsNoTrackingIgnoreFilters();
}
