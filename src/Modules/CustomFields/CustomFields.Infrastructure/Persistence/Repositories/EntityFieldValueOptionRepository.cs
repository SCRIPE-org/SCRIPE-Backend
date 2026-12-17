using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.EntityFieldValueOption;

/// <summary>
/// EntityFieldValueOption repository implementation (Wave 3.1 Task 8).
/// </summary>
public class EntityFieldValueOptionRepository
    : Repository<Entity, Guid>,
        IEntityFieldValueOptionRepository
{
    public EntityFieldValueOptionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByEntityFieldValueIdsAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default
    )
    {
        if (entityFieldValueIds.Count == 0)
        {
            return Array.Empty<Entity>();
        }

        return await AsQueryable()
            .Where(o => entityFieldValueIds.Contains(o.EntityFieldValueId))
            .ToListAsync(ct);
    }

    public async Task<
        IReadOnlyDictionary<Guid, IReadOnlyList<Guid>>
    > GetOptionIdsByValueIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default
    )
    {
        if (entityFieldValueIds.Count == 0)
        {
            return new Dictionary<Guid, IReadOnlyList<Guid>>();
        }

        var rows = await AsNoTrackingIgnoreFilters()
            .Where(o => entityFieldValueIds.Contains(o.EntityFieldValueId))
            .OrderBy(o => o.EntityFieldValueId)
            .ThenBy(o => o.Id)
            .Select(o => new { o.EntityFieldValueId, o.FieldOptionId })
            .ToListAsync(ct);

        return rows.GroupBy(r => r.EntityFieldValueId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<Guid>)g.Select(r => r.FieldOptionId).ToList()
            );
    }

    public async Task<IReadOnlyList<Entity>> GetByEntityFieldValueIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> entityFieldValueIds,
        CancellationToken ct = default
    )
    {
        if (entityFieldValueIds.Count == 0)
        {
            return Array.Empty<Entity>();
        }

        var results = new List<Entity>();
        foreach (var parentChunk in entityFieldValueIds.Chunk(500))
        {
            var chunkChildren = await AsNoTrackingIgnoreFilters()
                .Where(o => !o.IsDeleted && parentChunk.Contains(o.EntityFieldValueId))
                .ToListAsync(ct);
            results.AddRange(chunkChildren);
        }

        return results;
    }
}
