using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldVersion repository implementation (Wave 1 Step 1.2).
/// </summary>
public class FieldVersionRepository : Repository<FieldVersion, Guid>, IFieldVersionRepository
{
    public FieldVersionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldVersion>> GetByDefinitionIdsAsync(
        IReadOnlyCollection<Guid> fieldDefinitionIds, CancellationToken ct = default)
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(v => fieldDefinitionIds.Contains(v.FieldDefinitionId))
            .ToListAsync(ct);
    }
}
