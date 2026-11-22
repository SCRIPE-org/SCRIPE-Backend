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
        CancellationToken ct = default
    );

    /// <summary>
    /// Check whether a custom field with the given machine key already exists for
    /// the same entity-type key (uniqueness is scoped per tenant + entity type +
    /// key). The active tenant scope is applied by the DbContext global filter.
    /// </summary>
    /// <summary>
    /// True when any tenant-owned definition already uses this entity-type/key
    /// pair. Used only before a platform admin creates a globally inherited
    /// definition, because global and tenant definitions are visible together.
    /// </summary>
    Task<bool> TenantKeyExistsAsync(
        string entityTypeKey,
        string key,
        CancellationToken ct = default
    );
    Task<bool> KeyExistsAsync(
        string entityTypeKey,
        string key,
        Guid? excludeId = null,
        CancellationToken ct = default
    );

    /// <summary>
    /// All active (non-deleted, IsActive) definitions for one entity type, ordered
    /// by SortOrder then Key -- the order a value-bearing form renders its fields in.
    /// Unbounded (unlike GetPagedAsync) since a value read/write needs the full set.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetActiveByEntityTypeAsync(
        string entityTypeKey,
        CancellationToken ct = default
    );

    /// <summary>
    /// Gets active definitions for an entity type accessible either to the specified tenant or globally.
    /// Bypasses ambient query filters so it functions correctly in unauthenticated setup token flows.
    /// </summary>
    Task<IReadOnlyList<Entity>> GetActiveForTenantOrGlobalAsync(
        string entityTypeKey,
        Guid? tenantId,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every live (not soft-deleted) CustomField row across ALL tenants,
    /// ordered by CreatedAt for a deterministic backfill order. Deliberately
    /// does NOT additionally filter on IsActive — Wave 1 Step 1.2's Backfill
    /// includes IsActive=false (deactivated, not deleted) definitions; only
    /// IsDeleted rows are excluded (by AsNoTrackingIgnoreFilters()'s own base
    /// behavior). IgnoreQueryFilters bypasses the tenant filter -- this is a
    /// deliberate cross-tenant sweep, not a single-tenant read (design spec
    /// analysis doc, ruling D6/H7).
    /// </summary>
    Task<IReadOnlyList<Entity>> GetAllLiveIgnoringTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// Every soft-deleted CustomField.Id across ALL tenants. Deliberately the
    /// INVERSE of every other bulk read in this module: it wants ONLY the
    /// deleted rows, so it cannot reuse AsNoTrackingIgnoreFilters() (that
    /// helper's own !IsDeleted exclusion would return nothing here). Wave 1
    /// Step 1.5 Part A's orphan-twin sweep (Task 4, D28) uses this to find
    /// every FieldDefinition twin whose source was deleted before Step 1.4's
    /// delete-twin dual-write shipped.
    /// </summary>
    Task<IReadOnlyList<Guid>> GetAllDeletedIdsIgnoringTenantAsync(CancellationToken ct = default);

    /// <summary>
    /// One definition by id INCLUDING a soft-deleted one, still tenant-scoped (Wave 6 row 6.6).
    ///
    /// <para>
    /// Every helper on the base repository — <c>GetByIdAsync</c> included — filters
    /// <c>!IsDeleted</c>, so a soft-deleted definition is unreachable through all of them. That
    /// makes the single most important question a change history exists to answer — <i>who deleted
    /// this field, and when?</i> — impossible to ask, because resolving the field 404s before the
    /// history is ever queried.
    /// </para>
    ///
    /// <para>
    /// The tenant query filter is deliberately LEFT ON, unlike
    /// <see cref="GetAllLiveIgnoringTenantAsync"/>. This is a caller-supplied id on a read path, not
    /// a platform sweep: dropping the tenant filter here would let any tenant resolve any other
    /// tenant's deleted definition by id.
    /// </para>
    /// </summary>
    /// <summary>
    /// Gets a live CustomField by ID ignoring tenant filters, used for platform-level twin synchronizations.
    /// </summary>
    Task<Entity?> GetByIdIgnoringTenantAsync(Guid id, CancellationToken ct = default);

    Task<Entity?> GetByIdIncludingDeletedAsync(Guid id, CancellationToken ct = default);
}
