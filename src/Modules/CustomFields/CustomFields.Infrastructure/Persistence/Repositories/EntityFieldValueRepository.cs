using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.EntityFieldValue;

/// <summary>
/// EntityFieldValue repository implementation (Wave 1 Step 1.3).
/// </summary>
public class EntityFieldValueRepository : Repository<Entity, Guid>, IEntityFieldValueRepository
{
    public EntityFieldValueRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey, Guid ownerId, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Where(v => v.EntityTypeKey == entityTypeKey && v.OwnerEntityId == ownerId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey, IReadOnlyCollection<Guid> ownerIds, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Where(v => v.EntityTypeKey == entityTypeKey && ownerIds.Contains(v.OwnerEntityId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Select(v => v.Id)
            .ToListAsync(ct);
    }
}
