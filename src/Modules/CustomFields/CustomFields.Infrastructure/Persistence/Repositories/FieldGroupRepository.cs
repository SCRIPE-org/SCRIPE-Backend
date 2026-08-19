using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldGroup repository implementation (Wave 5 row 5.2).
/// </summary>
public class FieldGroupRepository : Repository<FieldGroup, Guid>, IFieldGroupRepository
{
    public FieldGroupRepository(CustomFieldsDbContext context)
        : base(context) { }

    public async Task<IReadOnlyList<FieldGroup>> GetByEntityTypeAsync(
        string entityTypeKey, CancellationToken ct = default)
    {
        return await AsQueryable()
            .Where(g => g.EntityTypeKey == entityTypeKey)
            .OrderBy(g => g.SortOrder)
            .ThenBy(g => g.LabelEn)
            .ToListAsync(ct);
    }
}
