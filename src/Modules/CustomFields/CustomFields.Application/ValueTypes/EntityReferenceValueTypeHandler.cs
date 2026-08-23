using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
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
public class EntityReferenceValueTypeHandler
    : IValueTypeHandler, IReferenceValidatingValueTypeHandler, IEntityTargetedValueTypeHandler
{
    private readonly ILocalizer _l;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntityReadAuthorizer _readAuthorizer;

    public EntityReferenceValueTypeHandler(
        ILocalizer localizer,
        IEntityTypeRegistry entityTypes,
        IIdEncryptionService idEncryption,
        IEntityReadAuthorizer readAuthorizer)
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
    public virtual ValueTypeDescriptor Descriptor => new(
        LabelKey: "customField.valueTypes.entityReference",
        BadgeVariant: "default",
        HasPlaceholder: true,
        HasOptions: false,
        FieldConfigType: "server-select");

    /// <summary>
    /// Wire shape: <c>{ "entityTypeKey": "hrms.staff-member", "entityId": "&lt;encrypted&gt;" }</c>.
    ///
    /// <para>
    /// Does NOT delegate to <see cref="ValueTypeParsing.ExtractScalar"/>, for the same reason
    /// <see cref="CurrencyValueTypeHandler.Parse"/> and <see cref="DateTimeValueTypeHandler.Parse"/>
    /// do not: that helper fails closed on <c>JsonValueKind.Object</c> by design, and a two-piece value
    /// has no single-scalar wire shape to extract in the first place. Both property names are reused
    /// from concepts this codebase already names — <c>entityTypeKey</c> is what
    /// <see cref="EntityLookupRequest"/> and every values endpoint's route already call it — rather
    /// than invented here, the same convention DateTime's "timeZoneId" and Currency's "currencyCode"
    /// followed.
    /// </para>
    ///
    /// <para>
    /// THE ID ON THE WIRE IS ENCRYPTED, in both directions, because it is another module's primary
    /// key and this product does not put raw primary keys on the wire. It arrives as the opaque string
    /// <see cref="IIdEncryptionService.Encrypt"/> produced and is decrypted in <see cref="Validate"/>,
    /// not here: a value that fails to decrypt is a validation failure with a localized message, not an
    /// unparseable payload, and conflating the two would report "malformed request" for what is really
    /// a stale or tampered id. A non-string <c>entityId</c> DOES fail here, closed, because no JSON
    /// number or object can ever be an encrypted id — the same fail-closed posture Currency takes on a
    /// non-string currencyCode.
    /// </para>
    ///
    /// <para>
    /// Direct CLR construction (tests, in-process callers) is accepted as an
    /// <see cref="EntityReferenceInput"/> passed straight through, the same convention every other
    /// two-piece handler's Parse already documents.
    /// </para>
    /// </summary>
    public (object? Scalar, bool WasExtractable) Parse(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is EntityReferenceInput direct)
        {
            return (direct, true);
        }

        if (raw is not JsonElement element)
        {
            // Some other CLR shape entirely (a bare string or number, the way a scalar type would
            // receive it). A reference has no single-scalar wire shape, so this can never be valid.
            return (null, false);
        }

        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return (null, true);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return (null, false);
        }

        if (!TryReadStringProperty(element, "entityTypeKey", out var entityTypeKey)
            || !TryReadStringProperty(element, "entityId", out var encryptedId))
        {
            return (null, false);
        }

        return (new EntityReferenceInput(entityTypeKey, encryptedId), true);
    }

    /// <summary>
    /// Reads one optional string property. Absent, null and JSON-null all yield null with success —
    /// a half-blank submission is <see cref="Validate"/>'s business, not Parse's. Any other JSON kind
    /// (number, bool, array, object) fails the WHOLE payload closed rather than being coerced into a
    /// string that would then be rejected late with a misleading message.
    /// </summary>
    private static bool TryReadStringProperty(JsonElement element, string name, out string? value)
    {
        value = null;

        if (!element.TryGetProperty(name, out var property)
            || property.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return true;
        }

        if (property.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        value = property.GetString();
        return true;
    }

    /// <summary>
    /// "Empty" means BOTH pieces are missing — mirroring
    /// <see cref="CurrencyValueTypeHandler.IsEmpty"/>'s ruling for its own two-piece value exactly,
    /// and for the same reason: this module never calls Validate when IsEmpty is true, so treating a
    /// half-blank submission as empty would let a genuinely-entered but incomplete reference through
    /// with no error at all.
    /// </summary>
    public bool IsEmpty(object? scalar)
    {
        if (scalar is null)
        {
            return true;
        }

        if (scalar is not EntityReferenceInput input)
        {
            // Parse returns no other non-null shape. Treated defensively as NOT empty, so Validate
            // gets to reject an unrecognized shape explicitly instead of this method waving it
            // through as "nothing to save".
            return false;
        }

        return string.IsNullOrWhiteSpace(input.EntityTypeKey)
            && string.IsNullOrWhiteSpace(input.EncryptedEntityId);
    }

    /// <summary>
    /// The SYNCHRONOUS half of the write gate: shape, registration, target-type policy, and id
    /// decryption. The remaining check — may this caller actually read the target row — needs a
    /// database read and therefore lives in <see cref="ValidateReferenceAsync"/>; see
    /// <see cref="IReferenceValidatingValueTypeHandler"/> for why it is a second method rather than
    /// this one blocking on an async call.
    ///
    /// <para>
    /// FIVE DISTINCT REFUSALS, each with its own message, because "the reference is invalid" is
    /// useless to whoever has to fix it. An unregistered entity type is a configuration or version
    /// problem; a target type this reference type does not allow is a code-owned policy decision; a
    /// target type that disagrees with the DEFINITION's pin is a tenant-owned policy decision, fixed by
    /// a different person in a different screen; an undecryptable id is a stale or tampered client
    /// value; a half-blank submission is a UI bug. Naming which one failed is the difference between a
    /// five-minute fix and an afternoon.
    /// </para>
    /// </summary>
    public Result<object?> Validate(object? scalar, CustomField definition)
    {
        var input = scalar as EntityReferenceInput ?? new EntityReferenceInput(null, null);

        var entityTypeKey = input.EntityTypeKey?.Trim();
        var encryptedId = input.EncryptedEntityId?.Trim();

        // 1. Both pieces present. IsEmpty has already let through anything that is not fully blank,
        //    so reaching here with a piece missing means a genuine half-submission.
        if (string.IsNullOrWhiteSpace(entityTypeKey) || string.IsNullOrWhiteSpace(encryptedId))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceIncomplete", new { key = definition.Key }]);
        }

        // 2. Registered. An unregistered key has no permission resource behind it, so there would be
        //    nothing for the authorization step below to check against -- which is exactly why this
        //    check has to come first and has to be a refusal rather than a shrug. Note the key is
        //    resolved through the registry rather than compared as a string, so the value stored below
        //    is the registry's own canonical casing, not whatever casing the client happened to send.
        var entityType = _entityTypes.Get(entityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.UnknownEntityType,
                _l["customFields.values.referenceUnknownEntityType", new { value = entityTypeKey, key = definition.Key }]);
        }

        // 3. Allowed as a target for THIS reference type. Always true here; UserReference overrides it
        //    with a real allowlist. Kept as a virtual hook rather than an if/else on Type so the two
        //    handlers share one copy of every other check in this method.
        if (!IsAllowedTargetType(entityType))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceTargetTypeNotAllowed",
                    new { key = definition.Key, allowed = AllowedTargetTypeDescription }]);
        }

        // 4. Agrees with the DEFINITION's pin, when there is one. An admin who pinned this field to
        //    Employee has said a Facility id is not a valid answer here, even though it is a perfectly
        //    valid EntityReference target in general -- so this is a tenant-owned policy check layered
        //    on top of step 3's code-owned one, and it comes before decryption for the same reason
        //    step 2 comes before step 3: the cheaper, more specific refusal first.
        //
        //    UNPINNED SKIPS THIS ENTIRELY. Null means "any target step 3 allows", which is what every
        //    reference field created before the pin existed is -- so this must never become an implicit
        //    "no target configured, therefore nothing is valid", which would refuse every write to
        //    every pre-existing reference field.
        //
        //    OrdinalIgnoreCase, matching IEntityTypeRegistry's own ConcurrentDictionary comparer. Both
        //    sides are normally canonical registry keys already (the pin is stored through
        //    NormalizeTargetEntityTypeKey; this key came out of the registry in step 2), so the
        //    leniency only bears on a pin written before that normalization existed -- where being
        //    lenient is right, because the admin did choose this type and a casing difference is not
        //    their error.
        //
        //    THE VALUE'S OWN KEY IS STILL WHAT GETS STORED, at the end of this method: entityType.Key,
        //    never the definition's pin. The two are equal at this instant precisely because of the
        //    check above, and writing the pin instead would silently rewrite the meaning of every
        //    stored row the day an admin re-points the field -- destroying the one property that keeps
        //    a historical reference readable, and the reason FieldVersionId exists at all.
        var pinnedTargetKey = definition.ReferenceTargetEntityTypeKey?.Trim();
        if (!string.IsNullOrWhiteSpace(pinnedTargetKey)
            && !string.Equals(entityType.Key, pinnedTargetKey, StringComparison.OrdinalIgnoreCase))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceTargetTypeMismatch",
                    new { key = definition.Key, expected = pinnedTargetKey, actual = entityType.Key }]);
        }

        // 5. Decryptable.
        //    clean localized 422 for this one field, never an exception escaping into a 500 that fails
        //    the caller's entire save.
        var entityId = _idEncryption.TryDecrypt(encryptedId);
        if (entityId is null || entityId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["customFields.values.referenceInvalidId", new { key = definition.Key }]);
        }

        return (object?)new EntityReferenceValue(entityType.Key, entityId.Value);
    }

    /// <summary>
    /// THE AUTHORIZATION HALF OF THE WRITE GATE. Requires that the caller could read the target row
    /// right now, through <see cref="IEntityReadAuthorizer.CanReadAsync"/> — which holds them to the
    /// TARGET entity type's own <c>{PermissionResource}.view</c> and resolves the row through the
    /// owning module's tenant-filtered context.
    ///
    /// <para>
    /// WITHOUT THIS CHECK the feature would be an exfiltration primitive rather than a reference: a
    /// caller who may edit an Admin record but may not read Employees could store an arbitrary
    /// Employee id and then read the name back through the resolve endpoint. Storing a pointer to
    /// data is a read of that data, deferred.
    /// </para>
    ///
    /// <para>
    /// ONE FLAT REFUSAL HERE, unlike <see cref="Validate"/>'s four. This is the one place in the
    /// feature where the caller supplies an arbitrary id, so it is the one place that could be turned
    /// into an existence oracle for other tenants' rows —
    /// <see cref="IEntityReadAuthorizer.CanReadAsync"/> collapses its four denial reasons into a
    /// single false precisely so that cannot happen, and this method must not undo that by reporting
    /// which one it was. The distinguishable reporting on the read side is safe for the opposite
    /// reason: by then the id is one this gate already approved.
    /// </para>
    ///
    /// <para>
    /// <paramref name="owner"/> IS IGNORED HERE, and that is the honest answer for this type rather
    /// than an omission: a general EntityReference is judged in the absolute — may this caller read
    /// that row — so the record doing the pointing does not change the answer. Wave 3.4's media
    /// reference types are judged relative to it, which is why the parameter exists at all; see
    /// <see cref="IReferenceValidatingValueTypeHandler"/>.
    /// </para>
    ///
    /// <para>
    /// VIRTUAL, for the same reason every other hook on this class is: a subclass that needs an extra
    /// check calls <c>base</c> first and adds to the result, so the read gate, the allowlist, the
    /// definition pin and the decryption keep existing exactly once for every reference type.
    /// </para>
    /// </summary>
    public virtual async Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar,
        CustomField definition,
        ReferenceOwnerContext owner,
        CancellationToken ct)
    {
        if (validatedScalar is not EntityReferenceValue reference)
        {
            // Only reachable if a caller invokes this without a successful Validate first. Fail
            // closed: never treat an unrecognized shape as an authorized reference.
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceIncomplete", new { key = definition.Key }]);
        }

        if (!await _readAuthorizer.CanReadAsync(reference.EntityTypeKey, reference.EntityId, ct))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.values.referenceTargetNotReadable", new { key = definition.Key }]);
        }

        return validatedScalar;
    }

    /// <summary>
    /// Whether this reference type may point at the given entity type. Unrestricted here — any
    /// registered type is a legal EntityReference target — and overridden by
    /// <see cref="UserReferenceValueTypeHandler"/> with a code-owned allowlist. Virtual rather than a
    /// switch on <see cref="Type"/> so that every other check in <see cref="Validate"/> exists exactly
    /// once for both handlers.
    /// </summary>
    protected virtual bool IsAllowedTargetType(EntityTypeItem entityType) => true;

    /// <summary>
    /// Human-readable rendering of the allowlist, interpolated into the refusal message so the caller
    /// is told what IS allowed rather than only that their choice was not. Never reached on this class,
    /// whose allowlist is "anything".
    /// </summary>
    protected virtual string AllowedTargetTypeDescription => string.Empty;

    /// <summary>
    /// The target this type offers when a definition is UNPINNED. Null here, and that null is the
    /// honest answer: any registered entity type is a legal EntityReference target, so an unpinned
    /// EntityReference field genuinely cannot tell a picker what to show and the client has to keep
    /// naming the type per value. <see cref="UserReferenceValueTypeHandler"/> overrides it, because its
    /// allowlist has exactly one member and therefore answers the question with no configuration at
    /// all -- which is what that class's own doc comment already asserted and nothing had yet surfaced
    /// to a client.
    /// </summary>
    protected virtual string? ImplicitTargetEntityTypeKey => null;

    /// <summary>
    /// DEFINITION-TIME half of the pin, and deliberately a NEAR-TWIN of steps 2 and 3 of
    /// <see cref="Validate"/> rather than a separate rule set: the same registry resolution, the same
    /// <see cref="IsAllowedTargetType"/> allowlist, the same canonical-key-not-client-casing outcome.
    /// The two run at different times on different inputs -- an admin pinning a definition, and an
    /// operator submitting a value -- and if they ever disagreed, a definition could be pinned to a
    /// target every value against it would then be refused for. They are separate methods rather than
    /// one shared helper only because their refusals must differ: this one names the VALUE TYPE
    /// ("a UserReference field can only target ..."), since there is no field key to blame at
    /// configuration time and the admin's question is "what may I choose"; Validate names the FIELD
    /// KEY, since an operator's question is "which field did I get wrong".
    ///
    /// <para>
    /// UNPINNING IS ALWAYS LEGAL and returns success with null -- both for a field that was never
    /// pinned and for one an admin deliberately widens back to "any allowed target". See
    /// <see cref="IEntityTargetedValueTypeHandler.NormalizeTargetEntityTypeKey"/>.
    /// </para>
    /// </summary>
    public Result<string?> NormalizeTargetEntityTypeKey(string? submittedTargetEntityTypeKey)
    {
        var submitted = submittedTargetEntityTypeKey?.Trim();

        if (string.IsNullOrWhiteSpace(submitted))
        {
            return Result.Success<string?>(null);
        }

        var entityType = _entityTypes.Get(submitted);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.UnknownEntityType,
                _l["customFields.referenceTargetUnknownEntityType", new { value = submitted }]);
        }

        if (!IsAllowedTargetType(entityType))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.referenceTargetTypeNotAllowed",
                    new { valueType = Type, allowed = AllowedTargetTypeDescription }]);
        }

        // The REGISTRY's key, never the admin's string -- so the pin a value is later compared against
        // is in the same canonical casing Validate resolves a submitted value's key into. Storing the
        // raw input instead would leave that comparison dependent on whatever casing the admin's client
        // happened to send the day the field was configured.
        return Result.Success<string?>(entityType.Key);
    }

    /// <inheritdoc />
    public string? ResolveTargetEntityTypeKey(string? configuredTargetEntityTypeKey)
    {
        var configured = configuredTargetEntityTypeKey?.Trim();

        if (string.IsNullOrWhiteSpace(configured))
        {
            return ImplicitTargetEntityTypeKey;
        }

        // Re-resolved rather than echoed. A row written before NormalizeTargetEntityTypeKey existed may
        // hold non-canonical casing, and the client is about to put this straight into
        // GET /api/v1/entity-lookup/{entityTypeKey}. Falls back to the stored string for a key that no
        // longer resolves at all (an entity type retired since the field was pinned): reporting what is
        // configured beats reporting nothing, and the lookup endpoint refuses it with its own clear
        // "unknown entity type" instead of the client silently rendering a plain text box.
        return _entityTypes.Get(configured)?.Key ?? configured;
    }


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
                _idEncryption.Encrypt(entityId))
            : null;
}

/// <summary>
/// Wave 4. The parsed-but-not-yet-validated payload for a reference value: the target entity-type key
/// and the ENCRYPTED target id, both exactly as submitted and neither validated until
/// <see cref="EntityReferenceValueTypeHandler.Validate"/> runs. Mirrors
/// <see cref="CurrencyInput"/>'s shape and role for its own two-piece value.
/// </summary>
/// <param name="EntityTypeKey">Target entity-type key as submitted; not yet checked against the registry.</param>
/// <param name="EncryptedEntityId">
/// Target id as submitted — the opaque string <see cref="IIdEncryptionService.Encrypt"/> produced.
/// Deliberately still encrypted at this stage: decryption is a validation step with its own refusal
/// message, not a parsing step.
/// </param>
public sealed record EntityReferenceInput(string? EntityTypeKey, string? EncryptedEntityId);

/// <summary>
/// Wave 4. A validated reference: a registered, policy-approved entity-type key in the registry's own
/// canonical casing, plus the DECRYPTED target id. This is what
/// <see cref="EntityReferenceValueTypeHandler.Write"/> persists, and both pieces are always populated
/// together — unlike <see cref="CurrencyValue"/>, neither is typed nullable here, because unlike
/// Project's reassembly of a currency pair there is no read path that reuses this shape to hand back
/// whatever the columns happen to contain. <see cref="EntityReferenceProjection"/> is that shape.
/// </summary>
public sealed record EntityReferenceValue(string EntityTypeKey, Guid EntityId);

/// <summary>
/// Wave 4. What a READ hands back for a reference value: the target's entity-type key and its id
/// re-encrypted for the wire. No display name, on purpose — see
/// <see cref="EntityReferenceValueTypeHandler.Project"/>. A client renders this by calling the entity
/// lookup's resolve endpoint, which re-applies the target type's own read permission and reports,
/// distinguishably, whether the target resolved, is gone, or is not the caller's to read.
/// </summary>
/// <param name="EntityTypeKey">The target's registered entity-type key, canonical casing.</param>
/// <param name="EntityId">The target's id, encrypted — never the raw Guid.</param>
public sealed record EntityReferenceProjection(string EntityTypeKey, string EntityId);
