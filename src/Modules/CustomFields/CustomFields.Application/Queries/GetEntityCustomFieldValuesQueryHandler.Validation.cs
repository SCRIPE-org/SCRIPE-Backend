using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace CustomFields.Application.Queries;

public sealed partial class GetEntityCustomFieldValuesQueryHandler
{
    private async Task<(EntityTypeItem? entityType, Guid? ownerId, Error? error)> ValidateRequestGatesAsync(
        GetEntityCustomFieldValuesQuery request,
        CancellationToken ct
    )
    {
        var normalizedKey = request.EntityTypeKey?.Trim() switch
        {
            "crm.accounts" or "accounts" or "account" or "crm_account" => "crm.account",
            "crm.contacts" or "contacts" or "contact" or "crm_contact" => "crm.contact",
            "crm.leads" or "leads" or "lead" or "crm_lead" => "crm.lead",
            "crm.opportunities"
            or "opportunities"
            or "opportunity"
            or "crm_opportunity"
            or "crm.deal"
            or "crm.deals"
            or "deal"
            or "deals" => "crm.opportunity",
            var k => k ?? string.Empty,
        };

        var entityType =
            _entityTypes.Get(request.EntityTypeKey ?? string.Empty)
            ?? _entityTypes.Get(normalizedKey);
        if (entityType is null)
        {
            var msg = _l["customFields.unknownEntityType", new { key = request.EntityTypeKey }];
            if (string.IsNullOrEmpty(msg) || msg.Contains("customFields.unknownEntityType"))
            {
                msg = _l["unknownEntityType", new { key = request.EntityTypeKey }];
            }
            if (string.IsNullOrEmpty(msg) || msg.Contains("unknownEntityType"))
            {
                msg = $"'{request.EntityTypeKey}' is not a registered entity type";
            }

            return (null, null, Error.Validation(ErrorCodes.InvalidFormat, msg));
        }

        if (!_currentUser.HasPermission($"{entityType.PermissionResource}.view"))
        {
            return (
                null,
                null,
                Error.Forbidden(ErrorCodes.Forbidden, _l["customFields.values.forbiddenView"])
            );
        }

        Guid? ownerId = null;
        if (request.OwnerId is not null)
        {
            var decrypted = _idEncryption.TryDecrypt(request.OwnerId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return (
                    null,
                    null,
                    Error.NotFound(
                        ErrorCodes.InvalidId,
                        _l["customFields.values.invalidOwnerId"]
                    )
                );
            }

            var tenantId = _currentUser.EffectiveTenantId;
            var exists = await _existence.ExistsAsync(
                request.EntityTypeKey,
                decrypted.Value,
                tenantId,
                ct
            );
            if (!exists)
            {
                var entityDisplayName =
                    _currentUser.Language == "ar" && !string.IsNullOrEmpty(entityType.DisplayNameAr)
                        ? entityType.DisplayNameAr
                        : entityType.DisplayNameEn;
                return (
                    null,
                    null,
                    Error.NotFound(
                        ErrorCodes.NotFound,
                        _l[
                            "customFields.values.recordNotFound",
                            new { entityType = entityDisplayName }
                        ]
                    )
                );
            }

            ownerId = decrypted.Value;
        }

        return (entityType, ownerId, null);
    }
}
