using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldVersion repository interface (Wave 1 Step 1.2, design spec §8).
/// No extra members beyond the generic base — every FieldVersion this plan
/// creates is always created together with its parent FieldDefinition in the
/// same operation, so FieldDefinitionRepository's id check is sufficient
/// idempotency coverage for this table too.
/// </summary>
public interface IFieldVersionRepository : IRepository<FieldVersion, Guid>
{
}
