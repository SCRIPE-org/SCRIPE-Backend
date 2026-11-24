using Core.Domain.Abstractions;
using Core.Domain.Primitives;

namespace CustomFields.Domain.Entities;

/// <summary>
/// Typed value linked by stable entity reference (SCRIPE_Ultimate_Master_Blueprint.md
/// Appendix A.12's EntityFieldValue contract), the eventual replacement for
/// CustomFieldValue. Same storage shape as CustomFieldValue (four typed
/// columns, one populated per row, cleared-not-deleted on clear) plus two
/// additions: FieldVersionId (so a historical value stays interpretable
/// against the exact schema it was captured under, per the design spec's
/// domain invariant "Published field versions remain interpretable for
/// historical values") and ValueOptionId (design spec §1 decision D5: a
/// Select value stores the FieldOption's id, not its display label). This
/// wave (design spec §8, Step 1.1 Expand) creates this table only --
/// nothing reads or writes it yet; CustomFieldValue remains the live
/// values table until a later wave's Backfill/Dual-write/Cutover/Contract
/// steps retire it.
/// </summary>
public class EntityFieldValue : AuditableEntity<Guid>, ITenantAwareEntity
{
    public Guid? TenantId { get; set; }

    /// <summary>Denormalized from the definition, same "single-table index seek" reasoning as CustomFieldValue.EntityTypeKey.</summary>
    public string EntityTypeKey { get; set; } = null!;

    /// <summary>Id of the host record in its own module. No cross-module FK -- same convention as CustomFieldValue.OwnerEntityId.</summary>
    public Guid OwnerEntityId { get; set; }

    /// <summary>Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldDefinitionId { get; set; }
    public virtual FieldDefinition FieldDefinitionNavigation { get; set; } = null!;

    /// <summary>Which schema version this value was captured under. Same module and DbContext, so a real FK is legal here.</summary>
    public Guid FieldVersionId { get; set; }
    public virtual FieldVersion FieldVersionNavigation { get; set; } = null!;

    /// <summary>Exactly one Value* column is populated per row, chosen by FieldVersion.ValueType -- same convention as CustomFieldValue.</summary>
    [AuditRedacted]
    public string? ValueText { get; set; }

    [AuditRedacted]
    public decimal? ValueNumber { get; set; }
    public bool? ValueBoolean { get; set; }

    [AuditRedacted]
    public DateTime? ValueDate { get; set; }

    /// <summary>Wave 3.1 Task 3 (ruling R6): the calendar-date column for a true Date value.
    /// ValueDate is retained untouched as DateTime's column and as the Date rollback residue --
    /// this column is new and purely additive. Existing Date rows keep their residue in
    /// ValueDate until a separate, re-runnable data-move command has run; until then,
    /// DateValueTypeHandler.Project reads ValueDateOnly ?? ValueDate.</summary>
    [AuditRedacted]
    public DateOnly? ValueDateOnly { get; set; }

    /// <summary>Wave 3.1 Task 3 (ruling R7): the IANA zone id paired with ValueDate for a
    /// DateTime value, stored per value row (not per definition). Validated through
    /// Core.Application.Scheduling.TimeZoneContext.Create, not a hand-rolled tz list.
    /// HasMaxLength(100) in the configuration -- house precedent across five other entities,
    /// far under Oracle's 4000-char CLOB cliff.</summary>
    public string? ValueTimeZoneId { get; set; }

    /// <summary>Wave 3.1 Task 3 (ruling R8): LongText's own unbounded column, deliberately not
    /// sharing ValueText's 4000-char cap (which would make LongText a no-op label over Text).
    /// No HasMaxLength in the configuration, so Oracle renders CLOB; the app-level cap (10,000
    /// characters) is enforced in LongTextValueTypeHandler.Validate, not at the DB layer.</summary>
    [AuditRedacted]
    public string? ValueLongText { get; set; }

    /// <summary>Wave 3.3 Backend Task A (ruling R2): the ISO 4217 alpha-3 currency code paired
    /// with ValueNumber for a Currency value -- a stored amount is meaningless without its unit,
    /// so this column exists specifically because (unlike Phone's region, R3) the currency code
    /// cannot be derived after the fact. HasMaxLength(3) in the configuration -- ISO 4217 codes
    /// are always exactly three letters, tighter than ValueTimeZoneId's 100. Validated for shape
    /// only (three uppercase ASCII letters) by CurrencyValueTypeHandler.Validate, following
    /// CatalogPricing.Domain.PricingEngine.CurrencyPrecision.ValidateCurrencyCode's precedent
    /// without a cross-module reference to it.</summary>
    public string? ValueCurrencyCode { get; set; }

    /// <summary>Wave 4: the TARGET entity type an EntityReference/UserReference value points at --
    /// a key registered in IEntityTypeRegistry, e.g. "hrms.staff-member". Do NOT confuse this with
    /// EntityTypeKey above: that one is the OWNER record's type (the Admin the field hangs off),
    /// this one is the referenced record's type (the Employee it points at). Stored on the VALUE and
    /// not derived from the definition, so a historical value stays interpretable even if the
    /// definition is later re-pointed -- the same "published field versions remain interpretable for
    /// historical values" invariant FieldVersionId exists for. HasMaxLength(100) in the
    /// configuration, matching EntityTypeKey's own width exactly (an entity-type key is an
    /// entity-type key whichever column it sits in). Never populated for any other value type.</summary>
    public string? ValueTargetEntityTypeKey { get; set; }

    /// <summary>Wave 4: the referenced record's own id in its own module, paired with
    /// ValueTargetEntityTypeKey. No cross-module FK -- the same polymorphic-reference convention
    /// OwnerEntityId already uses, and for the same reason (CustomFields must stay decoupled from
    /// every other module's schema). The consequence is that nothing at the database level stops the
    /// target row being deleted out from under a stored reference; see
    /// EntityReferenceValueTypeHandler's own doc comment for how a read reports that, and why it is
    /// reported distinguishably rather than as a bare null.</summary>
    public Guid? ValueTargetEntityId { get; set; }

    /// <summary>Populated for a Select value instead of ValueText, per design spec §1 decision D5. Same module and DbContext, so a real FK is legal here.</summary>
    public Guid? ValueOptionId { get; set; }
    public virtual FieldOption? ValueOptionNavigation { get; set; }

    /// <summary>App-managed optimistic concurrency token -- see this plan's Global Constraints for why this is a Guid, not a byte[] RowVersion.</summary>
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();
}
