using System.Linq.Expressions;
using Core.Domain.Primitives;

namespace Core.Domain.Abstractions;

/// <summary>
/// Read-only repository for query operations. Follows Interface Segregation Principle.
/// </summary>
public interface IReadRepository<TEntity, TId>
    where TEntity : Entity<TId>
    where TId : struct
{
    Task<TEntity?> GetByIdAsync(TId id, CancellationToken ct = default);
    Task<TEntity?> GetByIdAsync(TId id, string[] includes, CancellationToken ct = default);
    Task<IReadOnlyList<TEntity>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<TEntity>> GetAllAsync(string[] includes, CancellationToken ct = default);
    Task<IReadOnlyList<TEntity>> FindAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    );
    Task<bool> ExistsAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    );
    Task<int> CountAsync(
        Expression<Func<TEntity, bool>>? predicate = null,
        CancellationToken ct = default
    );

    // ─── Specification overloads ────────────────────────────────
    Task<IReadOnlyList<TEntity>> FindAsync(
        ISpecification<TEntity> spec,
        CancellationToken ct = default
    );
    Task<bool> ExistsAsync(ISpecification<TEntity> spec, CancellationToken ct = default);
    Task<int> CountAsync(ISpecification<TEntity> spec, CancellationToken ct = default);
}
