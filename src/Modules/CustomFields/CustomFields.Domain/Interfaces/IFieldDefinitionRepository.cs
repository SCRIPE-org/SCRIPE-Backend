using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldDefinition repository interface (Wave 1 Step 1.2, design spec §8).
/// </summary>
public interface IFieldDefinitionRepository : IRepository<FieldDefinition, Guid>
{
    /// <summary>
    /// Every FieldDefinition.Id currently in the table, across ALL tenants
    /// (IgnoreQueryFilters — this backfill is a deliberate cross-tenant sweep,
    /// see this plan's Global Constraints / H7). Used as the sole idempotency
    /// check: FieldDefinition.Id is the source CustomField.Id reused verbatim
    /// (design spec analysis doc, ruling D2), so a re-run skips any source row
    /// whose id already appears here.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAllIdsIgnoringTenantAsync(CancellationToken ct = default);
}
