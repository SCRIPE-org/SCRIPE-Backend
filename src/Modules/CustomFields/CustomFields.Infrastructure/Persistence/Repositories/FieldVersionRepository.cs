using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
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
        IReadOnlyCollection<Guid> fieldDefinitionIds,
        CancellationToken ct = default
    )
    {
        return await AsNoTrackingIgnoreFilters()
            .Where(v => fieldDefinitionIds.Contains(v.FieldDefinitionId))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetIdsByDefinitionIdIncludingDeletedAsync(
        Guid fieldDefinitionId,
        CancellationToken ct = default
    )
    {
        // DbSet directly: every base helper appends !IsDeleted, which is what this skips.
        // IgnoreQueryFilters is NOT called, so the tenant filter still applies.
        return await DbSet
            .AsNoTracking()
            .Where(v => v.FieldDefinitionId == fieldDefinitionId)
            .Select(v => v.Id)
            .ToListAsync(ct);
    }

    public void UpdateValueTypeWithConcurrencyToken(
        FieldVersion version,
        CustomFieldValueType newValueType
    )
    {
        var entry = Context.Entry(version);
        if (entry.State == EntityState.Detached)
        {
            var expectedStamp = version.ConcurrencyStamp;
            DbSet.Attach(version);
            entry.Property(v => v.ConcurrencyStamp).OriginalValue = expectedStamp;
        }

        version.ValueType = newValueType;
        version.ConcurrencyStamp = Guid.NewGuid();
        entry.Property(v => v.ValueType).IsModified = true;
        entry.Property(v => v.ConcurrencyStamp).IsModified = true;
    }
}
