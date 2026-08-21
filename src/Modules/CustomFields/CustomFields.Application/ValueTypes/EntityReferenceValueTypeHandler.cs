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
/// THE TARGET TYPE IS STORED PER VALUE, not read from the definition, and that is a deliberate
/// limitation of this wave rather than the end state. There is no per-definition "which entity type
/// does this field point at" configuration yet: <c>CustomField.Options</c> is the only definition-level
/// free-text slot, and claiming it would mean declaring <c>HasOptions: true</c>, which routes this type
/// through <see cref="SelectOptionsOwnership"/> and every Select-shaped option path in the module
/// (option-id resolution, read-side option rendering, backfill's isSelect branch) — a much larger and
/// riskier change than a reference field needs. So the client sends the target type with each value,
/// and the row records what it actually pointed at. That has one genuine upside worth keeping even
/// once definition-level pinning lands: a historical value stays interpretable after the definition is
/// re-pointed, which is the same invariant <c>FieldVersionId</c> exists for.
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
/// WHAT A READ RETURNS WHEN THE TARGET IS GONE. Nothing propagates a delete into these columns: the
/// outbox exists, but neither the publish nor the subscribe half is built, and there is no cross-module
/// FK to cascade (there cannot be one). So a stored reference can outlive its target, and
/// <see cref="Project"/> is written for that case as the normal case, not the exceptional one. It
/// returns the reference itself — target type plus encrypted id — and NEVER null, because null is what
/// "this field was never filled in" looks like, and an operator staring at a blank cell has to be able
/// to tell those apart. The name is then resolved separately, and the resolve reports four
/// distinguishable outcomes (resolved / gone / not permitted / type unknown) with exactly one merge
/// preserved: gone and another-tenant's stay indistinguishable. See
/// <see cref="IEntityLookupRegistry.ResolveAsync"/> for why that is the right line, and why it does
/// not contradict <see cref="IEntityReadAuthorizer.CanReadAsync"/>'s flat false.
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
public class EntityReferenceValueTypeHandler : IValueTypeHandler, IReferenceValidatingValueTypeHandler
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
    /// option-id resolution. The target-type configuration this type eventually wants is not an option
    /// list and must not be modelled as one.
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
    /// FOUR DISTINCT REFUSALS, each with its own message, because "the reference is invalid" is
    /// useless to whoever has to fix it. An unregistered entity type is a configuration or version
    /// problem; a disallowed target type is a policy decision; an undecryptable id is a stale or
    /// tampered client value; a half-blank submission is a UI bug. Naming which one failed is the
    /// difference between a five-minute fix and an afternoon.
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

        // 4. Decryptable. TryDecrypt, not Decrypt: a stale, truncated or tampered id must become a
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
    /// </summary>
    public async Task<Result<object?>> ValidateReferenceAsync(
        object? validatedScalar, CustomField definition, CancellationToken ct)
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
