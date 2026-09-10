using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using CustomFields.Application.Abstractions;
using CustomFields.Domain.Entities;
using CustomFields.Domain.Interfaces;

namespace CustomFields.Application.Commands;

public sealed partial class SaveEntityCustomFieldValuesCommandHandler
{
    private sealed record SaveCustomFieldValuesValidatedContext(
        EntityTypeItem EntityType,
        Guid OwnerId,
        IReadOnlyList<CustomField> Definitions,
        IReadOnlySet<string> RestrictedKeys);

    /// <summary>
    /// Encapsulates the security, permission, entity existence, and input validation
    /// pre-checks for <see cref="SaveEntityCustomFieldValuesCommandHandler"/>.
    /// </summary>
    private sealed class SaveCustomFieldValuesValidator
{
    private readonly IEntityTypeRegistry _entityTypes;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IEntityExistenceRegistry _existence;
    private readonly ICustomFieldRepository _definitions;
    private readonly ICustomFieldRestrictionResolver _restrictions;
    private readonly ILocalizer _l;

    public SaveCustomFieldValuesValidator(
        IEntityTypeRegistry entityTypes,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IEntityExistenceRegistry existence,
        ICustomFieldRepository definitions,
        ICustomFieldRestrictionResolver restrictions,
        ILocalizer localizer)
    {
        _entityTypes = entityTypes;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _existence = existence;
        _definitions = definitions;
        _restrictions = restrictions;
        _l = localizer;
    }

    public async Task<Result<SaveCustomFieldValuesValidatedContext>> ValidateAsync(
        SaveEntityCustomFieldValuesCommand request,
        CancellationToken ct)
    {
        var entityType = _entityTypes.Get(request.EntityTypeKey);
        if (entityType is null)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }]);
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.update"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenUpdate"]);
        }

        var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
        if (decrypted is null || decrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["customFields.values.invalidOwnerId"]);
        }
        var ownerId = decrypted.Value;

        var tenantId = _currentUser.EffectiveTenantId;
        if (!await _existence.ExistsAsync(request.EntityTypeKey, ownerId, tenantId, ct))
        {
            var entityDisplayName = _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                ? entityType.DisplayNameAr
                : entityType.DisplayNameEn;
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["customFields.values.recordNotFound", new { entityType = entityDisplayName }]);
        }

        var definitions = await _definitions.GetActiveByEntityTypeAsync(request.EntityTypeKey, ct);
        var definitionsByKey = definitions.ToDictionary(d => d.Key, StringComparer.Ordinal);

        var unknownKeys = request.Values.Keys.Where(k => !definitionsByKey.ContainsKey(k)).ToList();
        if (unknownKeys.Count > 0)
        {
            return Error.Validation(
                ErrorCodes.InvalidFormat,
                _l["customFields.unknownKey", new { keys = string.Join(", ", unknownKeys) }]);
        }

        var restrictedKeys = _restrictions.GetRestrictedKeys(entityType.PermissionResource);
        if (restrictedKeys.Count > 0)
        {
            var restrictedIncomingKeys = request
                .Values.Keys.Where(restrictedKeys.Contains)
                .ToList();
            if (restrictedIncomingKeys.Count > 0)
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l[
                        "customFields.values.forbiddenRestrictedFields",
                        new { keys = string.Join(", ", restrictedIncomingKeys) }
                    ]);
            }
        }

        return new SaveCustomFieldValuesValidatedContext(
            entityType,
            ownerId,
            definitions,
            restrictedKeys);
    }
}
}

