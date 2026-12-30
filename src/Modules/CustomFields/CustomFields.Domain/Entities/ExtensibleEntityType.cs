using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Registered target contract (SCRIPE_Ultimate_Master_Blueprint.md Appendix
/// A.12.1's ExtensibleEntityType contract) -- the eventual persisted
/// replacement for the in-memory-only IEntityTypeRegistry (55 keys from 13
/// IEntityTypeCatalog implementations, populated once at startup, never
/// durable). Deliberately NOT ITenantAwareEntity: entity-type registration
/// is a platform-level catalog fact ("does hrms.staff-member exist as an
/// extensible entity type at all"), not tenant-owned data -- matches
/// IEntityTypeRegistry's own global, non-tenant-scoped nature. This wave
/// (design spec §8, Step 1.1 Expand) creates this table only, with the
/// exact shape of the in-memory Core.Application.Abstractions.EntityTypeItem
/// record (Key, OwningModule, DisplayNameEn, DisplayNameAr,
/// PermissionResource, HasFrontendScreen) so a later wave's cutover is a
/// straightforward 1:1 mapping -- but nothing populates or reads this table
/// in this wave; IEntityTypeRegistry stays the live, in-memory source of
/// truth. Touching the 13 IEntityTypeCatalog call sites to populate this
/// table is explicitly out of scope for this wave (13-module blast radius;
/// deferred to the wave that actually cuts over to it).
/// </summary>
public class ExtensibleEntityType : AuditableEntity<Guid>
{
    /// <summary>Stable key, e.g. "contacts.person". Unique across the whole platform (not per-tenant).</summary>
    public string Key { get; set; } = null!;

    public string OwningModule { get; set; } = null!;

    public string DisplayNameEn { get; set; } = null!;
    public string DisplayNameAr { get; set; } = null!;

    /// <summary>Permission resource this entity type's values are gated on, e.g. "person-profiles". Matches EntityTypeItem.PermissionResource.</summary>
    public string PermissionResource { get; set; } = null!;

    /// <summary>Whether any frontend screen currently renders this entity type's custom fields. Matches EntityTypeItem.HasFrontendScreen.</summary>
    public bool HasFrontendScreen { get; set; } = true;

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
