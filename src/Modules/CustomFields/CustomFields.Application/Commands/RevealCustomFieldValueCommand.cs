using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomFields.Application.Commands;

/// <summary>
/// Command to decrypt and reveal a sensitive or restricted custom field value.
/// Requires explicit <c>custom-fields.view-sensitive</c> permission and the entity's own view permission.
/// Writes an immutable audit security event log.
/// </summary>
public sealed record RevealCustomFieldValueCommand(
    string EntityTypeKey,
    string OwnerId,
    string FieldKey
) : IRequest<Result<RevealCustomFieldValueResponse>>;

/// <summary>
/// Response containing the unmasked, decrypted custom field value.
/// </summary>
public sealed record RevealCustomFieldValueResponse(
    object? Value
);

/// <summary>
/// Handler for <see cref="RevealCustomFieldValueCommand"/>.
/// </summary>
public sealed class RevealCustomFieldValueCommandHandler
    : IRequestHandler<RevealCustomFieldValueCommand, Result<RevealCustomFieldValueResponse>>
{
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldValueRepository _values;
    private readonly IEntityFieldValueRepository _entityFieldValues;
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IFieldEncryptionService _fieldEncryption;
    private readonly IAuditService _auditService;
    private readonly ILocalizer _l;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly IValueTypeHandlerRegistry _registry;
    private readonly IOptions<CustomFieldsCutoverOptions> _cutoverOptions;
    private readonly IFeatureChecker _featureChecker;
    private readonly IEnumerable<IModuleFeatureProvider> _featureProviders;
    private readonly ILogger<RevealCustomFieldValueCommandHandler> _logger;

    public RevealCustomFieldValueCommandHandler(
        ICustomFieldRepository definitions,
        ICustomFieldValueRepository values,
        IEntityFieldValueRepository entityFieldValues,
        IEntityTypeRegistry entityTypes,
        IEntityExistenceRegistry existence,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IFieldEncryptionService fieldEncryption,
        IAuditService auditService,
        ILocalizer localizer,
        ICustomFieldRestrictionResolver restrictions,
        IValueTypeHandlerRegistry registry,
        IOptions<CustomFieldsCutoverOptions> cutoverOptions,
        IFeatureChecker featureChecker,
        IEnumerable<IModuleFeatureProvider> featureProviders,
        ILogger<RevealCustomFieldValueCommandHandler> logger)
    {
        _definitions = definitions;
        _values = values;
        _entityFieldValues = entityFieldValues;
        _entityTypes = entityTypes;
        _existence = existence;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _fieldEncryption = fieldEncryption;
        _auditService = auditService;
        _l = localizer;
        _restrictions = restrictions;
        _registry = registry;
        _cutoverOptions = cutoverOptions;
        _featureChecker = featureChecker;
        _featureProviders = featureProviders;
        _logger = logger;
    }

    public async Task<Result<RevealCustomFieldValueResponse>> Handle(
        RevealCustomFieldValueCommand request,
        CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission("custom-fields.view-sensitive"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(ErrorCodes.InvalidId, _l["customFields.values.invalidOwnerId"]);
        }

        var ownerId = decrypted.Value;
        var tenantId = _currentUser.EffectiveTenantId;
        var exists = await _existence.ExistsAsync(request.EntityTypeKey, ownerId, tenantId, ct);
        if (!exists)
        {
            var entityDisplayName = _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                ? entityType.DisplayNameAr
                : entityType.DisplayNameEn;
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]);
        }

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);
        var definition = definitions.FirstOrDefault(d => d.Key.Equals(request.FieldKey, StringComparison.OrdinalIgnoreCase));
        if (definition is null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l["customFields.notFound"]);
        }

        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        if (restrictedKeys.Contains(definition.Key))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);
        }

        var useCutover = _cutoverOptions.Value.Enabled
            && _featureProviders.SelectMany(p => p.GetFeatures()).Any(f => f.Key == CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey))
            && _currentUser.TenantId is { } tid
            && await _featureChecker.IsEnabledAsync(tid, CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey), ct);

        object? projectedValue = null;
        if (useCutover)
        {
            var efvs = await _entityFieldValues.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct);
            var efv = efvs.FirstOrDefault(v => v.FieldDefinitionId == definition.Id);
            if (efv is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null)
            {
                projectedValue = handler.Project(efv.ToReader());
            }
        }
        else
        {
            var cfvs = await _values.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct);
            var cfv = cfvs.FirstOrDefault(v => v.CustomFieldId == definition.Id);
            if (cfv is not null && _registry.TryGet(definition.ValueType, out var handler) && handler is not null)
            {
                projectedValue = handler.Project(cfv.ToReader());
            }
        }

        // Decrypt if encrypted at rest
        if (projectedValue is string strVal && _fieldEncryption.IsEncrypted(strVal))
        {
            projectedValue = _fieldEncryption.Decrypt(strVal);
        }

        // Write immutable security audit event
        await _auditService.LogSecurityEventAsync(
            "CustomField.Revealed",
            $"User '{_currentUser.Id}' revealed sensitive custom field '{definition.Key}' on entity '{request.EntityTypeKey}' for owner '{ownerId}'.",
            ct);

        _logger.LogInformation(
            "Sensitive custom field {FieldKey} revealed for owner {OwnerId} on {EntityTypeKey} by user {UserId}",
            definition.Key, ownerId, request.EntityTypeKey, _currentUser.Id);

        return Result.Success(new RevealCustomFieldValueResponse(projectedValue));
    }
}
