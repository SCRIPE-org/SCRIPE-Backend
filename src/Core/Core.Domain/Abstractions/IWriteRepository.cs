using Core.Domain.Primitives;

namespace Core.Domain.Abstractions;

/// <summary>
/// Write-only repository for command operations. Follows Interface Segregation Principle.
/// </summary>
public interface IWriteRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default);
    void Update(TEntity entity);
    void UpdateRange(IEnumerable<TEntity> entities);
    void Delete(TEntity entity);
    void DeleteRange(IEnumerable<TEntity> entities);
}
