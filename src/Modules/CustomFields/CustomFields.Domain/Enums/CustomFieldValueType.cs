namespace CustomFields.Domain.Enums;

/// <summary>
/// How a custom field's stored value is interpreted. Values are persisted in
/// typed columns on CustomFieldValue (one populated per row, selected by this
/// enum), not as an untyped JSON blob -- see
/// reports/SCRIPE_CustomFields_Platform_Capability_Design_2026-08-10.md §4 (D1).
///
/// Members are assigned EXPLICIT integer values because they are persisted as
/// plain `integer` columns (no DDL, see the Wave 3.1 migration's item 5) --
/// the underlying int is durable data, not just an in-memory ordinal, so a
/// member's number must never be reassigned or reused once shipped. New
/// members always take the next free value; nothing already shipped is
/// renumbered. LongText = 5 is Wave 3.1 Task 5's addition (ruling R8);
/// DateTime = 6 is Task 7's addition (ruling R7) -- a UTC instant
/// (ValueDate) plus a per-value IANA zone id (ValueTimeZoneId). "Date as a
/// true calendar date" (Task 6) reused the existing Date = 3 member rather
/// than minting a new one -- see DateValueTypeHandler. MultiSelect = 7 is
/// Task 8's addition (ruling R5/R9) -- the first ONE-TO-MANY value type: the
/// parent EntityFieldValue row stays exactly one per (owner, definition) per
/// R2, with multiplicity carried entirely by child rows in the new
/// EntityFieldValueOption table (Task 3). ValueText on both tables carries
/// the selected options' labels, newline-delimited, as the dual-write parity
/// carrier and D12 label fallback -- see MultiSelectValueTypeHandler.
///
/// Email = 8, Url = 9 and Phone = 10 are Wave 3.2 Tier B Batch 1's addition
/// (pre-plan analysis rulings R1/R3/R4) -- all three are plain ValueText
/// scalars validated by structural PARSING (MailAddress, Uri.TryCreate plus a
/// scheme allowlist, and hand-rolled E.164 grammar respectively), never by
/// regex, and none of them widens ValidatorKindOwnership's Text-only gate
/// (R1: these are value TYPES, not ValidatorKind presets). Phone stores
/// canonical E.164 in ValueText only -- no region column, no new NuGet
/// dependency (R3); see PhoneValueTypeHandler's own doc comment for why
/// ValueColumns.cs's forward-looking "Phone region code" comment was NOT
/// acted on this wave.
///
/// Percent = 11 and Rating = 12 are Wave 3.2 Tier B Batch 2's addition (ruling
/// R2, PD-2). Both are plain ValueNumber scalars validated by a range check
/// layered on NumberValueTypeHandler's own TryToDecimal parse -- no new
/// column, no new Parse implementation. Percent stores 0-100 in ValueNumber
/// (PD-2, locked upstream), decimals allowed. Rating stores a whole number
/// 1-5 in ValueNumber -- 5 is a hardcoded handler constant
/// (RatingValueTypeHandler.MaxRating), a product judgment with no in-repo
/// quantity to derive it from, unlike MultiSelect's MaxSelections; 0 is
/// rejected as invalid, not treated as "unrated" (see
/// RatingValueTypeHandler's own doc comment).
///
/// Currency = 13 is Wave 3.3 Backend Task A's addition (pre-plan analysis
/// rulings R1/R2). A two-piece value like DateTime: an amount in ValueNumber
/// (decimal, R1 -- follows this codebase's own uniform billing convention
/// (EditionPrice/PaymentTransaction/Invoice/commission entities, and
/// CatalogPricing.Domain.PricingEngine.CurrencyPrecision's stated policy),
/// NOT the design spec's literal minor-units-integer guidance) paired with a
/// currency code in the new ValueCurrencyCode column (R2 -- the unit cannot
/// be derived after the fact the way Phone's region can, unlike Wave 3.2's
/// Phone which stayed a single ValueText column). Validation is shape-only:
/// exactly three uppercase ASCII letters, following
/// CurrencyPrecision.ValidateCurrencyCode's precedent without a cross-module
/// reference to it (CustomFields.Application must not depend on
/// CatalogPricing.Domain). Neither CountryCurrencyMap (country-to-currency,
/// signup-UX-only, ~30 entries) nor Core.Domain.Enums.Currency (15 members,
/// scoped to subscription pricing) is used as a currency registry -- no
/// authoritative full ISO 4217 list exists in this repo, and none is
/// invented here. See CurrencyValueTypeHandler's own doc comment for the
/// IsEmpty ruling (empty only when BOTH amount and code are absent, mirroring
/// DateTimeValueTypeHandler's own ruling for its own two-piece value).
///
/// Duration = 14, Time = 15 and Color = 16 are Wave 3.3 Backend Task B's
/// addition (pre-plan analysis rulings R4/R3/R5) -- the batch grouped by "no
/// migration": all three reuse an existing column with zero new DDL, unlike
/// Task A's Currency. Duration stores MINUTES (not seconds, not an ISO 8601
/// duration string) as a plain decimal in ValueNumber, following this
/// codebase's own repeated minutes convention
/// (OperatingPolicy.SetupBufferMinutes/CleanupBufferMinutes,
/// ResourceRentalOffering.MinDurationMinutes/MaxDurationMinutes) rather than
/// the design spec's literal ISO 8601 guidance, since no ISO 8601 duration
/// parser exists anywhere in this backend. Time stores canonical zero-padded
/// "HH:mm:ss" TEXT in ValueText -- deliberately NOT TimeOnly, because
/// TimeOnly is already shipped on OperatingPolicy.OpensAt/ClosesAt and
/// already maps to a lexical NVARCHAR2(48) string on Oracle (no TimeOnly
/// branch in DatabaseConventions.cs); adding one there would be a
/// non-additive change against an already-shipped, live Oracle table, well
/// outside this "zero new DDL" batch. Color stores a hex string in
/// ValueText, validated against the fixed, anchored, code-owned pattern
/// `^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$`, normalised to lowercase (matching
/// SCRIPE-Frontend's own ColorPickerField.tsx swatch-literal convention). See
/// each handler's own doc comment (DurationValueTypeHandler,
/// TimeValueTypeHandler, ColorValueTypeHandler) for the full reasoning behind
/// each of these three storage/canonicalisation decisions.
///
/// EntityReference = 17 and UserReference = 18 are Wave 4's addition. Both are
/// a two-piece value like Currency/DateTime -- a TARGET entity-type key in the
/// new ValueTargetEntityTypeKey column paired with the target record's own id
/// in the new ValueTargetEntityId column. Neither piece is meaningful alone: an
/// id with no type key cannot be resolved through IEntityLookupRegistry (which
/// dispatches BY key), and a key with no id names a table but no row. Note the
/// deliberate name collision hazard these two columns avoid: EntityFieldValue/
/// CustomFieldValue ALREADY carry an EntityTypeKey column, and that one is the
/// OWNER record's type (the Admin the field hangs off), not the TARGET's (the
/// Employee it points at) -- hence the Target infix on both new columns rather
/// than the shorter ValueEntityTypeKey/ValueEntityId, which would have read as
/// a synonym of the existing column two lines above it.
///
/// UserReference is a DISTINCT member and a distinct handler rather than
/// EntityReference configured to point at an identity entity type -- see
/// UserReferenceValueTypeHandler's own doc comment for the full reasoning, and
/// for why its target allowlist is exactly one key (identity.customer-account) with
/// identity.admin deliberately excluded.
///
/// NOTHING about the reference is snapshotted into ValueText. The obvious
/// shortcut -- store the target's display name alongside the id the way
/// MultiSelect stores option labels in ValueText as its D12 label fallback --
/// is deliberately NOT taken: a snapshotted name is readable by anyone holding
/// the OWNER record's view permission, whereas the target's name is guarded by
/// the TARGET entity type's own permission resource. A name is data, so the
/// only way to render one is to resolve it live through
/// IEntityLookupRegistry.ResolveAsync, which re-applies that permission and the
/// owning module's tenant filter on every read.
///
/// File = 19 and Image = 20 are Wave 3.4's addition, and both are REFERENCE
/// types: they reuse Wave 4's ValueTargetEntityTypeKey/ValueTargetEntityId pair
/// unchanged, holding the key `media.file` (already registered by
/// MediaEntityTypeCatalog against the `medias` permission resource) plus the
/// media file's own id. No new column and therefore no migration -- MediaFile
/// already carries OwnerEntityTypeKey, OwnerEntityId and ContentType, which is
/// everything the write gate reads.
///
/// They are distinct members rather than an EntityReference definition pinned to
/// `media.file` for the same three reasons UserReference is distinct (see
/// UserReferenceValueTypeHandler), and distinct from EACH OTHER because Image
/// additionally requires the stored MIME content type to start with `image/` --
/// a restriction with nowhere to live on a shared member, since both types pin
/// the same single target key and so nothing else could tell them apart at write
/// time.
///
/// WHAT MAKES `media.file` A LEGAL REFERENCE TARGET AT ALL is not the inherited
/// read gate but the OWNER-PAIR check both handlers add: the referenced file's
/// (OwnerEntityTypeKey, OwnerEntityId) must equal the record being edited.
/// MediaFile.TenantId is NULLABLE and the ambient tenant filter is
/// `TenantId == null || TenantId == CurrentTenantId`, so a tenant-global media row
/// is visible to every tenant -- the same hazard that keeps identity.admin off
/// UserReference's allowlist. See FileValueTypeHandler's own doc comment.
///
/// RichText = 21 is Wave 3.4's third addition and needs no new column either: it
/// stores SANITIZED HTML in ValueLongText, the column LongText already owns, so
/// this whole wave is zero DDL. It is submitted and returned as a one-key JSON
/// object (`{ "html": "&lt;p&gt;...&lt;/p&gt;" }`), never as a bare string -- see
/// RichTextValueTypeHandler for why a bare string is REFUSED rather than accepted
/// (the input-sanitization middleware's carve-out is keyed on the `.html` path, so
/// a bare string would arrive already stripped of its markup), for the raw-length
/// cap that runs BEFORE the HTML parser, and for why the markup is
/// sanitized-and-stored rather than rejected when sanitizing changes it.
/// </summary>
public enum CustomFieldValueType
{
    Text = 0,
    Number = 1,
    Boolean = 2,
    Date = 3,
    Select = 4,
    LongText = 5,
    DateTime = 6,
    MultiSelect = 7,
    Email = 8,
    Url = 9,
    Phone = 10,
    Percent = 11,
    Rating = 12,
    Currency = 13,
    Duration = 14,
    Time = 15,
    Color = 16,
    EntityReference = 17,
    UserReference = 18,
    File = 19,
    Image = 20,
    RichText = 21,
}
