using Core.Application.Abstractions;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Wave 4. A custom field on one record that points at a record in another table — the capability the
/// whole module was built toward. Concretely: a field on an Admin holding the id of an Employee, with
/// the id encrypted across the wire and the Employee's name resolved for display on read.
///
/// <para>
/// STORAGE. A two-piece value like Currency and DateTime, structured after those two rather than after
/// any single-column scalar handler: the target's entity-type key in
/// <c>ValueTargetEntityTypeKey</c> paired with the target's own id in <c>ValueTargetEntityId</c>.
/// Neither piece means anything alone — an id with no key cannot be dispatched to a module, and a key
/// with no id names a table but no row — so <see cref="IsEmpty"/> follows
/// <see cref="CurrencyValueTypeHandler.IsEmpty"/>'s ruling exactly: empty only when BOTH are absent,
/// and a half-blank submission falls through to <see cref="Validate"/> to be rejected loudly rather
/// than silently skipped.
/// </para>
///
/// <para>
/// THE TARGET TYPE IS STORED PER VALUE AND ALSO CONSTRAINED PER DEFINITION -- both, not one instead
/// of the other, and that split is the whole of this type's configuration story. The ROW records the
/// entity type it actually pointed at, because a stored value has to stay interpretable after the
/// definition moves on; that is the same invariant <c>FieldVersionId</c> exists for. The DEFINITION
/// carries an optional pin -- <c>CustomField.ReferenceTargetEntityTypeKey</c> -- naming the one entity
/// type new values may name, which is what lets an admin declare "this field holds an Employee" and
/// lets a picker know what to offer for a field that is still empty. <see cref="Validate"/> enforces
/// agreement between the two at write time and then persists the VALUE's key, so re-pointing a
/// definition constrains future writes without rewriting or invalidating one stored row.
/// </para>
///
/// <para>
/// THE PIN IS NOT <c>CustomField.Options</c>, AND THAT ORIGINAL REFUSAL STILL STANDS. Claiming Options
/// would mean declaring <c>HasOptions: true</c>, which routes this type through
/// <see cref="SelectOptionsOwnership"/> and every Select-shaped option path in the module (option-id
/// resolution, read-side option rendering, backfill's isSelect branch) -- a much larger and riskier
/// change than a reference field needs, for a value that is not an option list. The pin is instead its
/// own narrow nullable column with its own capability interface and ownership helper, which is exactly
/// what <c>ValidatorKind</c>/<c>ValidatorParam</c> did for the same problem one wave earlier.
/// <c>FieldVersion.ConfigJson</c> -- the slot that looks purpose-built for this -- was investigated and
/// ruled out on three findings; see <c>CustomField.ReferenceTargetEntityTypeKey</c>'s own doc comment
/// for them.
/// </para>
///
/// <para>
/// THE PIN IS NULLABLE, AND NULL IS NOT A MISCONFIGURATION. Unpinned means "any target this handler's
/// code-owned allowlist permits", which is precisely what every reference field created before the
/// column existed already is. A required pin, or a <see cref="Validate"/> that refused on null, would
/// have made every one of those fields unsavable on its next write.
/// </para>
///
/// <para>
/// NO NAME IS SNAPSHOTTED. Storing the target's display name next to its id — the way MultiSelect
/// stores option labels in <c>ValueText</c> as its D12 fallback — would make the reference render
/// without a second query, and is refused anyway: the owner record's own view permission would then be
/// enough to read a name that the TARGET type's permission resource guards. A name is data. The only
/// way to render one is <see cref="IEntityLookupRegistry.ResolveAsync"/>, which re-applies the target
/// type's permission and the owning module's tenant filter on every single read.
/// </para>
///
/// <para>
/// WHAT A READ RETURNS WHEN THE TARGET IS GONE. A delete on the target row raises an
/// <c>EntityDeletedEvent</c> (today from the <c>User</c>, <c>Admin</c>, <c>StaffMember</c> and
/// <c>PartyPerson</c> delete handlers), swept into the outbox in the same transaction as the delete.
/// <c>EntityDeletedEventHandler</c> subscribes to it and, via
/// <c>IEntityReferenceCleanupService</c>, nulls both <c>ValueTargetEntityTypeKey</c> and
/// <c>ValueTargetEntityId</c> on every value that pointed at the deleted row — so most references are
/// cleared before anyone reads them. But the clear runs asynchronously off the outbox, and not every
/// entity type's delete path publishes yet, so a stored reference can still outlive its target for a
/// window, or indefinitely for a type that never publishes; there is also no cross-module FK to
/// cascade (there cannot be one). That is why the read side still has to cope with a dangling
/// reference rather than assume the cleanup already ran: <see cref="Project"/> is written for that
/// case as the normal case, not the exceptional one. It returns the reference itself — target type
/// plus encrypted id — and NEVER null, because null is what "this field was never filled in" looks
/// like, and an operator staring at a blank cell has to be able to tell those apart. The name is then
/// resolved separately, and the resolve reports four distinguishable outcomes (resolved / gone / not
/// permitted / type unknown) with exactly one merge preserved: gone and another-tenant's stay
/// indistinguishable. See <see cref="IEntityLookupRegistry.ResolveAsync"/> for why that is the right
/// line, and why it does not contradict <see cref="IEntityReadAuthorizer.CanReadAsync"/>'s flat
/// false. One real gap remains: if CustomFields ever ran as its own deployed service, this
/// in-process domain event would not cross the process boundary, and an <c>IIntegrationEvent</c>
/// counterpart would be needed alongside it.
/// </para>
///
/// <para>
/// THE WRITE GATE IS WHAT MAKES THE READ SIDE SAFE TO BE CHATTY. <see cref="Validate"/> checks shape
/// and registration; <see cref="ValidateReferenceAsync"/> then requires
/// <see cref="IEntityReadAuthorizer.CanReadAsync"/> to pass, so a reference can only be stored by
/// someone who could already read the target, in their own tenant, at that moment. That is why a later
/// read may safely say "this record is gone" instead of collapsing every failure to one answer: the
/// holder of the reference already knew a row with that id existed in their tenant, so being told it no
/// longer does reveals nothing new — whereas an unauthorized caller could never have created the
/// reference in the first place.
/// </para>
/// </summary>
public partial class EntityReferenceValueTypeHandler
    : IValueTypeHandler,
        IReferenceValidatingValueTypeHandler,
        IEntityTargetedValueTypeHandler
{
    private readonly ILocalizer _l;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntityReadAuthorizer _readAuthorizer;

    public EntityReferenceValueTypeHandler(
        ILocalizer localizer,
        IEntityTypeRegistry entityTypes,
        IIdEncryptionService idEncryption,
        IEntityReadAuthorizer readAuthorizer
    )
    {
        _l = localizer;
        _entityTypes = entityTypes;
        _idEncryption = idEncryption;
        _readAuthorizer = readAuthorizer;
    }

    public virtual CustomFieldValueType Type => CustomFieldValueType.EntityReference;

    /// <summary>
    /// FieldConfigType "server-select" — a real, existing member of SCRIPE-Frontend's
    /// <c>FieldConfig["type"]</c> union (generic-form.tsx, verified directly against that file), already
    /// rendered through <c>GenericSelect</c> in its searchable mode. It is the honest mapping and not a
    /// new invention: a reference picker IS a single-select whose options come from the server, which
    /// is precisely what that member names. The same "reuse a real frontend concept, never declare one
    /// nothing renders" rule Percent and Duration follow when they reuse "number", and the opposite
    /// error from the one Currency avoided when it needed a genuinely different control.
    ///
    /// <para>
    /// HasOptions: FALSE, and this is load-bearing rather than incidental — see this class's own doc
    /// comment. Declaring true would hand this type to <see cref="SelectOptionsOwnership"/>, which
    /// would then REQUIRE a definition-level Options string and route the value through Select's
    /// option-id resolution. The target-type configuration this type NOW HAS is not an option list and
    /// is deliberately not modelled as one: it is a single nullable key on the definition, reached
    /// through its own capability interface (<see cref="IEntityTargetedValueTypeHandler"/>) and its own
    /// ownership helper (<see cref="ReferenceTargetOwnership"/>) -- so this descriptor is unchanged by
    /// its arrival, and HasOptions stays false.
    /// </para>
    ///
    /// <para>
    /// HasPlaceholder: true — the control is a search box, and a search box has a placeholder
    /// ("Search employees…"), the same reasoning MultiSelect gives for its own GenericSelect-backed
    /// control. BadgeVariant "default", shared with Select/MultiSelect: same picker family, and badge
    /// variants are not required to be unique.
    /// </para>
    /// </summary>
    public virtual ValueTypeDescriptor Descriptor =>
        new(
            LabelKey: "customField.valueTypes.entityReference",
            BadgeVariant: "default",
            HasPlaceholder: true,
            HasOptions: false,
            FieldConfigType: "server-select"
        );

    /// <summary>
    /// Writes the target pair together, always as one unit — <see cref="Validate"/> never returns an
    /// <see cref="EntityReferenceValue"/> with one piece populated and the other missing, so these two
    /// columns cannot drift apart for any row this handler wrote. Nulls every other column, the same
    /// "exactly one Value* column-PAIR populated per row" invariant
    /// <see cref="CurrencyValueTypeHandler.Write"/> and <see cref="DateTimeValueTypeHandler.Write"/>
    /// document for their own pairs.
    /// </summary>
    public void Write(object? validatedScalar, ValueColumnWriter columns)
    {
        var value = validatedScalar as EntityReferenceValue;
        columns.SetValueText(null);
        columns.SetValueNumber(null);
        columns.SetValueBoolean(null);
        columns.SetValueDate(null);
        columns.SetValueDateOnly(null);
        columns.SetValueTimeZoneId(null);
        columns.SetValueLongText(null);
        columns.SetValueCurrencyCode(null);
        columns.SetValueTargetEntityTypeKey(value?.EntityTypeKey);
        columns.SetValueTargetEntityId(value?.EntityId);
    }

    /// <summary>
    /// Returns the stored reference with its id re-encrypted for the wire, and NO display name — the
    /// name is not in these columns and, by design, is never stored there (see this class's own doc
    /// comment). Resolving it requires <see cref="IEntityLookupRegistry.ResolveAsync"/>, which is
    /// async and permission-checked; <c>Project</c> is neither, and making it either would mean every
    /// list read of a table with a reference column fanning out one cross-module query per row.
    ///
    /// <para>
    /// NEVER RETURNS NULL FOR A POPULATED REFERENCE WHOSE TARGET IS GONE, and that is the whole point.
    /// This method cannot know whether the target still exists — it only sees two columns — so it
    /// reports what those columns say. Null is reserved for "no reference was ever stored", which is a
    /// different fact with a different fix, and collapsing the two is exactly the silent-null failure
    /// this type is most likely to produce a year from now.
    /// </para>
    ///
    /// <para>
    /// A row with an id but no type key (or the reverse) is impossible via
    /// <see cref="Write"/> and would mean out-of-band data corruption. It projects as null rather than
    /// as a half-reference, because a half-reference cannot be resolved, rendered, or repaired by any
    /// caller — the only honest thing to report is that there is nothing usable here.
    /// </para>
    /// </summary>
    public object? Project(ValueColumnReader columns) =>
        columns.ValueTargetEntityId is { } entityId
        && !string.IsNullOrWhiteSpace(columns.ValueTargetEntityTypeKey)
            ? new EntityReferenceProjection(
                columns.ValueTargetEntityTypeKey,
                _idEncryption.Encrypt(entityId)
            )
            : null;
}
