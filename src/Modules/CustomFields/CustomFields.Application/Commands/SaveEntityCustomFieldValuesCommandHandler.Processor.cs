using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Commands;

/// <summary>
/// Represents the SaveEntityCustomFieldValuesCommandHandler type.
/// </summary>
public sealed partial class SaveEntityCustomFieldValuesCommandHandler
{
    /// <summary>
    /// Executes the per-definition processing loop: validates incoming or existing custom field values,
    /// evaluates visibility state, writes encrypted/unencrypted values, and synchronizes dual-write entities.
    /// </summary>
    private async Task<Result> ProcessDefinitionsAsync(
        SaveEntityCustomFieldValuesCommand request,
        EntityTypeItem entityType,
        Guid ownerId,
        IReadOnlyList<CustomField> definitions,
        IReadOnlySet<string> restrictedKeys,
        bool canViewSensitive,
        SaveCustomFieldValuesLoadedContext loadedContext,
        CancellationToken ct
    )
    {
        var versionsByDefinitionId = loadedContext.VersionsByDefinitionId;
        var optionsByVersionId = loadedContext.OptionsByVersionId;
        var existingByFieldId = loadedContext.ExistingByFieldId;
        var existingEntityFieldValueIds = loadedContext.ExistingEntityFieldValueIds;
        var existingChildOptionsByEfvId = loadedContext.ExistingChildOptionsByEfvId;
        var hiddenKeys = loadedContext.HiddenKeys;

        foreach (var definition in definitions)
        {
            if (restrictedKeys.Contains(definition.Key))
            {
                continue;
            }

            if (!canViewSensitive && definition.Sensitivity >= FieldSensitivity.Confidential)
            {
                continue;
            }

            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["customFields.values.unsupportedType", new { key = definition.Key }]
                );
            }

            var hasIncomingValue = request.Values.TryGetValue(definition.Key, out var raw);
            object? scalar = null;
            if (hasIncomingValue)
            {
                var (extracted, wasExtractable) = handler.Parse(raw);
                if (!wasExtractable)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["customFields.values.unsupportedType", new { key = definition.Key }]
                    );
                }
                scalar = extracted;
            }

            if (definition.IsRequired && handler.IsEmpty(scalar))
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    _l["customFields.values.required", new { key = definition.Key }]
                );
            }

            if (hiddenKeys.Contains(definition.Key))
            {
                if (hasIncomingValue)
                {
                    _logger.LogDebug(
                        "Visibility rules: ignored a submitted value for custom field {FieldKey} on "
                            + "{EntityTypeKey}; the field is hidden for this record's current state "
                            + "and its stored value is preserved unchanged.",
                        definition.Key,
                        request.EntityTypeKey
                    );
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
                TenantId = _currentUser.EffectiveTenantId,
                EntityTypeKey = request.EntityTypeKey,
                OwnerEntityId = ownerId,
                CustomFieldId = definition.Id,
            };

            object? validatedScalar = null;
            if (!handler.IsEmpty(scalar))
            {
                var validated = handler.Validate(scalar, definition);
                if (validated.IsFailure)
                {
                    return validated.Error;
                }
                validatedScalar = validated.Value;

                if (handler is IReferenceValidatingValueTypeHandler referenceValidator)
                {
                    var authorized = await referenceValidator.ValidateReferenceAsync(
                        validatedScalar,
                        definition,
                        new ReferenceOwnerContext(entityType.Key, ownerId),
                        ct
                    );
                    if (authorized.IsFailure)
                    {
                        return authorized.Error;
                    }
                    validatedScalar = authorized.Value;
                }
            }

            handler.Write(validatedScalar, row.ToWriter());

            if (_fieldEncryption != null && definition.Sensitivity >= FieldSensitivity.Confidential)
            {
                var targetTenantId = row.TenantId ?? _currentUser.EffectiveTenantId ?? Guid.Empty;
                var tenantCode = "default";
                string? tenantSecret = null;
                int? tenantVersion = null;

                if (_tenantKeys != null && targetTenantId != Guid.Empty)
                {
                    var tKey = await _tenantKeys.GetByTenantIdAsync(targetTenantId, ct);
                    if (
                        tKey != null
                        && tKey.Status == EncryptionKeyStatus.Active
                        && !string.IsNullOrEmpty(tKey.EncryptedTenantSecret)
                    )
                    {
                        tenantCode = tKey.TenantCode;
                        tenantVersion = tKey.ActiveVersion;
                        tenantSecret = _fieldEncryption.DecryptTenantSecret(
                            tKey.EncryptedTenantSecret
                        );
                    }
                    else
                    {
                        return Error.Validation(
                            "CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED",
                            _l[
                                "customFields.encryptionKeyRequired",
                                "Tenant encryption key must be initialized and active before encrypting confidential or secret values."
                            ]
                        );
                    }
                }

                if (row.ValueText != null)
                {
                    row.ValueText = _fieldEncryption.Encrypt(
                        row.ValueText,
                        targetTenantId,
                        tenantCode,
                        ownerId,
                        definition.Id,
                        tenantVersion,
                        tenantSecret
                    );
                }
                if (row.ValueLongText != null)
                {
                    row.ValueLongText = _fieldEncryption.Encrypt(
                        row.ValueLongText,
                        targetTenantId,
                        tenantCode,
                        ownerId,
                        definition.Id,
                        tenantVersion,
                        tenantSecret
                    );
                }
            }

            if (isNewRow)
            {
                await _values.AddAsync(row, ct);
            }

            if (versionsByDefinitionId.TryGetValue(definition.Id, out var version))
            {
                await _synchronizer.SyncDualWriteAsync(
                    definition,
                    row,
                    version,
                    validatedScalar,
                    optionsByVersionId,
                    existingEntityFieldValueIds,
                    existingChildOptionsByEfvId,
                    handler,
                    ct
                );
            }
        }

        return Result.Success();
    }
}
