using Core.Application.Common;
using CRM.Domain.Entities;

namespace CRM.Application.Commands.Settings;

/// <summary>
/// Organization-Wide Default visibility validation and inbound team assignment helpers
/// for <see cref="UpdateCrmTenantSettingsCommandHandler"/>.
/// </summary>
public sealed partial class UpdateCrmTenantSettingsCommandHandler
{
    private async Task<Error?> ApplyVisibilityDefaultsAndInboundTeamAsync(
        CrmTenantSettings tenantSettings,
        UpdateCrmTenantSettingsCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.LeadVisibilityDefault))
        {
            var normalized = request.LeadVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation(
                    "CRM_INVALID_VISIBILITY_DEFAULT",
                    $"Unsupported lead visibility default '{normalized}'."
                );
            tenantSettings.LeadVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.OpportunityVisibilityDefault))
        {
            var normalized = request.OpportunityVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation(
                    "CRM_INVALID_VISIBILITY_DEFAULT",
                    $"Unsupported opportunity visibility default '{normalized}'."
                );
            tenantSettings.OpportunityVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.AccountVisibilityDefault))
        {
            var normalized = request.AccountVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation(
                    "CRM_INVALID_VISIBILITY_DEFAULT",
                    $"Unsupported account visibility default '{normalized}'."
                );
            tenantSettings.AccountVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.ContactVisibilityDefault))
        {
            var normalized = request.ContactVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedVisibilityDefaults.Contains(normalized))
                return Error.Validation(
                    "CRM_INVALID_VISIBILITY_DEFAULT",
                    $"Unsupported contact visibility default '{normalized}'."
                );
            tenantSettings.ContactVisibilityDefault = normalized;
        }

        if (!string.IsNullOrWhiteSpace(request.ActivityVisibilityDefault))
        {
            var normalized = request.ActivityVisibilityDefault.Trim().ToLowerInvariant();
            if (!AllowedActivityVisibilityDefaults.Contains(normalized))
                return Error.Validation(
                    "CRM_INVALID_VISIBILITY_DEFAULT",
                    $"Unsupported activity visibility default '{normalized}'."
                );
            tenantSettings.ActivityVisibilityDefault = normalized;
        }

        if (request.DefaultInboundTeamId is not null)
        {
            if (string.IsNullOrWhiteSpace(request.DefaultInboundTeamId))
            {
                tenantSettings.DefaultInboundTeamId = null;
            }
            else
            {
                var decryptedTeamId = _idEncryption?.TryDecrypt(
                    request.DefaultInboundTeamId.Trim()
                );
                if (!decryptedTeamId.HasValue || decryptedTeamId.Value == Guid.Empty)
                {
                    return Error.Validation(
                        "CRM_INVALID_TEAM_ID",
                        "Invalid DefaultInboundTeamId format."
                    );
                }

                var resolvedTeamId = decryptedTeamId.Value;
                if (_tenantTeamLookupReader is not null)
                {
                    var exists = await _tenantTeamLookupReader.IsActiveTeamInTenantAsync(
                        tenantId,
                        resolvedTeamId,
                        ct
                    );
                    if (!exists)
                    {
                        return Error.Validation(
                            "CRM_INVALID_TEAM_ID",
                            "DefaultInboundTeamId does not reference an active team in this tenant."
                        );
                    }
                }

                tenantSettings.DefaultInboundTeamId = resolvedTeamId;
            }
        }

        return null;
    }
}
