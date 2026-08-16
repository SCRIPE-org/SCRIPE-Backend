using System.Globalization;
using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Helpers;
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
            var hasIncomingValue = request.Values.TryGetValue(definition.Key, out var raw);
            object? scalar = null;
            if (hasIncomingValue)
            {
                var (extracted, wasExtractable) = ExtractScalar(raw);
                if (!wasExtractable)
                {
                    // The body's JSON shape for this key can't be a scalar (e.g. an
                    // array or object), or a JSON number couldn't be represented as
                    // decimal (out of range) -- reject cleanly instead of letting
                    // ExtractScalar throw into the caller.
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
            if (definition.IsRequired && IsBlank(scalar))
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

            var validationError = AssignScalar(row, definition, scalar);
            if (validationError is not null)
            {
                return validationError;
            }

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

                efv.ValueText = null;
                efv.ValueNumber = null;
                efv.ValueBoolean = null;
                efv.ValueDate = null;
                efv.ValueOptionId = null;

                if (scalar is not null)
                {
                    switch (definition.ValueType)
                    {
                        case CustomFieldValueType.Text:
                            efv.ValueText = row.ValueText;
                            break;
                        case CustomFieldValueType.Number:
                            efv.ValueNumber = row.ValueNumber;
                            break;
                        case CustomFieldValueType.Boolean:
                            efv.ValueBoolean = row.ValueBoolean;
                            break;
                        case CustomFieldValueType.Date:
                            efv.ValueDate = row.ValueDate;
                            break;
                        case CustomFieldValueType.Select:
                            // D12: write BOTH ValueText (always) and
                            // ValueOptionId (when a FieldOption matches) --
                            // deliberately overrides EntityFieldValue's own
                            // "instead of ValueText" doc comment for the
                            // dual-write period. An unmatched label (the
                            // field's Options were edited after Step 1.2's
                            // backfill or this field's creation, D14) still
                            // keeps its value instead of silently losing it.
                            efv.ValueText = row.ValueText;
                            if (row.ValueText is not null
                                && optionsByVersionId.TryGetValue(version.Id, out var candidateOptions))
                            {
                                // Duplicate LabelEn across two options of the same version is
                                // legal (positional keys, not label-derived) -- ordering by
                                // SortOrder before FirstOrDefault makes the match deterministic
                                // (lowest SortOrder / display order wins) instead of depending on
                                // GetByVersionIdsAsync's unspecified row order.
                                efv.ValueOptionId = candidateOptions
                                    .OrderBy(o => o.SortOrder)
                                    .FirstOrDefault(o => string.Equals(o.LabelEn, row.ValueText, StringComparison.Ordinal))
                                    ?.Id;
                            }
                            break;
                    }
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

    /// <summary>
    /// Instance method (not static, unlike the brief) so it can reach `_l` -- same
    /// shape as CreateCustomFieldCommandHandler.ValidateOptions, this module's
    /// established convention for localizing per-field validation failures instead
    /// of raw C# string interpolation.
    /// </summary>
    private Error? AssignScalar(CustomFieldValue row, CustomField definition, object? scalar)
    {
        row.ValueText = null;
        row.ValueNumber = null;
        row.ValueBoolean = null;
        row.ValueDate = null;

        if (scalar is null)
        {
            return null;
        }

        switch (definition.ValueType)
        {
            case CustomFieldValueType.Text:
                row.ValueText = scalar.ToString();
                return null;

            case CustomFieldValueType.Select:
                // Trimmed before comparison: stored options are already trimmed by
                // CustomFieldOptionsParser.ParseOptions (TrimEntries), but the
                // submitted value wasn't, so " Medium" failed against a stored
                // "Medium" (design doc W0-4/GAP 2). Comparison stays ordinal
                // (case-sensitive) deliberately: options are literal display
                // strings the tenant controls, and two options differing only by
                // case ("Medium"/"medium") are a legitimate distinct pair --
                // silently folding case here would make them collide.
                var text = scalar.ToString()?.Trim();
                var allowed = CustomFieldOptionsParser.ParseOptions(definition.Options);
                if (!allowed.Contains(text, StringComparer.Ordinal))
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.selectInvalidOption", new { value = text, key = definition.Key }]);
                }
                row.ValueText = text;
                return null;

            case CustomFieldValueType.Number:
                if (!TryToDecimal(scalar, out var number))
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.numberExpected", new { key = definition.Key }]);
                }
                row.ValueNumber = number;
                return null;

            case CustomFieldValueType.Boolean:
                if (!TryToBoolean(scalar, out var boolean))
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.booleanExpected", new { key = definition.Key }]);
                }
                row.ValueBoolean = boolean;
                return null;

            case CustomFieldValueType.Date:
                if (!TryToDate(scalar, out var date))
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.dateExpected", new { key = definition.Key }]);
                }
                row.ValueDate = DateTime.SpecifyKind(date, DateTimeKind.Utc);
                return null;

            default:
                // Unreachable via any defined CustomFieldValueType member (every enum
                // value has an explicit case above) -- defensive-only guard against a
                // corrupt/out-of-range stored ValueType. Localized like every other
                // branch here (review finding: this was the one branch the original
                // six-key localization correction missed).
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.values.unsupportedType", new { key = definition.Key }]);
        }
    }

    /// <summary>
    /// Unwraps a raw CLR value or System.Text.Json.JsonElement to a plain scalar.
    /// Returns WasExtractable = false (never throws) when the JSON shape can't be a
    /// scalar (array/object/other) or a JSON number can't be represented as decimal
    /// (out of range) -- the caller turns that into a clean Error.Validation instead
    /// of an unhandled exception reaching the global exception handler.
    /// </summary>
    private static (object? Scalar, bool WasExtractable) ExtractScalar(object? raw)
    {
        if (raw is null)
        {
            return (null, true);
        }

        if (raw is JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Null:
                case JsonValueKind.Undefined:
                    return (null, true);
                case JsonValueKind.String:
                    return (element.GetString(), true);
                case JsonValueKind.Number:
                    // TryGetDecimal (not GetDecimal) so a JSON number outside
                    // decimal's range fails cleanly instead of throwing
                    // OverflowException/FormatException.
                    return element.TryGetDecimal(out var number) ? (number, true) : (null, false);
                case JsonValueKind.True:
                    return (true, true);
                case JsonValueKind.False:
                    return (false, true);
                default:
                    // Array/Object (or any other JsonValueKind) can't be a scalar
                    // custom-field value.
                    return (null, false);
            }
        }

        return (raw, true);
    }

    private static bool TryToDecimal(object scalar, out decimal value)
    {
        switch (scalar)
        {
            case decimal d: value = d; return true;
            case double db: value = (decimal)db; return true;
            case int i: value = i; return true;
            case string s when decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed):
                value = parsed; return true;
            default: value = default; return false;
        }
    }

    private static bool TryToBoolean(object scalar, out bool value)
    {
        switch (scalar)
        {
            case bool b: value = b; return true;
            case string s when bool.TryParse(s, out var parsed): value = parsed; return true;
            default: value = default; return false;
        }
    }

    private static bool TryToDate(object scalar, out DateTime value)
    {
        switch (scalar)
        {
            case DateTime dt: value = dt; return true;
            case string s when DateTime.TryParse(
                s, CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed):
                value = parsed; return true;
            default: value = default; return false;
        }
    }

    /// <summary>
    /// True for null and for a string that is empty or all-whitespace. A required
    /// Text/Select field submitted as "" or "   " is not a value -- without this,
    /// scalar is null alone let an empty string satisfy a required field (see
    /// design doc W0-4).
    /// </summary>
    private static bool IsBlank(object? scalar) =>
        scalar is null || (scalar is string s && string.IsNullOrWhiteSpace(s));
}
