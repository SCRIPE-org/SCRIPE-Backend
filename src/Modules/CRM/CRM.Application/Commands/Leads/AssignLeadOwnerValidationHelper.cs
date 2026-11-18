using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using CRM.Application.Common;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Decrypts and validates target lead, owner user, owner team, and payload hashes for <see cref="AssignLeadOwnerCommandHandler"/>.
/// </summary>
internal static class AssignLeadOwnerValidationHelper
{
    public static async Task<
        Result<(Guid LeadId, Guid OwnerUserId, Guid? OwnerTeamId)>
    > ValidateAndResolveTargetsAsync(
        AssignLeadOwnerCommand request,
        Guid tenantId,
        IIdEncryptionService idEncryption,
        ICrmTenantUserLookupReader? tenantUserLookupReader,
        ICrmTenantTeamLookupReader? tenantTeamLookupReader,
        CancellationToken ct
    )
    {
        var decryptedLeadId = idEncryption.TryDecrypt(request.LeadId);
        if (!decryptedLeadId.HasValue || decryptedLeadId.Value == Guid.Empty)
            return Error.NotFound("NotFound", "Lead was not found.");

        var decryptedOwnerId = idEncryption.TryDecrypt(request.OwnerUserId);
        if (!decryptedOwnerId.HasValue || decryptedOwnerId.Value == Guid.Empty)
            return Error.Validation("CRM_INVALID_USER_ID", "Target owner user ID is invalid.");

        var ownerErr = await CrmReferenceValidationHelper.ValidateActiveUserAsync(
            tenantUserLookupReader,
            tenantId,
            decryptedOwnerId.Value,
            "CRM_INVALID_USER_ID",
            "The specified owner user does not belong to the active workspace or is inactive.",
            ct
        );
        if (ownerErr != null)
            return ownerErr;

        Guid? decryptedTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            decryptedTeamId = idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeamId.HasValue || decryptedTeamId.Value == Guid.Empty)
                return Error.Validation("CRM_INVALID_TEAM_ID", "Target team ID is invalid.");

            var teamErr = await CrmReferenceValidationHelper.ValidateActiveTeamAsync(
                tenantTeamLookupReader,
                tenantId,
                decryptedTeamId.Value,
                "CRM_INVALID_TEAM_ID",
                "The specified owner team does not belong to the active workspace or is inactive.",
                ct
            );
            if (teamErr != null)
                return teamErr;
        }

        return (decryptedLeadId.Value, decryptedOwnerId.Value, decryptedTeamId);
    }

    public static string ComputePayloadHash(
        Guid leadId,
        Guid ownerUserId,
        Guid? ownerTeamId,
        AssignLeadOwnerCommand request
    )
    {
        var raw = string.Join(
            "|",
            leadId.ToString("N"),
            ownerUserId.ToString("N"),
            ownerTeamId?.ToString("N") ?? string.Empty,
            request.AssignmentReason?.Trim() ?? string.Empty
        );

        return CrmIdempotencyHelper.ComputeSha256(raw);
    }
}
