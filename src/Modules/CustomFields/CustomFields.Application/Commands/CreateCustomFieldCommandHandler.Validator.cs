using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.Services;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

/// <summary>
/// Context containing resolved and validated parameters for custom field creation.
/// </summary>
/// <param name="ResolvedTenantId">The resolved tenant identifier, or null for platform fields.</param>
/// <param name="IsGloballyAvailable">Whether the field is globally available across all tenants.</param>
/// <param name="ResolvedOptionSetVersionId">The resolved option set version identifier if bound.</param>
/// <param name="OptionSetItems">The materialized option set items if bound.</param>
/// <param name="ReferenceTargetEntityTypeKey">The validated target entity type key for reference fields.</param>
/// <param name="ResolvedFieldGroupId">The resolved field group identifier if assigned.</param>
/// <summary>
/// Represents the CreateCustomFieldValidatedContext type.
/// </summary>
public sealed record CreateCustomFieldValidatedContext(
    Guid? ResolvedTenantId,
    bool IsGloballyAvailable,
    Guid? ResolvedOptionSetVersionId,
    List<OptionSetItem>? OptionSetItems,
    string? ReferenceTargetEntityTypeKey,
    Guid? ResolvedFieldGroupId
);

/// <summary>
/// Encapsulates pre-validation, scope resolution, quota verification,
/// option set binding, uniqueness checks, and Tier 1 field-level restrictions
/// for <see cref="CreateCustomFieldCommandHandler"/>.
/// </summary>
public sealed class CreateCustomFieldValidator
{
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ICustomFieldScopePolicy _scopePolicy;
    private readonly IFeatureChecker _featureChecker;
    private readonly ICustomFieldRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IOptionSetRepository? _sets;
    private readonly IOptionSetVersionRepository? _setVersions;
    private readonly IOptionSetItemRepository? _items;
    private readonly IFieldGroupRepository _fieldGroups;
    private readonly IFieldRestrictionQuery _fieldRestrictions;
    private readonly ILocalizer _l;
    private readonly ITenantEncryptionKeyRepository? _tenantKeys;
    private readonly IKeyManagementProvider? _platformKeyProvider;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateCustomFieldValidator"/> class.
    /// </summary>
    public CreateCustomFieldValidator(
        IEntityTypeRegistry entityTypes,
        IValueTypeHandlerRegistry registry,
        ICustomFieldScopePolicy scopePolicy,
        IFeatureChecker featureChecker,
        ICustomFieldRepository repository,
        IIdEncryptionService idEncryption,
        IOptionSetRepository? sets,
        IOptionSetVersionRepository? setVersions,
        IOptionSetItemRepository? items,
        IFieldGroupRepository fieldGroups,
        IFieldRestrictionQuery fieldRestrictions,
        ILocalizer localizer,
        ITenantEncryptionKeyRepository? tenantKeys = null,
        IKeyManagementProvider? platformKeyProvider = null
    )
    {
        _entityTypes = entityTypes;
        _registry = registry;
        _scopePolicy = scopePolicy;
        _featureChecker = featureChecker;
        _repository = repository;
        _idEncryption = idEncryption;
        _sets = sets;
        _setVersions = setVersions;
        _items = items;
        _fieldGroups = fieldGroups;
        _fieldRestrictions = fieldRestrictions;
        _l = localizer;
        _tenantKeys = tenantKeys;
        _platformKeyProvider = platformKeyProvider;
    }

    /// <summary>
    /// Validates the custom field creation command request, resolving scope, quotas, and bindings.
    /// </summary>
    /// <param name="request">The creation command to validate.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A successful result containing <see cref="CreateCustomFieldValidatedContext"/>, or a validation error.</returns>
    public async Task<Result<CreateCustomFieldValidatedContext>> ValidateAsync(
        CreateCustomFieldCommand request,
        CancellationToken ct
    )
    {
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]
            );
        }

        if (!_registry.TryGet(request.ValueType, out var handler) || handler is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unsupportedValueType", new { valueType = request.ValueType }]
            );
        }

        var scope = _scopePolicy.ResolveCreateScope(request.Scope, request.IsGlobal);
        if (scope.IsFailure)
        {
            return scope.Error;
        }

        var resolvedTenantId = scope.Value.TenantId;
        var isGloballyAvailable = scope.Value.IsGloballyAvailable;

        if (resolvedTenantId is { } tenantId)
        {
            var maxFields = await _featureChecker.GetLimitAsync(
                tenantId,
                "CustomFields.Fields.MaxPerTenant",
                ct
            );
            if (maxFields >= 0)
            {
                var currentCount = await _repository.CountAsync(
                    x => x.TenantId == tenantId && !x.IsDeleted,
                    ct
                );
                if (currentCount >= maxFields)
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        $"Maximum custom fields limit reached ({maxFields})."
                    );
                }
            }
        }

        Guid? resolvedOptionSetVersionId = null;
        List<OptionSetItem>? optionSetItems = null;

        if (!string.IsNullOrWhiteSpace(request.OptionSetVersionId))
        {
            if (!_registry.OwnsOptions(request.ValueType))
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.optionSetNotAllowedForType"]
                );
            }

            if (_setVersions is null || _sets is null || _items is null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Option set repositories not available."
                );
            }

            var decryptedVersionId = _idEncryption.TryDecrypt(request.OptionSetVersionId);
            if (decryptedVersionId is null || decryptedVersionId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l[
                        "entity.invalidId",
                        new { entity = _l.Entity(OptionSets.OptionSetRefusals.VersionEntity) }
                    ]
                );
            }

            var optionSetVersion = await _setVersions.GetByIdAsync(decryptedVersionId.Value, ct);
            if (
                optionSetVersion is null
                || optionSetVersion.IsDeleted
                || optionSetVersion.Status != FieldVersionStatus.Published
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSets.OptionSetRefusals.VersionEntity)
                );
            }

            var optionSet = await _sets.GetByIdAsync(optionSetVersion.OptionSetId, ct);
            if (optionSet is null || optionSet.IsDeleted)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSets.OptionSetRefusals.SetEntity)
                );
            }

            if (resolvedTenantId is null && optionSet.TenantId is not null)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["customFields.platformFieldCannotBindTenantOptionSet"]
                );
            }

            if (
                resolvedTenantId is not null
                && optionSet.TenantId is not null
                && optionSet.TenantId != resolvedTenantId
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l.NotFound(OptionSets.OptionSetRefusals.SetEntity)
                );
            }

            resolvedOptionSetVersionId = optionSetVersion.Id;
            var fetchedItems = await _items.GetByVersionIdAsync(
                resolvedOptionSetVersionId.Value,
                ct
            );
            if (fetchedItems.Count == 0)
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    _l["customFields.optionSets.itemsRequired"]
                );
            }
            optionSetItems = fetchedItems.ToList();
        }

        if (resolvedOptionSetVersionId is null)
        {
            var optionsError = _registry.ValidateOptionsOwnership(
                request.ValueType,
                request.Options,
                _l
            );
            if (optionsError is not null)
            {
                return optionsError;
            }
        }

        var validatorError = ValidatorKindOwnership.ValidateValidator(
            request.ValueType,
            request.ValidatorKind,
            request.ValidatorParam,
            _l
        );
        if (validatorError is not null)
        {
            return validatorError;
        }

        var referenceTarget = _registry.NormalizeTargetEntityType(
            request.ValueType,
            request.ReferenceTargetEntityTypeKey,
            _l
        );
        if (referenceTarget.IsFailure)
        {
            return referenceTarget.Error;
        }

        if (
            isGloballyAvailable
            && await _repository.TenantKeyExistsAsync(request.EntityTypeKey, request.Key, ct)
        )
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }
        if (await _repository.KeyExistsAsync(request.EntityTypeKey, request.Key, null, ct))
        {
            return Error.Conflict(ErrorCodes.AlreadyExists, _l.AlreadyExists("customField"));
        }

        if (request.IsRequired)
        {
            var resource = _entityTypes.Get(request.EntityTypeKey)?.PermissionResource;
            if (resource is not null)
            {
                var restrictedElsewhere = await _fieldRestrictions.GetFieldsRestrictedByAnyoneAsync(
                    resource,
                    ct
                );
                if (restrictedElsewhere.Contains(request.Key))
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["customFields.requiredFieldIsRestricted", new { key = request.Key }]
                    );
                }
            }
        }

        if (request.Sensitivity >= FieldSensitivity.Confidential)
        {
            if (resolvedTenantId is { } secTenantId)
            {
                if (_tenantKeys is not null)
                {
                    var tenantKey = await _tenantKeys.GetByTenantIdAsync(secTenantId, ct);
                    if (tenantKey is null || tenantKey.Status != EncryptionKeyStatus.Active)
                    {
                        return Error.Validation(
                            "CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED",
                            _l[
                                "customFields.encryptionKeyRequired",
                                "Tenant encryption key must be initialized and active before creating confidential or secret custom fields."
                            ]
                        );
                    }
                }
            }
            else if (_platformKeyProvider is not null && _platformKeyProvider.GetActiveKeyId() == 0)
            {
                return Error.Validation(
                    "PLATFORM_ENCRYPTION_KEY_REQUIRED",
                    _l[
                        "customFields.platformKeyRequired",
                        "Platform encryption key must be active before creating global confidential or secret custom fields."
                    ]
                );
            }
        }

        Guid? resolvedFieldGroupId = null;
        if (!string.IsNullOrEmpty(request.FieldGroupId))
        {
            var decryptedGroupId = _idEncryption.TryDecrypt(request.FieldGroupId);
            if (decryptedGroupId is null || decryptedGroupId == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("fieldGroup") }]
                );
            }

            var group = await _fieldGroups.GetByIdAsync(decryptedGroupId.Value, ct);
            if (group is null || group.IsDeleted)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.TenantId.HasValue && group.TenantId != resolvedTenantId)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("fieldGroup"));
            }

            if (group.EntityTypeKey != request.EntityTypeKey)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.groups.entityTypeMismatch"]
                );
            }

            resolvedFieldGroupId = group.Id;
        }

        return new CreateCustomFieldValidatedContext(
            resolvedTenantId,
            isGloballyAvailable,
            resolvedOptionSetVersionId,
            optionSetItems,
            referenceTarget.Value,
            resolvedFieldGroupId
        );
    }
}
