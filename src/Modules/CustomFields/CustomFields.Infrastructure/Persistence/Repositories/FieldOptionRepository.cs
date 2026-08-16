using Core.Infrastructure.Persistence;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using CustomFields.Infrastructure.Persistence;

namespace CustomFields.Infrastructure.Persistence.Repositories;

/// <summary>
/// FieldOption repository implementation (Wave 1 Step 1.2).
/// </summary>
public class FieldOptionRepository : Repository<FieldOption, Guid>, IFieldOptionRepository
{
    public FieldOptionRepository(CustomFieldsDbContext context)
        : base(context) { }
}
