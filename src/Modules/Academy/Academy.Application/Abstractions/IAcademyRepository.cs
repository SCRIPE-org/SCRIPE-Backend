using System.Linq.Expressions;
using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace Academy.Application.Abstractions;

/// <summary>
/// Academy-specific repository interface wrapping entity access on AcademyDbContext.
/// </summary>
/// <typeparam name="TEntity">Academy domain entity</typeparam>
public interface IAcademyRepository<TEntity> : IRepository<TEntity, Guid>
    where TEntity : Entity<Guid>
{
    Task<TEntity?> FirstOrDefaultIgnoreFiltersAsync(
        Expression<Func<TEntity, bool>> predicate,
        CancellationToken ct = default
    );

    /// <summary>
    /// Batch-loads entities by identifier with AsNoTracking and Oracle-safe IN chunking.
    /// Returns <see langword="null"/> only on default/unconfigured test doubles.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, TEntity>?> FindByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    ) => Task.FromResult<IReadOnlyDictionary<Guid, TEntity>?>(null);
}
