using Core.Infrastructure.Persistence;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

using Entity = CustomFields.Domain.Entities.CustomFieldValue;

/// <summary>
/// CustomFieldValue repository implementation. All queries run under the
/// CustomFieldsDbContext global tenant filter, so results are scoped to the
/// active tenant automatically.
/// </summary>
public class CustomFieldValueRepository : Repository<Entity, Guid>, ICustomFieldValueRepository
{
    public CustomFieldValueRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Entity>> GetByOwnerAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(v => v.EntityTypeKey == entityTypeKey && v.OwnerEntityId == ownerId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnerIgnoringTenantAsync(
        string entityTypeKey,
        Guid ownerId,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(v => v.EntityTypeKey == entityTypeKey && v.OwnerEntityId == ownerId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnersAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    )
    {
        return await AsQueryable()
            .Where(v =>
                v.EntityTypeKey == entityTypeKey
                && ownerIds.Contains(v.OwnerEntityId)
                && !v.IsDeleted
            )
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Entity>> GetByOwnersIgnoringTenantAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> ownerIds,
        CancellationToken ct = default
    )
    {
        return await AsQueryableIgnoreFilters()
            .Where(v => v.EntityTypeKey == entityTypeKey && ownerIds.Contains(v.OwnerEntityId))
            .ToListAsync(ct);
    }

    public async Task<int> CountForFieldAsync(Guid customFieldId, CancellationToken ct = default) =>
        // Tenant filter and !IsDeleted both applied by the base helper.
        await AsNoTracking().CountAsync(v => v.CustomFieldId == customFieldId, ct);

    public async Task<int> CountForFieldIgnoringTenantAsync(
        Guid customFieldId,
        CancellationToken ct = default
    ) =>
        // Tenant filter dropped, !IsDeleted kept. Correct only for a platform-owned definition.
        await AsNoTrackingIgnoreFilters().CountAsync(v => v.CustomFieldId == customFieldId, ct);
}
