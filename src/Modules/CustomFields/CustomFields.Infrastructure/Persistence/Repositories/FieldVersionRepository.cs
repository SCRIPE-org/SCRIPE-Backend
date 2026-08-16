using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldVersion repository implementation (Wave 1 Step 1.2).
/// </summary>
public class FieldVersionRepository : Repository<FieldVersion, Guid>, IFieldVersionRepository
{
    public FieldVersionRepository(CustomFieldsDbContext context)
        : base(context) { }
}
