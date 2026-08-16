using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldVersion repository interface (Wave 1 Step 1.2/1.3, design spec §8).
/// </summary>
public interface IFieldVersionRepository : IRepository<FieldVersion, Guid>
{
    /// <summary>
    /// Every FieldVersion whose FieldDefinitionId is in the given set,
    /// across ALL tenants (IgnoreQueryFilters -- callers already know which
    /// tenant's rows they want from the FieldDefinitionId set itself, same
    /// reasoning as every other cross-tenant read in this module). Loaded
    /// ONCE per caller, in bulk -- never call this per-definition inside a
    /// loop (Wave 1 Step 1.3's SaveEntityCustomFieldValuesCommandHandler
    /// loads every active definition's version in a single request-scoped
    /// call before its per-definition loop starts).
    /// </summary>
    Task<IReadOnlyList<FieldVersion>> GetByDefinitionIdsAsync(
        IReadOnlyCollection<Guid> fieldDefinitionIds,
        CancellationToken ct = default);
}
