using Core.Domain.Abstractions;
using Core.Domain.Primitives;
using CustomFields.Domain.Enums;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Tenant field identity -- the "what field is this" record, distinct from
/// FieldVersion (the "what does it validate/render as, at this point in
/// time" record). Mirrors SCRIPE_Ultimate_Master_Blueprint.md Appendix
/// A.12.2's FieldDefinition contract. This is the Wave 1 (design spec §8,
/// Step 1.1 Expand) landing table: created alongside the existing CustomField
/// table, nothing reads or writes it yet -- CustomField remains the live
/// definition table until a later wave's Backfill/Dual-write/Cutover/Contract
/// steps retire it.
/// </summary>
public class FieldDefinition : AuditableEntity<Guid>, ITenantAwareEntity
{
    /// <summary>Null = platform/global definition inherited by every tenant, same convention as CustomField.TenantId.</summary>
    public Guid? TenantId { get; set; }

    /// <summary>Which entity type this field extends, e.g. "contacts.person". Same registry as CustomField.EntityTypeKey.</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Machine-readable identifier, unique within (TenantId, EntityTypeKey). Same role as CustomField.Key, renamed to match the blueprint's own field name.</summary>
    public string StableKey { get; set; } = null!;

    public string LabelEn { get; set; } = null!;
    public string? LabelAr { get; set; }

    public bool IsRequired { get; set; }

    // IsActive is inherited from Entity<Guid> (defaults to true); do not redeclare
    // (would shadow the base -- same convention as CustomField.cs). Mirrors
    // CustomField.IsActive (Wave 1 Step 1.5 Part A, D27). Deliberately NOT a mapping
    // onto Status -- Status is contractually forward-only (Draft -> Published ->
    // Deprecated -> Archived, see FieldDefinitionStatus's own doc comment), but
    // IsActive is freely reactivatable via UpdateCustomFieldCommandHandler, so it
    // needs its own column (already present via the base entity).

    /// <summary>Whether values of this field participate in search/filter (design spec §8, capability C06). Not yet enforced -- landing column only.</summary>
    public bool IsSearchable { get; set; }

    /// <summary>Whether values of this field are included in export (design spec §8, capability C08). Not yet enforced -- landing column only.</summary>
    public bool IsExportable { get; set; }

    public FieldSensitivity Sensitivity { get; set; } = FieldSensitivity.None;

    public int SortOrder { get; set; }

    /// <summary>Optional UI grouping. Null = ungrouped. See FieldGroup's own doc comment.</summary>
    public Guid? FieldGroupId { get; set; }

    /// <summary>
    /// Denormalized "current" lifecycle pointer -- the authoritative state
    /// lives per-version on FieldVersion.Status. See FieldDefinitionStatus's
    /// doc comment for the transition rule.
    /// </summary>
    public FieldDefinitionStatus Status { get; set; } = FieldDefinitionStatus.Draft;

    /// <summary>
    /// The VersionNumber of this definition's current (most recently
    /// published) FieldVersion. 0 = no version has ever been published yet.
    /// Same "counter on the parent" shape as
    /// Entitlements.Domain.Entities.TenantPlan.CurrentVersion.
    /// </summary>
    public int CurrentVersionNumber { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Populated from Core.Application.Abstractions.IHttpContextInfo.CorrelationId
    /// at command-handler time (same source AuditService uses for AuditLog
    /// rows) -- not written by anything in this wave, since no handler
    /// targets this table yet. Present now so the column exists when a later
    /// wave's handler starts populating it.
    /// </summary>
    public string? CorrelationId { get; set; }
}
