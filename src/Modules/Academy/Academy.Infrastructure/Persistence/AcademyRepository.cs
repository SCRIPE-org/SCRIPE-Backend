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
}
