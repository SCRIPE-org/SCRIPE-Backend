using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.DTOs;
using CustomFields.Application.Helpers;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Queries;

/// <summary>
/// Handler for GetEntityCustomFieldValuesQuery. Runs the three security gates in
/// order: entity type is registered, caller holds the owner resource's view
/// permission, and (when an owner id is supplied) the record exists in the
/// caller's tenant.
/// </summary>
public sealed class GetEntityCustomFieldValuesQueryHandler
    : IRequestHandler<GetEntityCustomFieldValuesQuery, Result<IReadOnlyList<EntityCustomFieldValueResponse>>>
{
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker _featureChecker;

    public GetEntityCustomFieldValuesQueryHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityFieldValueRepository entityFieldValues,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IFeatureChecker featureChecker)
    {
        _definitions = definitions;
        _values = values;
        _entityFieldValues = entityFieldValues;
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _l = localizer;
        _featureChecker = featureChecker;
    }

    public async Task<Result<IReadOnlyList<EntityCustomFieldValueResponse>>> Handle(
        GetEntityCustomFieldValuesQuery request,
        CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        Guid? ownerId = null;
        if (request.OwnerId is not null)
        {
            var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["customFields.values.invalidOwnerId"]);
            }

            var tenantId = _currentUser.EffectiveTenantId;
            var exists = await _existence.ExistsAsync(request.EntityTypeKey, decrypted.Value, tenantId, ct);
            if (!exists)
            {
                var entityDisplayName = _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                    ? entityType.DisplayNameAr
                    : entityType.DisplayNameEn;
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]);
            }

            ownerId = decrypted.Value;
        }

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);

        // Wave 1 Step 1.4 (D18/D19/D24): definitions always come from CustomField above.
        // Only the VALUE source branches, per tenant per entity type, checked fresh on
        // every request (the flag can flip live -- see C11 for the up-to-~30-minute
        // propagation caveat this does NOT try to work around). No ambient tenant
        // (platform/global context) has nothing to check the flag against -- stays on
        // the old shape, same as the flag simply being off.
        var useCutover = _currentUser.TenantId is { } tid
            && await _featureChecker.IsEnabledAsync(
                tid, CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey), ct);

        // Grouped, not a bare ToDictionary: the global tenant filter surfaces both a
        // tenant-scoped row and a global (TenantId == null) row for the same
        // field id when both legitimately exist (same convention as CustomField
        // itself -- see CustomFieldConfiguration.cs). A bare .ToDictionary(...)
        // throws ArgumentException the moment that happens; GroupBy can't produce
        // duplicate keys, and the tenant-scoped row wins over the inherited global
        // one when both are present.
        Dictionary<Guid, CustomFieldValue> valuesByFieldId = new();
        Dictionary<Guid, EntityFieldValue> entityValuesByFieldId = new();

        if (ownerId is not null)
        {
            if (useCutover)
            {
                entityValuesByFieldId = (await _entityFieldValues.GetByOwnerAsync(request.EntityTypeKey, ownerId.Value, ct))
                    .GroupBy(v => v.FieldDefinitionId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());
            }
            else
            {
                valuesByFieldId = (await _values.GetByOwnerAsync(request.EntityTypeKey, ownerId.Value, ct))
                    .GroupBy(v => v.CustomFieldId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(v => v.TenantId.HasValue).First());
            }
        }

        var response = definitions
            .Select(def => useCutover
                ? ToResponse(def, entityValuesByFieldId.GetValueOrDefault(def.Id))
                : ToResponse(def, valuesByFieldId.GetValueOrDefault(def.Id)))
            .ToList();

        return response;
    }

    private EntityCustomFieldValueResponse ToResponse(CustomField definition, CustomFieldValue? value)
    {
        object? scalar = value is null
            ? null
            : definition.ValueType switch
            {
                CustomFieldValueType.Text or CustomFieldValueType.Select => value.ValueText,
                CustomFieldValueType.Number => value.ValueNumber,
                CustomFieldValueType.Boolean => value.ValueBoolean,
                CustomFieldValueType.Date => value.ValueDate,
                _ => null,
            };

        return BuildResponse(definition, scalar);
    }

    private EntityCustomFieldValueResponse ToResponse(CustomField definition, EntityFieldValue? value)
    {
        object? scalar = value is null
            ? null
            : definition.ValueType switch
            {
                CustomFieldValueType.Text or CustomFieldValueType.Select => value.ValueText,
                CustomFieldValueType.Number => value.ValueNumber,
                CustomFieldValueType.Boolean => value.ValueBoolean,
                CustomFieldValueType.Date => value.ValueDate,
                _ => null,
            };

        return BuildResponse(definition, scalar);
    }

    private EntityCustomFieldValueResponse BuildResponse(CustomField definition, object? scalar)
    {
        // D18: options list ALWAYS from CustomField.Options, regardless of which
        // shape the scalar came from -- FieldOption rows go stale on any post-creation
        // Options edit (D14, Step 1.3), so they are never a safe source for this list.
        var options = definition.ValueType == CustomFieldValueType.Select
            ? CustomFieldOptionsParser.ParseOptions(definition.Options)
            : null;

        return new EntityCustomFieldValueResponse(
            _idEncryption.Encrypt(definition.Id),
            definition.Key,
            definition.LabelEn,
            definition.LabelAr,
            definition.PlaceholderEn,
            definition.PlaceholderAr,
            definition.ValueType,
            definition.IsRequired,
            options,
            definition.SortOrder,
            scalar);
    }
}
