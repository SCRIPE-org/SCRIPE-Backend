using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using AstraFlow.Mediator;
using Microsoft.EntityFrameworkCore;

namespace CustomFields.Application.Commands;

using Entity = CustomFields.Domain.Entities.CustomField;
using GroupEntity = CustomFields.Domain.Entities.FieldGroup;

/// <summary>
/// Handler for <see cref="ImportSchemaBundleCommand"/> -- see that command's own doc comment for
/// the collision policy, transaction shape, and permission gate this implements.
///
/// TWO VALIDATION TIERS, DELIBERATELY DIFFERENT FAILURE SHAPES
/// -------------------------------------------------------------
/// 1. SHAPE (<see cref="ValidateShape"/>). Runs first, over the WHOLE bundle, before touching the
///    database. A hand-edited or truncated JSON file is a real input source for this endpoint,
///    unlike almost every other command in this module -- so a missing required field, an
///    out-of-range enum value (the exact JsonStringEnumConverter integer-cast gap
///    <see cref="CreateCustomFieldCommandHandler"/> already documents for the single-create path),
///    or two groups in the same file claiming the same natural key is refused CLEANLY with one
///    Validation error and creates nothing at all. Never a 500.
/// 2. PER-GROUP BUSINESS RULES (<see cref="ValidateAndPrepareFieldsAsync"/>). A well-shaped bundle
///    can still name an unregistered entity type, request Global without Super Admin authority, or
///    describe a field whose key already exists. These are ordinary, anticipated outcomes for ONE
///    group -- reported as Failed for that group only, never aborting any other group in the same
///    call. All-or-nothing PER GROUP: if any one of a group's fields fails, nothing in that group
///    (group or fields) is created, but every other group proceeds normally.
///
/// WHAT THIS DELIBERATELY DOES NOT ENFORCE
/// ----------------------------------------
/// The per-tenant field quota (<c>CustomFields.Fields.MaxPerTenant</c>) and the "a required field
/// must not be restricted for everyone" guard (<see cref="CreateCustomFieldCommandHandler"/>'s own
/// ruling R6 check) are both real rules on the single-create path, and both are out of scope here
/// by deliberate, disclosed omission -- neither is a security boundary (see this module's own P0
/// catalogue), and folding either in belongs in a follow-up rather than this wave.
/// </summary>
public sealed class ImportSchemaBundleCommandHandler
    : IRequestHandler<ImportSchemaBundleCommand, Result<ImportSchemaBundleResult>>
{
    /// <summary>Same order of magnitude as <c>ExportSchemaQueryHandler.MaxDefinitions</c>, and for
    /// the same reason: a bound on how much one call can be asked to process.</summary>
    private const int MaxItems = 10_000;

    private readonly IFieldGroupRepository _groups;
    private readonly ICustomFieldRepository _fields;
    private readonly IFieldDefinitionRepository _fieldDefinitions;
    private readonly IFieldVersionRepository _fieldVersions;
    private readonly IFieldOptionRepository _fieldOptions;
    private readonly IFieldDefinitionBundleBuilder _bundleBuilder;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public ImportSchemaBundleCommandHandler(
        IFieldGroupRepository groups,
        ICustomFieldRepository fields,
        IFieldDefinitionRepository fieldDefinitions,
        IFieldVersionRepository fieldVersions,
        IFieldOptionRepository fieldOptions,
        IFieldDefinitionBundleBuilder bundleBuilder,
        IValueTypeHandlerRegistry registry,
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        ICustomFieldsUnitOfWork unitOfWork,
        ILocalizer localizer)
    {
        _groups = groups;
        _fields = fields;
        _fieldDefinitions = fieldDefinitions;
        _fieldVersions = fieldVersions;
        _fieldOptions = fieldOptions;
        _bundleBuilder = bundleBuilder;
        _registry = registry;
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result<ImportSchemaBundleResult>> Handle(
        ImportSchemaBundleCommand request, CancellationToken ct)
    {
        var shapeError = ValidateShape(request.Bundle);
        if (shapeError is not null)
        {
            return shapeError;
        }

        var isPlatformAuthoringContext = !_currentUser.TenantId.HasValue;
        var bundle = request.Bundle;
        var outcomes = new List<ImportedGroupResult>(bundle.Groups.Count);

        // Keys staged for creation earlier IN THIS SAME CALL -- checked alongside the database, so
        // two groups in one bundle that (incorrectly) describe the same field key fail that SECOND
        // group cleanly instead of surfacing as a unique-constraint exception at save time.
        var stagedFieldKeys = new HashSet<(string EntityTypeKey, string Key)>();

        foreach (var group in bundle.Groups)
        {
            // The registry keys its lookup case-insensitively (EntityTypeRegistry's own backing
            // dictionary), but every OTHER write path into this table (CreateFieldGroupCommandHandler
            // included) persists and compares using the registry's own canonical casing, never the
            // caller-supplied casing. A hand-edited bundle naming "Party.Person" against a registry
            // entry of "party.person" would otherwise collision-check and persist under a casing no
            // other path ever produces, silently forking one entity type into two on-disk spellings.
            // Resolved once per group, BEFORE the collision check below, so that check itself already
            // agrees with every row CreateFieldGroupCommandHandler ever wrote. Falls back to the raw
            // value when unregistered -- the very next check fails that case anyway, so the fallback
            // never reaches a write.
            var canonicalEntityTypeKey = _entityTypes.Get(group.EntityTypeKey)?.Key ?? group.EntityTypeKey;

            // THE DECIDED COLLISION POLICY. Checked FIRST, and via the exact same repository method
            // CreateFieldGroupCommandHandler uses -- StableKeyExistsAsync deliberately still counts
            // a soft-deleted row, because the key does not free up until the cleanup job purges it.
            if (await _groups.StableKeyExistsAsync(canonicalEntityTypeKey, group.StableKey, null, ct))
            {
                // Echoes the bundle's OWN casing here (see ImportedGroupResult's doc comment) --
                // canonicalization is a persistence/comparison concern, not something the caller
                // should see reflected back at them for a key they didn't ask to have rewritten.
                outcomes.Add(new ImportedGroupResult(
                    group.EntityTypeKey,
                    group.StableKey,
                    ImportedGroupOutcome.Skipped,
                    _l["customFields.groups.stableKeyExists", new { key = group.StableKey }],
                    0));
                continue;
            }

            if (!_entityTypes.IsRegistered(group.EntityTypeKey))
            {
                outcomes.Add(Fail(group, _l["customFields.unknownEntityType", new { key = group.EntityTypeKey }]));
                continue;
            }

            // Same re-check CreateFieldGroupCommandHandler makes: IsGlobal is bundle-supplied, never
            // trusted on its own.
            if (group.IsGlobal
                && (!isPlatformAuthoringContext || !_currentUser.IsSuperAdmin))
            {
                outcomes.Add(Fail(group, _l["customFields.groups.globalRequiresSuperAdmin"]));
                continue;
            }

            var groupTenantId = isPlatformAuthoringContext ? null : _currentUser.TenantId;

            var groupDefinitions = bundle.Definitions
                .Where(d => d.EntityTypeKey == group.EntityTypeKey && d.GroupStableKey == group.StableKey)
                .ToList();

            var (failReason, prepared) = await ValidateAndPrepareFieldsAsync(
                group, canonicalEntityTypeKey, groupTenantId, isPlatformAuthoringContext,
                groupDefinitions, stagedFieldKeys, ct);
            if (failReason is not null)
            {
                outcomes.Add(Fail(group, failReason));
                continue;
            }

            var groupEntity = new GroupEntity
            {
                Id = Guid.NewGuid(),
                TenantId = groupTenantId,
                EntityTypeKey = canonicalEntityTypeKey,
                StableKey = group.StableKey,
                LabelEn = group.LabelEn,
                LabelAr = group.LabelAr,
                SortOrder = group.SortOrder,
                ConcurrencyStamp = Guid.NewGuid(),
            };
            await _groups.AddAsync(groupEntity, ct);

            foreach (var field in prepared)
            {
                await CreateFieldAsync(field, groupEntity.Id, ct);
                stagedFieldKeys.Add((field.CanonicalEntityTypeKey, field.Source.Key));
            }

            outcomes.Add(new ImportedGroupResult(
                group.EntityTypeKey, group.StableKey, ImportedGroupOutcome.Created, null, prepared.Count));
        }

        try
        {
            // ONE SaveChangesAsync for the whole call -- every group decided Created above, and
            // every field under it, commits together or (on an unexpected failure below) not at
            // all. A Skip or a per-group Fail never reaches this point as a partial write; nothing
            // was ever staged for either outcome.
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException dbEx)
            when (dbEx.InnerException?.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true
               || dbEx.InnerException?.Message.Contains("unique constraint", StringComparison.OrdinalIgnoreCase) == true)
        {
            // TOCTOU: the pre-checks above (StableKeyExistsAsync, KeyExistsAsync) can both pass and
            // then race against a concurrent writer at save time, same as
            // CreateCustomFieldCommandHandler's own catch of this exact shape. This is the "unexpected
            // exception" the command's own doc comment carves out -- it voids the WHOLE call, because
            // by the time it fires every group in `outcomes` believed it had already succeeded.
            return Error.Conflict(ErrorCodes.AlreadyExists, _l["customFields.import.saveConflict"]);
        }

        return Result<ImportSchemaBundleResult>.Success(new ImportSchemaBundleResult(outcomes));
    }

    /// <summary>
    /// Validates every field a group would create, all-or-nothing: the FIRST invalid definition
    /// stops the walk and fails the whole group, so a group never ends up with some of its fields
    /// created and others silently dropped.
    /// </summary>
    private async Task<(string? FailReason, List<PreparedField> Prepared)> ValidateAndPrepareFieldsAsync(
        SchemaGroup group,
        string canonicalEntityTypeKey,
        Guid? groupTenantId,
        bool isPlatformAuthoringContext,
        IReadOnlyList<SchemaDefinition> definitions,
        HashSet<(string EntityTypeKey, string Key)> stagedFieldKeys,
        CancellationToken ct)
    {
        var prepared = new List<PreparedField>(definitions.Count);

        foreach (var def in definitions)
        {
            // Should never differ for a bundle this module exported, but a hand-edited file could
            // say otherwise -- same defensive posture ValidateShape takes for the rest of the file.
            if (def.EntityTypeKey != group.EntityTypeKey)
            {
                return (_l["customFields.groups.entityTypeMismatch"], []);
            }

            // Same re-check CreateCustomFieldCommandHandler makes for a single create.
            if (def.IsGlobal
                && (!isPlatformAuthoringContext || !_currentUser.IsSuperAdmin))
            {
                return (_l["customFields.globalRequiresSuperAdmin"], []);
            }

            var fieldTenantId = isPlatformAuthoringContext ? null : _currentUser.TenantId;
            var isGloballyAvailable = isPlatformAuthoringContext && def.IsGlobal;

            // Mirrors CreateCustomFieldCommandHandler's own field-into-group assignment guard: a
            // tenant-owned group may only hold that SAME tenant's fields (plus global ones, which
            // groupTenantId being null already permits by never entering this branch at all).
            if (groupTenantId.HasValue && groupTenantId != fieldTenantId)
            {
                return (_l["customFields.import.groupTenantMismatch", new { key = def.Key }], []);
            }

            if (!_registry.TryGet(def.ValueType, out var handler) || handler is null)
            {
                return (_l["customFields.unsupportedValueType", new { valueType = def.ValueType }], []);
            }

            var optionsError = _registry.ValidateOptionsOwnership(def.ValueType, def.Options, _l);
            if (optionsError is not null)
            {
                return (optionsError.Message, []);
            }

            var validatorError = ValidatorKindOwnership.ValidateValidator(
                def.ValueType, def.ValidatorKind, def.ValidatorParam, _l);
            if (validatorError is not null)
            {
                return (validatorError.Message, []);
            }

            var referenceTarget = _registry.NormalizeTargetEntityType(
                def.ValueType, def.ReferenceTargetEntityTypeKey, _l);
            if (referenceTarget.IsFailure)
            {
                return (referenceTarget.Error.Message, []);
            }

            // Checked against the database AND against everything already staged earlier in this
            // same call -- see the field's own doc comment on stagedFieldKeys. Keyed on the group's
            // CANONICAL entity type, not def.EntityTypeKey's raw bundle casing -- the mismatch check
            // above already proved the two are equal as strings, but only the canonical form is what
            // KeyExistsAsync's own rows (written by every other path) actually contain.
            if (isGloballyAvailable
                && await _fields.TenantKeyExistsAsync(canonicalEntityTypeKey, def.Key, ct))
            {
                return (_l["customFields.import.fieldKeyExists", new { key = def.Key }], []);
            }
            if (stagedFieldKeys.Contains((canonicalEntityTypeKey, def.Key))
                || await _fields.KeyExistsAsync(canonicalEntityTypeKey, def.Key, null, ct))
            {
                return (_l["customFields.import.fieldKeyExists", new { key = def.Key }], []);
            }

            prepared.Add(new PreparedField(def, canonicalEntityTypeKey, referenceTarget.Value, fieldTenantId, isGloballyAvailable));
        }

        return (null, prepared);
    }

    /// <summary>
    /// Mints the CustomField + FieldDefinition/FieldVersion/FieldOption twin set for one prepared
    /// field, using the SAME <see cref="IFieldDefinitionBundleBuilder"/> the single-create path
    /// uses -- so an imported field is byte-for-byte the same shape as one created by hand through
    /// <see cref="CreateCustomFieldCommandHandler"/>, not a hand-rolled second construction path.
    /// </summary>
    private async Task CreateFieldAsync(PreparedField field, Guid fieldGroupId, CancellationToken ct)
    {
        var def = field.Source;

        var entity = new Entity
        {
            Id = Guid.NewGuid(),
            TenantId = field.FieldTenantId,
            IsGloballyAvailable = field.IsGloballyAvailable,
            EntityTypeKey = field.CanonicalEntityTypeKey,
            Key = def.Key,
            LabelEn = def.LabelEn,
            LabelAr = def.LabelAr,
            PlaceholderEn = def.PlaceholderEn,
            PlaceholderAr = def.PlaceholderAr,
            ValueType = def.ValueType,
            IsRequired = def.IsRequired,
            Options = _registry.OwnsOptions(def.ValueType) ? def.Options : null,
            OptionsAr = _registry.OwnsOptions(def.ValueType) ? def.OptionsAr : null,
            ValidatorKind = def.ValidatorKind,
            ValidatorParam = string.IsNullOrWhiteSpace(def.ValidatorParam) ? null : def.ValidatorParam,
            ReferenceTargetEntityTypeKey = field.NormalizedReferenceTarget,
            SortOrder = def.SortOrder,
            // The bundle's own values, not hardcoded -- "create ... exactly as the bundle
            // describes" extends to a field that was inactive or non-exportable in the source.
            IsActive = def.IsActive,
            Sensitivity = def.Sensitivity,
            IsExportable = def.IsExportable,
            // Must be read BEFORE _bundleBuilder.Build below: HandleAuditableEntities only stamps
            // CreatedAt for EntityState.Added entities inside SaveChangesAsync, which runs after
            // Build() would otherwise have already captured the CLR default -- same reasoning
            // CreateCustomFieldCommandHandler's own construction documents.
            CreatedAt = DateTime.UtcNow,
        };

        await _fields.AddAsync(entity, ct);

        var fieldBundle = _bundleBuilder.Build(entity);
        fieldBundle.Definition.FieldGroupId = fieldGroupId;
        await _fieldDefinitions.AddAsync(fieldBundle.Definition, ct);
        await _fieldVersions.AddAsync(fieldBundle.Version, ct);
        foreach (var option in fieldBundle.Options)
        {
            await _fieldOptions.AddAsync(option, ct);
        }
    }

    private static ImportedGroupResult Fail(SchemaGroup group, string reason) =>
        new(group.EntityTypeKey, group.StableKey, ImportedGroupOutcome.Failed, reason, 0);

    /// <summary>
    /// Whole-bundle shape validation -- see this class's own doc comment for why this tier exists
    /// and how it differs from the per-group tier. Mirrors the grammar
    /// <c>CreateCustomFieldRequest</c>/<c>CreateFieldGroupRequest</c> already enforce via data
    /// annotations, applied here in code because <see cref="SchemaBundle"/> carries none of its
    /// own -- it is a response DTO on the export side, reused verbatim as the request shape here.
    /// </summary>
    private Error? ValidateShape(SchemaBundle? bundle)
    {
        if (bundle is null)
        {
            return Error.Validation(ErrorCodes.Required, _l["customFields.import.bundleRequired"]);
        }

        if (bundle.FormatVersion != SchemaBundle.CurrentFormatVersion)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.import.unsupportedFormatVersion", new { version = bundle.FormatVersion }]);
        }

        if (bundle.Groups is null || bundle.Definitions is null)
        {
            return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.import.malformedBundle"]);
        }

        if (bundle.Groups.Count + bundle.Definitions.Count > MaxItems)
        {
            return Error.Validation(
                ErrorCodes.Range, _l["customFields.import.tooManyRows", new { max = MaxItems }]);
        }

        var seenGroupKeys = new HashSet<(string EntityTypeKey, string StableKey)>();
        foreach (var group in bundle.Groups)
        {
            if (string.IsNullOrWhiteSpace(group.EntityTypeKey) || group.EntityTypeKey.Length > 100)
            {
                return Error.Validation(
                    ErrorCodes.Required, _l["customFields.import.groupEntityTypeKeyRequired"]);
            }

            if (!IsValidKey(group.StableKey) || group.StableKey.Length > StableKeySlugifier.MaxLength)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.import.invalidStableKey", new { key = group.StableKey }]);
            }

            if (string.IsNullOrWhiteSpace(group.LabelEn) || group.LabelEn.Length > 200)
            {
                return Error.Validation(ErrorCodes.Required, _l["customFields.import.groupLabelRequired"]);
            }

            if (group.LabelAr is { Length: > 200 })
            {
                return Error.Validation(ErrorCodes.MaxLength, _l["customFields.import.labelArTooLong"]);
            }

            // A duplicate natural key WITHIN one bundle can never come from this module's own
            // export (StableKey is unique per entity type by construction), so it can only mean a
            // hand-edited or corrupted file -- shape-invalid, not a per-group business outcome.
            if (!seenGroupKeys.Add((group.EntityTypeKey, group.StableKey)))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.import.duplicateGroupKey", new { key = group.StableKey }]);
            }
        }

        foreach (var def in bundle.Definitions)
        {
            if (string.IsNullOrWhiteSpace(def.EntityTypeKey) || def.EntityTypeKey.Length > 100)
            {
                return Error.Validation(
                    ErrorCodes.Required, _l["customFields.import.definitionEntityTypeKeyRequired"]);
            }

            if (!IsValidKey(def.Key) || def.Key.Length > 100)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat, _l["customFields.import.invalidKey", new { key = def.Key }]);
            }

            if (string.IsNullOrWhiteSpace(def.LabelEn) || def.LabelEn.Length > 200)
            {
                return Error.Validation(ErrorCodes.Required, _l["customFields.import.definitionLabelRequired"]);
            }

            // JsonStringEnumConverter is registered with AllowIntegerValues defaulting to true
            // (CreateCustomFieldCommandHandler's own D1 finding), so an out-of-range integer like
            // {"valueType": 999} deserializes onto this enum untouched and must be rejected
            // explicitly here rather than left to fail open later.
            if (!Enum.IsDefined(def.ValueType))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.unsupportedValueType", new { valueType = def.ValueType }]);
            }
        }

        return null;
    }

    /// <summary>Matches the <c>^[a-z][a-z0-9_]*$</c> grammar <c>CreateCustomFieldRequest.Key</c> and
    /// <c>CreateFieldGroupRequest.StableKey</c> both enforce via <c>[RegularExpression]</c>, applied
    /// in code here because a <see cref="SchemaBundle"/> reaches this handler with no data
    /// annotations of its own to trigger automatic model validation.</summary>
    private static bool IsValidKey(string? value) =>
        !string.IsNullOrEmpty(value)
        && char.IsAsciiLetterLower(value[0])
        && value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');

    /// <summary>One definition that passed every business-rule check for its group, carrying the
    /// values <see cref="CreateFieldAsync"/> needs that are not simply copied off
    /// <see cref="Source"/>: the group's canonical (registry-normalized) entity type key -- never
    /// <c>Source.EntityTypeKey</c>'s raw bundle casing -- the canonical (registry-normalized)
    /// reference target, and the resolved tenant id for THIS field (independent of its group's own
    /// tenant, same as CreateCustomFieldCommandHandler's per-request resolution).</summary>
    private sealed record PreparedField(
        SchemaDefinition Source, string CanonicalEntityTypeKey, string? NormalizedReferenceTarget, Guid? FieldTenantId, bool IsGloballyAvailable);
}
