using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Application.VisibilityRules;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for SaveEntityCustomFieldValuesCommand. Runs the same three security
/// gates as GetEntityCustomFieldValuesQueryHandler (registered type, update
/// permission, tenant-scoped existence), then full-replaces every active
/// definition's value: present in the body -> validated and set; absent -> any
/// existing row is nulled in place, never deleted (see design doc §5.3).
/// </summary>
public sealed class SaveEntityCustomFieldValuesCommandHandler : IRequestHandler<SaveEntityCustomFieldValuesCommand, Result>
{
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IEntityFieldValueOptionRepository _entityFieldValueOptions;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ILogger<SaveEntityCustomFieldValuesCommandHandler> _logger;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly IFieldVisibilityRuleLoader _visibilityRules;
    private readonly IFieldVisibilityEvaluator _visibility;

    public SaveEntityCustomFieldValuesCommandHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IEntityFieldValueRepository entityFieldValues,
        IEntityFieldValueOptionRepository entityFieldValueOptions,
        IValueTypeHandlerRegistry registry,
        ILogger<SaveEntityCustomFieldValuesCommandHandler> logger,
        ICustomFieldRestrictionResolver restrictions,
        IFieldVisibilityRuleLoader visibilityRules,
        IFieldVisibilityEvaluator visibility)
    {
        _definitions = definitions;
        _values = values;
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _entityFieldValues = entityFieldValues;
        _entityFieldValueOptions = entityFieldValueOptions;
        _registry = registry;
        _logger = logger;
        _restrictions = restrictions;
        _visibilityRules = visibilityRules;
        _visibility = visibility;
    }

    public async Task<Result> Handle(SaveEntityCustomFieldValuesCommand request, CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.update"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenUpdate"]);
        }

        // NOTE: unlike entity.invalidId / _l.NotFound("record") used by the sibling
        // query handler's brief, those keys don't exist in resources -- Task 10's
        // review caught the same defect. Use the real customFields.values.* keys
        // Task 10 added instead (see task-11-brief.md localization correction).
        var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["customFields.values.invalidOwnerId"]);
        }
        var ownerId = decrypted.Value;

        var tenantId = _currentUser.EffectiveTenantId;
        if (!await _existence.ExistsAsync(request.EntityTypeKey, ownerId, tenantId, ct))
        {
            var entityDisplayName = _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                ? entityType.DisplayNameAr
                : entityType.DisplayNameEn;
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]);
        }

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);
        var definitionsByKey = definitions.ToDictionary(d => d.Key, StringComparer.Ordinal);

        var unknownKeys = request.Values.Keys.Where(k => !definitionsByKey.ContainsKey(k)).ToList();
        if (unknownKeys.Count > 0)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownKey", new { keys = string.Join(", ", unknownKeys) }]);
        }

        // ── Tier 1 field-level security, write side (pre-plan ruling R5) ──────
        //
        // Resolved ONCE for the whole request, keyed on the owner entity type's own
        // permission resource -- never on "custom-fields". See
        // ICustomFieldRestrictionResolver for why this is a handler-level control and
        // not a middleware one.
        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);

        // An EXPLICIT write to a restricted key is rejected, and the whole request
        // fails. Two deliberate choices here:
        //
        //  1. REJECT, not silently strip. Dropping the key would tell the client its
        //     save applied as submitted while one field was quietly discarded -- the
        //     worst of the three options, because nothing surfaces the divergence.
        //  2. The keys ARE named in the message. This does disclose that a field with
        //     that key exists on this entity type, to a caller who guessed it -- a
        //     weak enumeration oracle, accepted deliberately: the caller had to know
        //     the exact machine key to reach here, field keys are business metadata
        //     rather than data, and an API integration built when its role held wider
        //     permissions cannot be fixed against an unnamed error. The VALUE is never
        //     echoed, which is the part that actually matters.
        //
        // Placed after the unknown-key check so a typo is reported as a typo, and
        // before every mutation below so the rejection is atomic -- consistent with
        // the reorder handler's two-pass shape.
        if (restrictedKeys.Count > 0)
        {
            var restrictedIncomingKeys = request
                .Values.Keys.Where(restrictedKeys.Contains)
                .ToList();
            if (restrictedIncomingKeys.Count > 0)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l[
                        "customFields.values.forbiddenRestrictedFields",
                        new { keys = string.Join(", ", restrictedIncomingKeys) }
                    ]);
            }
        }

        // D13/C4: every definition SHOULD have a FieldVersion twin by now
        // (Step 1.2's backfill, or Task 4's inline creation for anything
        // made after Step 1.3 shipped). A definition with no twin is a
        // narrow, expected gap -- created in the window between Step 1.2's
        // backfill running and Task 4's Create-handler change going live --
        // and is skipped below rather than failing the save; re-running the
        // Step 1.2 backfill command closes such gaps retroactively.
        // GetByDefinitionIdsAsync returns every non-deleted FieldVersion for these
        // definitions across ALL Status values (Draft/Published/Deprecated/Archived),
        // not just the current one -- a bare .ToDictionary(v => v.FieldDefinitionId)
        // would throw ArgumentException the instant any definition has 2+ FieldVersion
        // rows. Nothing in this task's own scope can produce that yet (Create mints
        // exactly one bundle, the backfill is idempotent, Update stays untouched), but
        // the schema is explicitly built for it -- FieldVersionConfiguration.cs's
        // unique index is (FieldDefinitionId, VersionNumber), not (FieldDefinitionId)
        // alone -- so filter to Published and pick the latest by VersionNumber using
        // the (FieldDefinitionId, Status) index that already exists for exactly this
        // "get the currently Published version" lookup.
        var definitionIds = definitions.Select(d => d.Id).ToList();
        var versionsByDefinitionId = (await _fieldVersions.GetByDefinitionIdsAsync(definitionIds, ct))
            .Where(v => v.Status == FieldVersionStatus.Published)
            .GroupBy(v => v.FieldDefinitionId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.VersionNumber).First());

        var versionIds = versionsByDefinitionId.Values.Select(v => v.Id).ToList();
        var optionsByVersionId = (await _fieldOptions.GetByVersionIdsAsync(versionIds, ct))
            .GroupBy(o => o.FieldVersionId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<CustomFields.Domain.Entities.FieldOption>)g.ToList());

        // Grouped, not a bare ToDictionary: the global tenant filter surfaces both a
        // tenant-scoped row and a global (TenantId == null) row for the same
        // CustomFieldId when both legitimately exist (same convention as
        // CustomField itself -- see CustomFieldConfiguration.cs). A bare
        // .ToDictionary(v => v.CustomFieldId) throws ArgumentException the moment
        // that happens; GroupBy can't produce duplicate keys, and the tenant-scoped
        // row wins over the inherited global one when both are present, so an
        // explicit tenant write updates its own row instead of the global default.
        var existingByFieldId = (await _values.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct))
            .GroupBy(v => v.CustomFieldId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());

        // C3: joined to the OLD shape by Id, not by (tenant, definition) --
        // EntityFieldValue.Id always equals the CustomFieldValue.Id it
        // mirrors (this task mints it that way below; Task 6's historical
        // backfill does the same), so a plain Id-keyed set is sufficient.
        // Do NOT build a second GroupBy/tie-break lookup here the way
        // existingByFieldId does above -- that pattern exists there
        // specifically because two CustomFieldValue rows (global + tenant-
        // scoped) can share one CustomFieldId; an EntityFieldValue.Id is a
        // real primary key and can never collide the same way.
        var existingEntityFieldValueIds = (await _entityFieldValues.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct))
            .ToDictionary(v => v.Id);

        // Wave 3.1 Task 8 (rulings R1/R9.2): bulk-loaded ONCE before the
        // per-definition loop below, same reasoning as existingEntityFieldValueIds
        // immediately above -- only an EXISTING EntityFieldValue could have prior
        // MultiSelect child rows (a brand-new row can't yet), so this is keyed off
        // exactly the same id set.
        var existingChildOptionsByEfvId = (await _entityFieldValueOptions.GetByEntityFieldValueIdsAsync(
                existingEntityFieldValueIds.Keys.ToList(), ct))
            .GroupBy(o => o.EntityFieldValueId)
            .ToDictionary(g => g.Key, g => g.ToList());

        // -- Wave 5 row 5.3: visibility rules, write side (pre-plan rulings R3/R3a/R4/R5) --------
        //
        // Resolved in a PRE-PASS, before the loop, and that is a correctness requirement rather
        // than tidiness. A rule's condition reads a SIBLING field's value, and `row` below is the
        // tracked `existingByFieldId` entry that this loop mutates IN PLACE. Definitions iterate in
        // `OrderBy(SortOrder).ThenBy(Key)`, so evaluating inline would read an operand that had
        // already been overwritten whenever the operand sorts earlier than its target -- making the
        // outcome depend on admin-chosen sort order.
        var hiddenKeys = await ResolveRuleHiddenKeysAsync(
            definitions, versionsByDefinitionId, existingByFieldId, request, ct);

        foreach (var definition in definitions)
        {
            // THE CASE THIS WHOLE SLICE EXISTS FOR (pre-plan ruling R5).
            //
            // This request body is a FULL REPLACE: a key absent from it clears that
            // definition's stored value. A caller who may not READ this field never
            // received it, so their client necessarily omits it -- and without this
            // skip, the omission would destroy a value they were never allowed to see.
            // No attacker, no interaction, no warning. That is why the write side had
            // to land before the read filter, not after it.
            //
            // `continue` before the registry lookup and before the required check, both
            // deliberate:
            //
            //  - before the registry lookup, so a corrupt ValueType on a field the
            //    caller cannot see does not fail their save with an error naming a
            //    field they have never heard of;
            //  - before the required check, because that check treats an omitted value
            //    as a violation. Firing it here would make the record permanently
            //    unsavable for this caller: the value it demands is precisely the one
            //    they are forbidden to supply. Skipping instead means a restricted
            //    REQUIRED field with no stored value can pass, which is a completeness
            //    hole -- closed at CONFIGURATION time by ruling R6 (a required field
            //    may not be restricted, guarded on both mutation paths), never at save
            //    time. An unsavable record is the worse failure of the two.
            //
            // An explicit write to a restricted key never reaches here: it was
            // rejected above, before any mutation.
            if (restrictedKeys.Contains(definition.Key))
            {
                continue;
            }

            // TryGet (not Get): every CustomFieldValueType member has a registered
            // handler today (verified by DI registration + ValueTypeHandlerRegistryTests),
            // so a miss here is unreachable via any real enum value -- but it IS
            // reachable via a corrupt/out-of-range persisted ValueType, and this loop
            // runs before the per-row skip below, across every definition on this
            // entity type. Get() throws InvalidOperationException, which would turn a
            // single corrupt row into an unhandled 500 that poisons the ENTIRE save
            // for this entity type instead of just that one field. Fail the same way
            // AssignScalar's old defensive `default:` branch did -- a clean, localized
            // 400 for the specific field, review finding M-1 (Task 7 review).
            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.values.unsupportedType", new { key = definition.Key }]);
            }

            var hasIncomingValue = request.Values.TryGetValue(definition.Key, out var raw);
            object? scalar = null;
            if (hasIncomingValue)
            {
                var (extracted, wasExtractable) = handler.Parse(raw);
                if (!wasExtractable)
                {
                    // The body's JSON shape for this key can't be a scalar (e.g. an
                    // array or object), or a JSON number couldn't be represented as
                    // decimal (out of range) -- reject cleanly instead of letting
                    // Parse throw into the caller.
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.unsupportedType", new { key = definition.Key }]);
                }
                scalar = extracted;
            }

            // The required check must run unconditionally -- before the "nothing to
            // do" skip below -- so a required field that is merely omitted from the
            // body (never had a stored row either) is still rejected. Running the
            // skip-check first would `continue` straight past this check for that
            // exact case, silently accepting an incomplete submission (D6, full
            // replace: omission of a required field is itself the violation).
            if (definition.IsRequired && handler.IsEmpty(scalar))
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    _l["customFields.values.required", new { key = definition.Key }]);
            }

            // -- Wave 5 row 5.3 (rulings R4/R5/R6): hidden by a Context visibility rule ----------
            //
            // The field does not apply to this record in its post-save state, so it leaves the
            // full-replace set ENTIRELY: absent, explicit null, or an explicit value all preserve
            // whatever is already stored. `continue` here bypasses every write statement below for
            // this definition, exactly as the restricted-key skip above does.
            //
            // PRESERVING ONLY ON ABSENCE WOULD LOSE DATA, which is why the check is unconditional.
            // The frontend's own payload builder sends an explicit `null` for any rendered-but-empty
            // field, and `hasIncomingValue` is a plain key-presence test -- so an explicit null IS
            // an incoming value and would otherwise fall through and clear the row. Any client that
            // renders a hidden field, including one written before this wave or one that ignores the
            // hidden flag, would destroy the value this feature exists to preserve.
            //
            // AN EXPLICIT WRITE IS IGNORED HERE, NOT REJECTED -- deliberately diverging from the
            // restricted-key handling above, which 403s the whole request. Field-level security is a
            // security boundary and must fail loudly; a visibility rule is PRESENTATION, and a rule
            // that can fail an otherwise-valid save turns a display preference into an outage for
            // every client that submits its whole form model. Logged at Debug so the divergence is
            // recoverable from logs without breaking the save.
            //
            // PLACED AFTER THE REQUIRED CHECK, which is the opposite of where the restricted skip
            // sits, and the asymmetry is deliberate. Tier 1 skips restricted keys BEFORE that check
            // because a restricted required field is reachable in principle and failing there would
            // make the record permanently unsavable. Here the combination is unreachable by
            // construction -- ruling R6 refuses a rule on a required field AND refuses making a rule
            // target required -- so leaving the check in front means a configuration bug that
            // defeated both guards surfaces loudly instead of being silently preserved.
            if (hiddenKeys.Contains(definition.Key))
            {
                if (hasIncomingValue)
                {
                    _logger.LogDebug(
                        "Visibility rules: ignored a submitted value for custom field {FieldKey} on "
                            + "{EntityTypeKey}; the field is hidden for this record's current state "
                            + "and its stored value is preserved unchanged.",
                        definition.Key,
                        request.EntityTypeKey);
                }

                continue;
            }

            if (!hasIncomingValue && !existingByFieldId.ContainsKey(definition.Id))
            {
                continue;
            }

            var isNewRow = !existingByFieldId.TryGetValue(definition.Id, out var row);
            row ??= new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                // EffectiveTenantId (not TenantId) -- matches the tenant the existence
                // gate above already checked against, so a new row is always stamped
                // with the same tenant the write was authorized under.
                TenantId = _currentUser.EffectiveTenantId,
                EntityTypeKey = request.EntityTypeKey,
                OwnerEntityId = ownerId,
                CustomFieldId = definition.Id,
            };

            // IsEmpty MUST gate Validate, not just the required check above: an
            // optional field cleared by omission or explicit null/blank still has
            // `scalar` blank here, and (unlike the old inline switch, whose Select
            // case was only ever reached from inside an `if (scalar is not null)`
            // guard) IValueTypeHandler.Validate is not itself null-safe for every
            // type -- SelectValueTypeHandler.Validate(null, ...) fails validation
            // (no configured option is null/blank), and Number/Boolean/Date's
            // TryToXxx(null, ...) helpers likewise fail their pattern match on a
            // null scalar. Skipping Validate here and leaving validatedScalar null
            // reproduces AssignScalar's old `if (scalar is null) return null;`
            // short-circuit -- handler.Write(null, ...) below then nulls all 4
            // shared columns exactly like AssignScalar's unconditional top-of-method
            // nulling did.
            object? validatedScalar = null;
            if (!handler.IsEmpty(scalar))
            {
                var validated = handler.Validate(scalar, definition);
                if (validated.IsFailure)
                {
                    return validated.Error;
                }
                validatedScalar = validated.Value;

                // Wave 4: the SECOND, asynchronous validation pass, for a value type whose write gate
                // needs the database -- today only EntityReference/UserReference, whose gate is "may
                // this caller actually read the record they are pointing at". Gated on the optional
                // IReferenceValidatingValueTypeHandler interface rather than on a concrete-class test,
                // so a future type with the same need is picked up here with no edit; see that
                // interface's own doc comment for why the check cannot live inside the synchronous
                // Validate above (it would mean blocking a request thread inside this per-field loop).
                //
                // Placed INSIDE the !IsEmpty branch and immediately after Validate, both deliberately.
                // Inside, because an empty value has no target to authorize and clearing a reference
                // must not require permission on whatever it used to point at. Immediately after,
                // because it consumes Validate's own output -- an implementation is entitled to assume
                // shape and registration already hold, and reassigning validatedScalar from its result
                // is what keeps the pre-authorization value from reaching Write below.
                //
                // OMITTING THIS CALL ON A FUTURE WRITE PATH IS A SECURITY HOLE, not a missing feature:
                // the synchronous Validate alone will happily store a reference to a record the caller
                // cannot read, which is a deferred read of that record's data. Since Wave 3.4 it is
                // also the TENANT fence for the two media reference types (File, Image), whose target
                // table has a nullable TenantId -- so skipping it there stores a cross-tenant
                // reference, not merely an unreadable one.
                //
                // THE OWNER CONTEXT CARRIES entityType.Key, NEVER request.EntityTypeKey. The former is
                // what IEntityTypeRegistry.Get resolved at the top of this method -- the registry's own
                // canonical casing -- and the media handlers compare it against the owner key stored on
                // a media row, which was itself written in canonical form. Passing the client's raw
                // string would make that comparison depend on however the caller happened to spell the
                // key, which is exactly how an owner-pair fence starts refusing legitimate writes (or,
                // with a looser comparison, stops refusing illegitimate ones). ownerId is likewise the
                // decrypted id the existence gate above already checked in the caller's own tenant.
                if (handler is IReferenceValidatingValueTypeHandler referenceValidator)
                {
                    var authorized = await referenceValidator.ValidateReferenceAsync(
                        validatedScalar,
                        definition,
                        new ReferenceOwnerContext(entityType.Key, ownerId),
                        ct);
                    if (authorized.IsFailure)
                    {
                        return authorized.Error;
                    }
                    validatedScalar = authorized.Value;
                }
            }

            handler.Write(validatedScalar, row.ToWriter());

            if (isNewRow)
            {
                await _values.AddAsync(row, ct);
            }

            // Dual-write (design spec §8 Wave 1 Step 1.3): mirror this
            // definition's value into EntityFieldValue in the SAME
            // SaveChangesAsync call below -- no separate scope, no
            // explicit transaction (Global Constraints C1/C4).
            if (versionsByDefinitionId.TryGetValue(definition.Id, out var version))
            {
                var efvIsNew = !existingEntityFieldValueIds.TryGetValue(row.Id, out var efv);
                efv ??= new CustomFields.Domain.Entities.EntityFieldValue
                {
                    Id = row.Id,
                    TenantId = row.TenantId,
                    EntityTypeKey = row.EntityTypeKey,
                    OwnerEntityId = row.OwnerEntityId,
                    FieldDefinitionId = definition.Id,
                    FieldVersionId = version.Id,
                    ConcurrencyStamp = Guid.NewGuid(), // D11: set once, never regenerated on update
                };

                // Reuses the SAME validatedScalar computed above (gated by
                // handler.IsEmpty, never re-validated here) -- mirrors the
                // pre-port code's own behavior of copying row.ValueXxx onto
                // efv.ValueXxx rather than re-running validation a second time.
                handler.Write(validatedScalar, efv.ToWriter());
                efv.ValueOptionId = null;

                // Select's ValueOptionId resolution and MultiSelect's child-row
                // resolution are intentionally NOT part of IValueTypeHandler.Write
                // (R9.2): Write only knows the shared scalar columns, never
                // EntityFieldValue's option-specific ValueOptionId column or the
                // EntityFieldValueOption child table. Both now share ONE match rule
                // (OptionResolution.ResolveSingle/ResolveMany, ValueTypes/
                // OptionResolution.cs) instead of Select's resolution staying a
                // hand-copy the way it was before Wave 3.1 Task 8 -- the exact
                // "two independent code paths that happen to agree today" drift risk
                // R9's own reasoning section names.
                //
                // Wave 2 Step 2.1 Task 10 (D34, fix round): this was the last live
                // hardcoded `== CustomFieldValueType.Select` gate in the module -- the
                // ORIGINAL that BackfillEntityFieldValuesCommandHandler's own equivalent
                // gate was hand-mirrored from ("same tie-break SaveEntityCustomFieldValuesCommandHandler's
                // own dual-write uses for this exact lookup"). Now routed through the
                // same registry-driven SelectOptionsOwnership.OwnsOptions check as every
                // other Options-ownership gate in the module.
                //
                // The desired MultiSelect child-row set is computed unconditionally
                // (defaults to empty) and always run through ReplaceChildOptionRowsAsync
                // below, even for a non-MultiSelect field: existingChildOptionsByEfvId
                // only ever has an entry for an efv.Id that MultiSelect itself
                // previously populated, so this is a cheap no-op dictionary miss for
                // every other type -- and it means a value that stops being MultiSelect
                // (or is simply cleared) can never leave orphaned child rows behind,
                // without a separate `== MultiSelect` branch anywhere in this seam.
                IReadOnlyList<(Guid FieldOptionId, string Label)> desiredChildRows =
                    Array.Empty<(Guid, string)>();

                if (_registry.OwnsOptions(definition.ValueType)
                    && optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
                {
                    switch (validatedScalar)
                    {
                        case string singleLabel:
                            efv.ValueOptionId = OptionResolution.ResolveSingle(candidateOptions, singleLabel);
                            break;

                        case IReadOnlyList<string> multiLabels:
                            desiredChildRows = OptionResolution.ResolveMany(candidateOptions, multiLabels);
                            break;
                    }
                }

                await ReplaceChildOptionRowsAsync(efv, desiredChildRows, existingChildOptionsByEfvId, ct);

                if (efvIsNew)
                {
                    await _entityFieldValues.AddAsync(efv, ct);
                }
            }
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase) == true)
        {
            // D17: two concurrent first-time saves of the same owner record
            // can both pass the existing-row checks above and then race on
            // SaveChangesAsync -- the loser now hits either unique index
            // (CustomFieldValueConfiguration.cs or, since this task,
            // EntityFieldValueConfiguration.cs) instead of an app-level
            // pre-check. Whole-request-fails is correct here: this save is
            // already all-or-nothing by design (one loop, one SaveChanges),
            // so failing the whole request on a genuine concurrent-edit
            // collision is semantically honest -- the client's view was
            // stale and should re-fetch. Same pattern as
            // CreateCustomFieldCommandHandler.cs's own TOCTOU catch.
            //
            // Logged at Warning (not Error) -- this is an expected, handled
            // condition (two users saving at once), not a fault. D17's own
            // rationale for catching this at all is that on-call needs to
            // tell that benign population apart from "the dual-write is
            // structurally broken" from logs alone -- the inner exception's
            // message is included so the two populations stay distinguishable
            // without needing to reproduce the race.
            _logger.LogWarning(
                dbEx,
                "Custom field value save hit a unique-constraint conflict for owner {OwnerId} in entity type {EntityTypeKey} -- treating as a benign concurrent-edit race (D17). Inner exception: {InnerExceptionMessage}",
                ownerId, request.EntityTypeKey, dbEx.InnerException?.Message);
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customFieldValue"));
        }

        return Result.Success();
    }

    /// <summary>
    /// Wave 3.1 Task 8 (rulings R1/R9.2): full-replaces one EntityFieldValue's
    /// MultiSelect child rows (EntityFieldValueOption) against the DESIRED set
    /// this seam just resolved via OptionResolution.ResolveMany -- called
    /// unconditionally for every field in the loop above, not just MultiSelect
    /// ones (see the call site's own comment for why that is both correct and
    /// cheap).
    ///
    /// Diff-based, deliberately NOT a blind delete-all-then-insert-all: two rows
    /// sharing the (EntityFieldValueId, FieldOptionId) unique index
    /// (EntityFieldValueOptionConfiguration.cs) at the same instant inside ONE
    /// SaveChangesAsync batch -- e.g. a fresh insert for a re-selected option
    /// racing the delete of its own now-stale row for that SAME option -- would
    /// otherwise trip that index as a spurious UNIQUE-constraint
    /// DbUpdateException, which the catch block above would misreport as a
    /// benign D17 concurrent-edit race even though nothing concurrent happened.
    /// Reusing (not deleting+recreating) a row whose FieldOptionId is still
    /// selected also preserves that row's own audit trail (CreatedAt) across an
    /// edit that did not actually touch that particular selection.
    /// </summary>
    private async Task ReplaceChildOptionRowsAsync(
        CustomFields.Domain.Entities.EntityFieldValue efv,
        IReadOnlyList<(Guid FieldOptionId, string Label)> desired,
        IReadOnlyDictionary<Guid, List<CustomFields.Domain.Entities.EntityFieldValueOption>> existingByEfvId,
        CancellationToken ct)
    {
        var existing = existingByEfvId.TryGetValue(efv.Id, out var rows)
            ? rows
            : new List<CustomFields.Domain.Entities.EntityFieldValueOption>();

        if (existing.Count == 0 && desired.Count == 0)
        {
            return;
        }

        var existingByOptionId = existing.ToDictionary(o => o.FieldOptionId);
        var desiredIds = new HashSet<Guid>(desired.Select(d => d.FieldOptionId));

        foreach (var stale in existing.Where(o => !desiredIds.Contains(o.FieldOptionId)))
        {
            _entityFieldValueOptions.Delete(stale);
        }

        for (var i = 0; i < desired.Count; i++)
        {
            var (fieldOptionId, label) = desired[i];
            if (existingByOptionId.TryGetValue(fieldOptionId, out var keep))
            {
                // Still selected -- update its position/snapshot in place rather
                // than delete+recreate (see this method's own doc comment for why
                // that matters beyond mere efficiency).
                keep.SortOrder = i;
                keep.OptionLabelSnapshot = label;
            }
            else
            {
                await _entityFieldValueOptions.AddAsync(new CustomFields.Domain.Entities.EntityFieldValueOption
                {
                    Id = Guid.NewGuid(),
                    TenantId = efv.TenantId,
                    EntityFieldValueId = efv.Id,
                    FieldOptionId = fieldOptionId,
                    SortOrder = i,
                    OptionLabelSnapshot = label,
                }, ct);
            }
        }
    }

    /// <summary>
    /// Resolves which custom-field keys are hidden by a <c>Context</c> visibility rule for THIS record
    /// in the state this save is about to leave it in -- Wave 5 row 5.3, pre-plan rulings R3/R3a.
    ///
    /// EVALUATED AGAINST THE POST-MERGE STATE
    /// -------------------------------------
    /// Each field's value is the REQUEST's value where the key is present, and the STORED value where
    /// it is absent. Never "absent means empty".
    ///
    /// Both halves matter. Using stored values only would hide a field whose controlling operand this
    /// same request is turning on, discarding a value the user legitimately submitted alongside it.
    /// Treating an absent key as empty would flip visibility for exactly the callers whose restricted
    /// fields the read path omits -- they never receive the field, so their client cannot echo it --
    /// making a presentation outcome depend on the caller, which is the confusion ruling R1 exists to
    /// prevent.
    ///
    /// RELIES ON RULING R3a, WHICH IS ENFORCED AT CONFIGURATION TIME
    /// -----------------------------------------------------------
    /// A single pass is only CORRECT because no rule's operand may itself be a rule target. If an
    /// operand could be hidden, it would be skipped by the loop, so its post-merge value would diverge
    /// from the value actually committed, and a dependent field's visibility would be decided against a
    /// record state that never existed and never will. Acyclicity is NOT sufficient to prevent that --
    /// a two-edge chain on a perfectly acyclic rule graph reproduces it. The worked counterexample is
    /// R3a in reports/SCRIPE_CustomFields_Wave5_Row5.3_VisibilityRules_Pre_Plan_Analysis.md.
    ///
    /// THE PRE-SAVE HALF COMES FROM CustomFieldValue, NOT EntityFieldValue
    /// -----------------------------------------------------------------
    /// `existingByFieldId` is the same source this handler treats as pre-save truth everywhere else.
    /// The READ path switches to EntityFieldValue behind the cutover flag while this handler never
    /// does, so sourcing the pre-pass from the read shape could evaluate against state this save is
    /// not about to write.
    /// </summary>
    private async Task<IReadOnlySet<string>> ResolveRuleHiddenKeysAsync(
        IReadOnlyList<CustomField> definitions,
        IReadOnlyDictionary<Guid, CustomFields.Domain.Entities.FieldVersion> versionsByDefinitionId,
        IReadOnlyDictionary<Guid, CustomFieldValue> existingByFieldId,
        SaveEntityCustomFieldValuesCommand request,
        CancellationToken ct)
    {
        // The version map this handler already built is passed straight through, so the shared loader
        // costs no second query here. Returns empty when no definition has a Published FieldVersion
        // twin, which is a provable "no rules can exist" rather than a fail-open -- ruling R2a refuses
        // rule creation for a twin-less field.
        var inputs = await _visibilityRules.LoadAsync(definitions, versionsByDefinitionId, ct);
        if (inputs.Count == 0)
        {
            return FieldVisibilityResult.NothingHidden.HiddenFieldKeys;
        }

        // OrdinalIgnoreCase, pinned by ruling R16. Three different key comparisons coexist in this
        // module -- the definition lookup above is Ordinal, Tier 1's restriction sets are
        // OrdinalIgnoreCase, and the database uniqueness check is provider-collation-dependent. The
        // evaluator requires this one so that a field's restriction status and its use as a rule
        // operand resolve identically.
        var postMergeValues = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in definitions)
        {
            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                // A corrupt persisted ValueType. Left ABSENT rather than defaulted, so it never
                // satisfies an equality or ordering comparison. The main loop reports it as a clean
                // validation error for the specific field; this pre-pass must not turn it into a
                // wrong visibility answer first.
                continue;
            }

            if (request.Values.TryGetValue(definition.Key, out var raw))
            {
                var (extracted, wasExtractable) = handler.Parse(raw);
                // An unparseable submitted shape is left absent for the same reason: the main loop
                // rejects it properly a few lines later, and guessing here could only produce a
                // visibility decision the request never asked for.
                postMergeValues[definition.Key] = wasExtractable ? extracted : null;
            }
            else if (existingByFieldId.TryGetValue(definition.Id, out var storedRow))
            {
                postMergeValues[definition.Key] = handler.Project(storedRow.ToReader());
            }
            else
            {
                postMergeValues[definition.Key] = null;
            }
        }

        var result = _visibility.Evaluate(inputs, postMergeValues);

        // Logged as its own category, distinct from the restricted-field skip (ruling R14): a
        // restricted skip means "this caller may not see this field", a hidden skip means "this field
        // does not apply to this record right now". Collapsing them would make the one question an
        // operator actually asks -- why was my value not saved -- unanswerable from logs. The
        // diagnostics carry field keys and rule ids only, never a record value.
        foreach (var diagnostic in result.Diagnostics)
        {
            _logger.LogDebug(
                "Visibility rules: custom field {FieldKey} on {EntityTypeKey} is hidden for this "
                    + "record by rule {RuleId} -- {Reason}",
                diagnostic.FieldKey,
                request.EntityTypeKey,
                diagnostic.RuleId,
                diagnostic.Reason);
        }

        return result.HiddenFieldKeys;
    }

}
