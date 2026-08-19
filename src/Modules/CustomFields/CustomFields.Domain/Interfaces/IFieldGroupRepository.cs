using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

/// <summary>
/// FieldGroup repository interface (Wave 5 row 5.2). FieldGroup shipped as an inert
/// stub in Wave 1.1 -- this is its first read/write path.
/// </summary>
public interface IFieldGroupRepository : IRepository<FieldGroup, Guid>
{
    /// <summary>
    /// Every non-deleted group for one entity type, ordered by SortOrder then LabelEn --
    /// the order a Field Groups & Layout admin screen renders them in. The tenant global
    /// query filter (applied to every ITenantAwareEntity, see CustomFieldsDbContext)
    /// already admits both the caller's own tenant rows and platform-global
    /// (TenantId == null) rows, same inheritance convention as CustomField.
    /// </summary>
    Task<IReadOnlyList<FieldGroup>> GetByEntityTypeAsync(
        string entityTypeKey, CancellationToken ct = default);
}
