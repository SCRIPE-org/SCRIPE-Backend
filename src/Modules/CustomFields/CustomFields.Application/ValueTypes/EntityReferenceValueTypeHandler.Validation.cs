using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;

namespace CustomFields.Application.ValueTypes;

/// <summary>
/// Represents the EntityReferenceValueTypeHandler type.
/// </summary>
public partial class EntityReferenceValueTypeHandler
{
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
                _l["customFields.values.referenceIncomplete", new { key = definition.Key }]
            );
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
                _l[
                    "customFields.values.referenceUnknownEntityType",
                    new { value = entityTypeKey, key = definition.Key }
                ]
            );
        }

        // 3. Allowed as a target for THIS reference type. Always true here; UserReference overrides it
        //    with a real allowlist. Kept as a virtual hook rather than an if/else on Type so the two
        //    handlers share one copy of every other check in this method.
        if (!IsAllowedTargetType(entityType))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[
                    "customFields.values.referenceTargetTypeNotAllowed",
                    new { key = definition.Key, allowed = AllowedTargetTypeDescription }
                ]
            );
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
        if (
            !string.IsNullOrWhiteSpace(pinnedTargetKey)
            && !string.Equals(entityType.Key, pinnedTargetKey, StringComparison.OrdinalIgnoreCase)
        )
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[
                    "customFields.values.referenceTargetTypeMismatch",
                    new
                    {
                        key = definition.Key,
                        expected = pinnedTargetKey,
                        actual = entityType.Key,
                    }
                ]
            );
        }

        // 5. Decryptable.
        //    clean localized 422 for this one field, never an exception escaping into a 500 that fails
        //    the caller's entire save.
        var entityId = _idEncryption.TryDecrypt(encryptedId);
        if (entityId is null || entityId == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["customFields.values.referenceInvalidId", new { key = definition.Key }]
            );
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
    /// <paramref name="owner"/> is ignored here, and that is intentional for this type rather
    /// than an omission: a general EntityReference is evaluated in the absolute — may this caller read
    /// that target row — so the record doing the pointing does not change the authorization outcome.
    /// Media and file reference types are evaluated relative to the owner entity, which is why the parameter exists;
    /// see <see cref="IReferenceValidatingValueTypeHandler"/>.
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
        CancellationToken ct
    )
    {
        if (validatedScalar is not EntityReferenceValue reference)
        {
            // Only reachable if a caller invokes this without a successful Validate first. Fail
            // closed: never treat an unrecognized shape as an authorized reference.
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.values.referenceIncomplete", new { key = definition.Key }]
            );
        }

        if (!await _readAuthorizer.CanReadAsync(reference.EntityTypeKey, reference.EntityId, ct))
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                _l["customFields.values.referenceTargetNotReadable", new { key = definition.Key }]
            );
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
                _l["customFields.referenceTargetUnknownEntityType", new { value = submitted }]
            );
        }

        if (!IsAllowedTargetType(entityType))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l[
                    "customFields.referenceTargetTypeNotAllowed",
                    new { valueType = Type, allowed = AllowedTargetTypeDescription }
                ]
            );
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
}
