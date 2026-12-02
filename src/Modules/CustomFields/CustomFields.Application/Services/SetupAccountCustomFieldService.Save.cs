using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Services;

/// <summary>
/// Represents the SetupAccountCustomFieldService type.
/// </summary>
public sealed partial class SetupAccountCustomFieldService
{
    public async Task<Result> SaveFieldsFromSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
        IReadOnlyDictionary<string, object?> values,
        CancellationToken ct = default
    )
    {
        var definitions = await _definitions.GetActiveForTenantOrGlobalAsync(
            entityTypeKey,
            tenantId,
            ct
        );
        if (definitions.Count == 0)
        {
            return Result.Success();
        }

        var existingRows = await _values.GetByOwnerIgnoringTenantAsync(entityTypeKey, ownerId, ct);
        var existingByFieldId = existingRows
            .GroupBy(v => v.CustomFieldId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());

        var (tenantCode, tenantVersion, tenantSecret) = await ResolveTenantEncryptionContextAsync(
            tenantId,
            ct
        );

        foreach (var definition in definitions)
        {
            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                _logger.LogWarning(
                    "Unsupported custom field value type {ValueType} for field {Key}",
                    definition.ValueType,
                    definition.Key
                );
                continue;
            }

            var hasIncomingValue = values.TryGetValue(definition.Key, out var raw);
            object? scalar = null;

            if (hasIncomingValue)
            {
                var (extracted, wasExtractable) = handler.Parse(raw);
                if (!wasExtractable)
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        $"Invalid format for custom field '{definition.LabelEn}'."
                    );
                }
                scalar = extracted;
            }
            else if (existingByFieldId.TryGetValue(definition.Id, out var existingRow))
            {
                scalar = handler.Project(existingRow.ToReader());
            }

            if (definition.IsRequired && handler.IsEmpty(scalar))
            {
                return Error.Validation(
                    ErrorCodes.Required,
                    $"Field '{definition.LabelEn}' is required."
                );
            }

            if (!hasIncomingValue && !existingByFieldId.ContainsKey(definition.Id))
            {
                continue;
            }

            var isNewRow = !existingByFieldId.TryGetValue(definition.Id, out var row);
            row ??= new CustomFieldValue
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                EntityTypeKey = entityTypeKey,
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
            }

            handler.Write(validatedScalar, row.ToWriter());

            if (
                _fieldEncryption != null
                && definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
            )
            {
                if (tenantId.HasValue && tenantSecret == null)
                {
                    return Error.Validation(
                        "CUSTOM_FIELDS_ENCRYPTION_KEY_REQUIRED",
                        $"Tenant encryption key must be initialized and active before saving sensitive field '{definition.LabelEn}'."
                    );
                }

                if (row.ValueText != null)
                {
                    row.ValueText = _fieldEncryption.Encrypt(
                        row.ValueText,
                        tenantId ?? Guid.Empty,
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
                        tenantId ?? Guid.Empty,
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
        }

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
