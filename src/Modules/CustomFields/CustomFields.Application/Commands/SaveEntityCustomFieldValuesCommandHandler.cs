using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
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
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ILogger<SaveEntityCustomFieldValuesCommandHandler> _logger;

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
        IValueTypeHandlerRegistry registry,
        ILogger<SaveEntityCustomFieldValuesCommandHandler> logger)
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
        _registry = registry;
        _logger = logger;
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

        foreach (var definition in definitions)
        {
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
            }

            handler.Write(
                validatedScalar,
                v => row.ValueText = v,
                v => row.ValueNumber = v,
                v => row.ValueBoolean = v,
                v => row.ValueDate = v);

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
                handler.Write(
                    validatedScalar,
                    v => efv.ValueText = v,
                    v => efv.ValueNumber = v,
                    v => efv.ValueBoolean = v,
                    v => efv.ValueDate = v);
                efv.ValueOptionId = null;

                // Select's ValueOptionId resolution is intentionally NOT part of
                // IValueTypeHandler.Write: Write only knows the 4 shared scalar
                // columns, not EntityFieldValue's Select-specific ValueOptionId
                // column, which no other CustomFieldValueType has. Preserved here,
                // handler-external and unchanged from the pre-port version (Task 6's
                // own scoping decision; Task 7 brief Step 5).
                //
                // Wave 2 Step 2.1 Task 10 (D34, fix round): this was the last live
                // hardcoded `== CustomFieldValueType.Select` gate in the module -- the
                // ORIGINAL that BackfillEntityFieldValuesCommandHandler's own equivalent
                // gate was hand-mirrored from ("same tie-break SaveEntityCustomFieldValuesCommandHandler's
                // own dual-write uses for this exact lookup"). Now routed through the
                // same registry-driven SelectOptionsOwnership.OwnsOptions check as every
                // other Options-ownership gate in the module.
                if (_registry.OwnsOptions(definition.ValueType)
                    && row.ValueText is not null
                    && optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
                {
                    // Duplicate LabelEn across two options of the same version is
                    // legal (positional keys, not label-derived) -- ordering by
                    // SortOrder before FirstOrDefault makes the match deterministic
                    // (lowest SortOrder / display order wins) instead of depending on
                    // GetByVersionIdsAsync's unspecified row order. Status filter is
                    // required, not incidental: UpdateCustomFieldCommandHandler and
                    // RepairFieldDefinitionTwinsCommandHandler both leave superseded
                    // FieldOption rows in place as Deactivated rather than deleting
                    // them, so an unfiltered label match could resolve to a
                    // Deactivated twin of the same label.
                    efv.ValueOptionId = candidateOptions
                        .Where(o => o.Status == FieldOptionStatus.Active)
                        .OrderBy(o => o.SortOrder)
                        .FirstOrDefault(o => string.Equals(o.LabelEn, row.ValueText, StringComparison.Ordinal))
                        ?.Id;
                }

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
}
