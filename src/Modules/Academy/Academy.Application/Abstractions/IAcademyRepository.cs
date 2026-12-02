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
}
