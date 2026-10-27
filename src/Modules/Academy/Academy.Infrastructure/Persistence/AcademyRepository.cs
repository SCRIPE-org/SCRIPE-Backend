using Academy.Application.Abstractions;
using Core.Domain.Primitives;
using Core.Infrastructure.Persistence;

namespace Academy.Infrastructure.Persistence;

/// <summary>
/// Academy repository implementation wrapping AcademyDbContext.
/// </summary>
public sealed class AcademyRepository<TEntity> : Repository<TEntity, Guid>, IAcademyRepository<TEntity>
    where TEntity : Entity<Guid>
{
    public AcademyRepository(AcademyDbContext context) : base(context)
    {
    }
}
