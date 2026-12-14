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

    /// <summary>
    /// Every non-deleted FieldDefinition whose Id is in the given set, across
    /// ALL tenants (IgnoreQueryFilters -- same cross-tenant reasoning as
    /// GetAllIdsIgnoringTenantAsync). FieldDefinition.Id is the source
    /// CustomField.Id reused verbatim (D2), so callers pass CustomField ids
    /// directly, no join. Wave 1 Step 1.5 Part A's orphan-twin sweep and
    /// repair-sync commands (Task 4) both bulk-load twin entities this way
    /// instead of a per-row GetByIdAsync loop.
    /// </summary>
    Task<IReadOnlyList<FieldDefinition>> GetByIdsIgnoringTenantAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken ct = default
    );

    /// <summary>
    /// Every non-deleted FieldDefinition currently pointing at the given FieldGroup,
    /// across ALL tenants (IgnoreQueryFilters). A platform-owned (TenantId == null)
    /// group can be referenced by FieldDefinition rows belonging to many different
    /// tenants (design spec: "inherited by every tenant"), so a group delete must sweep
    /// cross-tenant to actually clear every reference -- same cross-tenant reasoning as
    /// GetAllIdsIgnoringTenantAsync/GetByIdsIgnoringTenantAsync above.
    ///
    /// Used by DeleteFieldGroupCommandHandler to null out FieldGroupId on every
    /// referencing definition in the SAME SaveChangesAsync call as the group's own
    /// soft-delete. This is necessary because FieldDefinitionConfiguration's
    /// OnDelete(DeleteBehavior.SetNull) is a database-level ON DELETE constraint action:
    /// it only fires for a real SQL DELETE statement, never for the UPDATE a soft-delete
    /// actually issues (Entity.IsDeleted flip) -- the same class of gap Wave 3.5's
    /// research found for ClientSetNull. Left unhandled, a soft-deleted group would stay
    /// invisibly referenced by every field that was in it.
    /// </summary>
    Task<IReadOnlyList<FieldDefinition>> GetByFieldGroupIdIgnoringTenantAsync(
        Guid fieldGroupId,
        CancellationToken ct = default
    );

    void UpdateMirroredFields(FieldDefinition definition);

    void SoftDeleteWithConcurrencyToken(FieldDefinition definition);

    void AdvanceConcurrencyStamp(FieldDefinition definition);
}
