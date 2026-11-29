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
public sealed partial class SetupAccountCustomFieldService : ISetupAccountCustomFieldService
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
        IFieldEncryptionService? fieldEncryption = null,
        ITenantEncryptionKeyRepository? tenantKeys = null
    )
    {
        _definitions = definitions;
        _values = values;
        _unitOfWork = unitOfWork;
        _registry = registry;
        _logger = logger;
        _fieldEncryption = fieldEncryption;
        _tenantKeys = tenantKeys;
    }

    public async Task<IReadOnlyList<SetupCustomFieldDto>> GetFieldsForSetupAsync(
        string entityTypeKey,
        Guid ownerId,
        Guid? tenantId,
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
            return Array.Empty<SetupCustomFieldDto>();
        }

        var storedValues = await _values.GetByOwnerIgnoringTenantAsync(entityTypeKey, ownerId, ct);
        var valuesByFieldId = storedValues
            .GroupBy(v => v.CustomFieldId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());

        var (tenantCode, _, tenantSecret) = await ResolveTenantEncryptionContextAsync(tenantId, ct);
        var result = new List<SetupCustomFieldDto>(definitions.Count);

        foreach (var definition in definitions)
        {
            object? scalar = null;
            if (
                valuesByFieldId.TryGetValue(definition.Id, out var valueRow)
                && _registry.TryGet(definition.ValueType, out var handler)
                && handler is not null
            )
            {
                scalar = handler.Project(valueRow.ToReader());
                if (
                    _fieldEncryption != null
                    && definition.Sensitivity
                        >= CustomFields.Domain.Enums.FieldSensitivity.Confidential
                )
                {
                    if (scalar is string strVal && _fieldEncryption.IsEncrypted(strVal))
                    {
                        scalar = _fieldEncryption.Decrypt(
                            strVal,
                            tenantId ?? Guid.Empty,
                            tenantCode,
                            ownerId,
                            definition.Id,
                            tenantSecret
                        );
                    }
                }
            }

            result.Add(
                new SetupCustomFieldDto(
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
                )
            );
        }

        return result;
    }
}
