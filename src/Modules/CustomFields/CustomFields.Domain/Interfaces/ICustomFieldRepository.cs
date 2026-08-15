using Core.Domain.Abstractions;
using CustomFields.Domain.Entities;

namespace CustomFields.Domain.Interfaces;

using Entity = Entities.CustomField;

/// <summary>
/// CustomField repository interface.
/// </summary>
public interface ICustomFieldRepository : IRepository<Entity, Guid>
{
    /// <summary>
    /// Get a paginated list of custom-field definitions with optional search and
    /// optional filtering by the entity-type key they extend.
    /// </summary>
    Task<(IReadOnlyList<Entity> Items, int TotalCount)> GetPagedAsync(
        int page,
        int pageSize,
        string? search = null,
        string? entityTypeKey = null,
        CancellationToken ct = default);

    /// <summary>
    /// Check whether a custom field with the given machine key already exists for
    /// the same entity-type key (uniqueness is scoped per tenant + entity type +
    /// key). The active tenant scope is applied by the DbContext global filter.
    /// </summary>
    Task<bool> KeyExistsAsync(
        string entityTypeKey,
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default);

    /// <summary>
    /// All active (non-deleted, IsActive) definitions for one entity type, ordered
    /// by SortOrder then Key -- the order a value-bearing form renders its fields in.
    /// Unbounded (unlike GetPagedAsync) since a value read/write needs the full set.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetActiveByEntityTypeAsync(
        string entityTypeKey,
        CancellationToken ct = default);
}
