using System.Linq.Expressions;
using Core.Domain.Primitives;

namespace Core.Domain.Abstractions;

/// <summary>
/// Read-only repository for query operations. Follows Interface Segregation Principle.
/// </summary>
/// <typeparam name="TEntity">Entity type</typeparam>
/// <typeparam name="TId">Entity ID type</typeparam>
public interface IReadRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    /// <summary>
    /// Get entity by ID
    /// </summary>
    Task<TEntity?> GetByIdAsync(TId id, CancellationToken ct = default);

    /// <summary>
    /// Get entity by ID with related entities
    /// </summary>
    Task<TEntity?> GetByIdAsync(TId id, string[] includes, CancellationToken ct = default);

    /// <summary>
    /// Get all entities
    /// </summary>
    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default);

    /// <summary>
    /// Get all entities with includes
    /// </summary>
    Task<IReadOnlyList<TEntity>> GetAllAsync(string[] includes, CancellationToken ct = default);

    /// <summary>
    /// Find entities matching predicate
    /// </summary>
    Task<IReadOnlyList<TEntity>> FindAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Check if any entity matches predicate
    /// </summary>
    Task<bool> ExistsAsync(Expression<Func<TEntity, bool>> predicate, CancellationToken ct = default);

    /// <summary>
    /// Count entities matching predicate
    /// </summary>
    Task<int> CountAsync(Expression<Func<TEntity, bool>>? predicate = null, CancellationToken ct = default);
}

/// <summary>
/// Write-only repository for command operations. Follows Interface Segregation Principle.
/// </summary>
/// <typeparam name="TEntity">Entity type</typeparam>
/// <typeparam name="TId">Entity ID type</typeparam>
public interface IWriteRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    /// <summary>
    /// Add a new entity
    /// </summary>
    Task<TEntity> AddAsync(TEntity entity, CancellationToken ct = default);

    /// <summary>
    /// Add multiple entities
    /// </summary>
    Task AddRangeAsync(IEnumerable<TEntity> entities, CancellationToken ct = default);

    /// <summary>
    /// Update an existing entity
    /// </summary>
    void Update(TEntity entity);

    /// <summary>
    /// Update multiple entities
    /// </summary>
    void UpdateRange(IEnumerable<TEntity> entities);

    /// <summary>
    /// Delete an entity (hard delete)
    /// </summary>
    void Delete(TEntity entity);

    /// <summary>
    /// Delete multiple entities (hard delete)
    /// </summary>
    void DeleteRange(IEnumerable<TEntity> entities);
}

/// <summary>
/// Full repository with both read and write operations.
/// </summary>
/// <typeparam name="TEntity">Entity type</typeparam>
/// <typeparam name="TId">Entity ID type</typeparam>
public interface IRepository<TEntity, TId> : IReadRepository<TEntity, TId>, IWriteRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    /// <summary>
    /// Get queryable for complex queries. Use sparingly.
    /// </summary>
    IQueryable<TEntity> AsQueryable();

    /// <summary>
    /// Get queryable without tracking for read-only scenarios
    /// </summary>
    IQueryable<TEntity> AsNoTracking();
}
