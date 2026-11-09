using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldDefinition repository implementation (Wave 1 Step 1.2).
/// </summary>
public class FieldDefinitionRepository
    : Repository<FieldDefinition, Guid>,
        IFieldDefinitionRepository
{
    public FieldDefinitionRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters().Select(d => d.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldDefinition>> GetByIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters().Where(d => ids.Contains(d.Id)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FieldDefinition>> GetByFieldGroupIdIgnoringTenantAsync(
        Guid fieldGroupId,
        CancellationToken ct = default
    )
    {
        // Tracked (not AsNoTrackingIgnoreFilters) -- DeleteFieldGroupCommandHandler mutates
        // FieldGroupId on every row this returns and calls Update() against the SAME
        // repository/DbContext in the SAME SaveChangesAsync call, same shape as every other
        // handler in this module that loads-then-mutates-then-Update()s within one request.
        return await AsQueryableIgnoreFilters()
            .Where(d => d.FieldGroupId == fieldGroupId)
            .ToListAsync(ct);
    }
}
