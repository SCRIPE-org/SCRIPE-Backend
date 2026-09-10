using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// One definition that passed every business-rule check for its group, carrying the
/// values needed to mint the CustomField and twin definition.
/// </summary>
internal sealed record PreparedField(
    SchemaDefinition Source,
    string CanonicalEntityTypeKey,
    string? NormalizedReferenceTarget,
    Guid? FieldTenantId,
    bool IsGloballyAvailable);

/// <summary>
/// Encapsulates shape validation and field preparation for <see cref="ImportSchemaBundleCommandHandler"/>.
/// </summary>
internal sealed class ImportSchemaBundleValidator
{
    private const int MaxItems = 10_000;

    private readonly ICustomFieldRepository _fields;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public ImportSchemaBundleValidator(
        ICustomFieldRepository fields,
        IValueTypeHandlerRegistry registry,
        ICurrentUser currentUser,
        ILocalizer localizer)
    {
        _fields = fields;
        _registry = registry;
        _currentUser = currentUser;
        _l = localizer;
    }

    public Error? ValidateShape(SchemaBundle? bundle)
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

            if (!Enum.IsDefined(def.ValueType))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.unsupportedValueType", new { valueType = def.ValueType }]);
            }
        }

        return null;
    }

    public async Task<(string? FailReason, List<PreparedField> Prepared)> ValidateAndPrepareFieldsAsync(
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
            if (def.EntityTypeKey != group.EntityTypeKey)
            {
                return (_l["customFields.groups.entityTypeMismatch"], []);
            }

            if (def.IsGlobal
                && (!isPlatformAuthoringContext || !_currentUser.IsSuperAdmin))
            {
                return (_l["customFields.globalRequiresSuperAdmin"], []);
            }

            var fieldTenantId = isPlatformAuthoringContext ? null : _currentUser.TenantId;
            var isGloballyAvailable = isPlatformAuthoringContext && def.IsGlobal;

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

    public static bool IsValidKey(string? value) =>
        !string.IsNullOrEmpty(value)
        && char.IsAsciiLetterLower(value[0])
        && value.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_');
}
