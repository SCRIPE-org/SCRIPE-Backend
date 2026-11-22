using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Seeding;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Application.ValueTypes;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Enums;
using CustomFields.Domain.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CustomFields.Application.Commands;

/// <summary>
/// Handler for RevealCustomFieldValueCommand. Enforces AAD verification and writes cryptographic audit trail.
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
    private readonly ITenantEncryptionKeyRepository? _tenantKeys;
    private readonly IEncryptionAuditLogRepository? _auditRepo;
    private readonly ICustomFieldsUnitOfWork? _unitOfWork;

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
        ILogger<RevealCustomFieldValueCommandHandler> logger,
        ITenantEncryptionKeyRepository? tenantKeys = null,
        IEncryptionAuditLogRepository? auditRepo = null,
        ICustomFieldsUnitOfWork? unitOfWork = null
    )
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
        _tenantKeys = tenantKeys;
        _auditRepo = auditRepo;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<RevealCustomFieldValueResponse>> Handle(
        RevealCustomFieldValueCommand request,
        CancellationToken ct
    )
    {
        if (!_entityTypes.IsRegistered(request.EntityTypeKey))
            return Error.Validation(ErrorCodes.InvalidFormat, _l["customFields.unknownEntityType"]);

        var entityType = _entityTypes.Get(request.EntityTypeKey)!;
        if (
            !_currentUser.HasPermission(entityType.PermissionResource + ".view")
            && !_currentUser.HasPermission("custom-fields.view-sensitive")
        )
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);

        var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
        if (decrypted is null || decrypted == Guid.Empty)
            return Error.NotFound(ErrorCodes.InvalidId, _l["entity.invalidId"]);

        var ownerId = decrypted.Value;
        var tenantId = _currentUser.EffectiveTenantId;
        if (!await _existence.ExistsAsync(request.EntityTypeKey, ownerId, tenantId, ct))
            return Error.NotFound(ErrorCodes.NotFound, _l["customFields.values.recordNotFound"]);

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);
        var definition = definitions.FirstOrDefault(d =>
            d.Key.Equals(request.FieldKey, StringComparison.OrdinalIgnoreCase)
        );
        if (definition is null)
            return Error.NotFound(ErrorCodes.NotFound, _l["customFields.notFound"]);

        if (_restrictions.GetRestrictedKeys(entityType.PermissionResource).Contains(definition.Key))
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"]);

        var useCutover =
            _cutoverOptions.Value.Enabled
            && _featureProviders
                .SelectMany(p => p.GetFeatures())
                .Any(f => f.Key == CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey))
            && _currentUser.TenantId is { } tid
            && await _featureChecker.IsEnabledAsync(
                tid,
                CustomFieldsCutoverFlags.FlagNameFor(request.EntityTypeKey),
                ct
            );

        object? projectedValue = null;
        Guid? rowTenantId = null;
        if (useCutover)
        {
            var efvs = await _entityFieldValues.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct);
            var efv = efvs.FirstOrDefault(v => v.FieldDefinitionId == definition.Id);
            if (efv is not null)
            {
                rowTenantId = efv.TenantId;
                if (_registry.TryGet(definition.ValueType, out var handler) && handler is not null)
                    projectedValue = handler.Project(efv.ToReader());
            }
        }
        else
        {
            var cfvs = await _values.GetByOwnerAsync(request.EntityTypeKey, ownerId, ct);
            var cfv = cfvs.FirstOrDefault(v => v.CustomFieldId == definition.Id);
            if (cfv is not null)
            {
                rowTenantId = cfv.TenantId;
                if (_registry.TryGet(definition.ValueType, out var handler) && handler is not null)
                    projectedValue = handler.Project(cfv.ToReader());
            }
        }

        if (projectedValue is string strVal && _fieldEncryption.IsEncrypted(strVal))
        {
            var targetTenantId = rowTenantId ?? tenantId ?? Guid.Empty;
            var tenantCode = "default";
            string? tenantSecret = null;

            if (_tenantKeys != null && targetTenantId != Guid.Empty)
            {
                var tKey = await _tenantKeys.GetByTenantIdAsync(targetTenantId, ct);
                if (tKey != null && !string.IsNullOrEmpty(tKey.EncryptedTenantSecret))
                {
                    tenantCode = tKey.TenantCode;
                    tenantSecret = _fieldEncryption.DecryptTenantSecret(tKey.EncryptedTenantSecret);
                }
            }

            projectedValue = _fieldEncryption.Decrypt(
                strVal,
                targetTenantId,
                tenantCode,
                ownerId,
                definition.Id,
                tenantSecret
            );

            if (_auditRepo != null)
            {
                var auditLog = new CustomFieldEncryptionAuditLog
                {
                    TenantId = targetTenantId != Guid.Empty ? targetTenantId : tenantId,
                    TenantCode = tenantCode,
                    FieldDefinitionId = definition.Id,
                    EntityId = ownerId,
                    Action = "Reveal",
                    PlatformKeyId = _fieldEncryption.ParsePlatformKeyId(strVal),
                    TenantKeyVersion = _fieldEncryption.ParseTenantKeyVersion(strVal),
                    ActorId = _currentUser.Id?.ToString() ?? "Anonymous",
                    IpAddress = _currentUser.IpAddress ?? string.Empty,
                    UserAgent = _currentUser.UserAgent ?? string.Empty,
                    Timestamp = DateTime.UtcNow,
                };
                await _auditRepo.AddAsync(auditLog, ct);
                if (_unitOfWork != null)
                    await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        await _auditService.LogSecurityEventAsync(
            "CustomField.Revealed",
            $"User '{_currentUser.Id}' revealed sensitive custom field '{definition.Key}' on '{request.EntityTypeKey}' for owner '{ownerId}'.",
            ct
        );

        return Result.Success(new RevealCustomFieldValueResponse(projectedValue));
    }
}
