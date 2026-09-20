using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;

namespace CustomFields.Application.Services;

/// <summary>
/// Service implementing <see cref="ISetupAccountCustomFieldService"/> for reading and saving
/// custom field values during public account setup token flows.
/// Bypasses interactive user permissions and scopes data strictly to the token-verified tenant and owner.
/// </summary>
public sealed class SetupAccountCustomFieldService : ISetupAccountCustomFieldService
{
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly ICustomFieldsUnitOfWork _unitOfWork;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly ILogger<SetupAccountCustomFieldService> _logger;
    private readonly IFieldEncryptionService? _fieldEncryption;

    public SetupAccountCustomFieldService(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        ICustomFieldsUnitOfWork unitOfWork,
        IValueTypeHandlerRegistry registry,
        ILogger<SetupAccountCustomFieldService> logger,
        IFieldEncryptionService? fieldEncryption = null)
    {
        _definitions = definitions;
        _values = values;
        _unitOfWork = unitOfWork;
        _registry = registry;
        _logger = logger;
        _fieldEncryption = fieldEncryption;
    }

    public async Task<IReadOnlyList<SetupCustomFieldDto>> GetFieldsForSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
        CancellationToken ct = default)
    {
        var definitions = await _definitions.GetActiveForTenantOrGlobalAsync(entityTypeKey, tenantId, ct);
        if (definitions.Count == 0)
        {
            return Array.Empty<SetupCustomFieldDto>();
        }

        var storedValues = await _values.GetByOwnerIgnoringTenantAsync(entityTypeKey, ownerId, ct);
        var valuesByFieldId = storedValues
            .GroupBy(v => v.CustomFieldId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());

        var result = new List<SetupCustomFieldDto>(definitions.Count);

        foreach (var definition in definitions)
        {
            object? scalar = null;
            if (valuesByFieldId.TryGetValue(definition.Id, out var valueRow)
                && _registry.TryGet(definition.ValueType, out var handler)
                && handler is not null)
            {
                scalar = handler.Project(valueRow.ToReader());
                if (_fieldEncryption != null && definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential)
                {
                    if (scalar is string strVal && _fieldEncryption.IsEncrypted(strVal))
                    {
                        scalar = _fieldEncryption.Decrypt(strVal);
                    }
                }
            }

            result.Add(new SetupCustomFieldDto(
                definition.Key,
                definition.LabelEn,
                definition.LabelAr,
                definition.PlaceholderEn,
                definition.PlaceholderAr,
                definition.ValueType.ToString(),
                definition.IsRequired,
                (int)definition.Sensitivity,
                definition.Options,
                definition.OptionsAr,
                definition.SortOrder,
                scalar
            ));
        }

        return result;
    }

    public async Task<Result> SaveFieldsFromSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
        IReadOnlyDictionary<string, object?> values,
        CancellationToken ct = default)
    {
        var definitions = await _definitions.GetActiveForTenantOrGlobalAsync(entityTypeKey, tenantId, ct);
        if (definitions.Count == 0)
        {
            return Result.Success();
        }

        var existingRows = await _values.GetByOwnerIgnoringTenantAsync(entityTypeKey, ownerId, ct);
        var existingByFieldId = existingRows
            .GroupBy(v => v.CustomFieldId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());

        foreach (var definition in definitions)
        {
            if (!_registry.TryGet(definition.ValueType, out var handler) || handler is null)
            {
                _logger.LogWarning("Unsupported custom field value type {ValueType} for field {Key}", definition.ValueType, definition.Key);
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
                        $"Invalid format for custom field '{definition.LabelEn}'.");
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
                    $"Field '{definition.LabelEn}' is required.");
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

            if (_fieldEncryption != null && definition.Sensitivity >= CustomFields.Domain.Enums.FieldSensitivity.Confidential)
            {
                if (row.ValueText != null)
                {
                    row.ValueText = _fieldEncryption.Encrypt(row.ValueText);
                }
                if (row.ValueLongText != null)
                {
                    row.ValueLongText = _fieldEncryption.Encrypt(row.ValueLongText);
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
