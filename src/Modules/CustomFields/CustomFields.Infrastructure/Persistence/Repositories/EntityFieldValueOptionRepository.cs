using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.EntityFieldValueOption;

/// <summary>
/// EntityFieldValueOption repository implementation (Wave 3.1 Task 8).
/// </summary>
public class EntityFieldValueOptionRepository : Repository<Entity, Guid>, IEntityFieldValueOptionRepository
{
    public EntityFieldValueOptionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByEntityFieldValueIdsAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds, CancellationToken ct = default)
    {
        if (entityFieldValueIds.Count == 0)
        {
            return Array.Empty<Entity>();
        }

        return await AsQueryable()
            .Where(o => entityFieldValueIds.Contains(o.EntityFieldValueId))
            .ToListAsync(ct);
    }
}
