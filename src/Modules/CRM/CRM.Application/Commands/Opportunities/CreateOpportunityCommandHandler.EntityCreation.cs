using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Entity construction and reference resolution helpers for <see cref="CreateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class CreateOpportunityCommandHandler
{
    private async Task<Core.Application.Common.Result<(
        Guid? PartyId,
        Guid? AccountId,
        Guid? LeadId,
        Guid OwnerUserId,
        Guid? OwnerTeamId
    )>> ResolveOpportunityReferencesAsync(
        CreateOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        Guid? partyId = null;
        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decryptedParty = _idEncryption.TryDecrypt(request.PartyId);
            if (!decryptedParty.HasValue || decryptedParty.Value == Guid.Empty)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_PARTY_ID",
                    "The specified party ID is invalid."
                );
            }

            if (_referenceGuard != null)
            {
                var verifiedParty = await _referenceGuard.VerifyPartyAsync(
                    tenantId,
                    decryptedParty.Value,
                    ct
                );
                if (verifiedParty.IsFailure)
                {
                    return verifiedParty.Error;
                }
                partyId = verifiedParty.Value;
            }
            else
            {
                partyId = decryptedParty.Value;
            }
        }

        Guid? accountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (!decryptedAcc.HasValue || decryptedAcc.Value == Guid.Empty)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The specified account ID is invalid."
                );
            }

            var accountRef = await _accountPartyRefRepository.GetByIdAsync(decryptedAcc.Value, ct);
            if (accountRef == null || accountRef.IsDeleted || accountRef.TenantId != tenantId)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_ACCOUNT_ID",
                    "The specified customer account was not found in the active workspace."
                );
            }

            accountId = accountRef.Id;
            if (!partyId.HasValue && accountRef.PartyId != Guid.Empty)
            {
                partyId = accountRef.PartyId;
            }
        }

        Guid? leadId = null;
        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decryptedLead = _idEncryption.TryDecrypt(request.LeadId);
            if (!decryptedLead.HasValue || decryptedLead.Value == Guid.Empty)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_LEAD_ID",
                    "The specified lead ID is invalid."
                );
            }

            if (_referenceGuard != null)
            {
                var leadErr = await _referenceGuard.VerifyLeadAsync(
                    tenantId,
                    decryptedLead.Value,
                    ct
                );
                if (leadErr != null)
                {
                    return leadErr;
                }
            }
            leadId = decryptedLead.Value;
        }

        var ownerUserId = callerUserId;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (!decryptedOwner.HasValue || decryptedOwner.Value == Guid.Empty)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_USER_ID",
                    "The specified owner user ID is invalid."
                );
            }

            if (
                decryptedOwner.Value != callerUserId
                && !_currentUser.IsSystemProtectedAdmin
                && !_currentUser.HasPermission("crm.records.assign")
            )
            {
                return Core.Application.Common.Error.Forbidden(
                    "CRM_FORBIDDEN",
                    "Assigning a new opportunity to another owner requires permission: crm.records.assign."
                );
            }

            if (_referenceGuard != null)
            {
                var ownerErr = await _referenceGuard.VerifyActiveUserAsync(
                    tenantId,
                    decryptedOwner.Value,
                    ct
                );
                if (ownerErr != null)
                {
                    return ownerErr;
                }
            }
            ownerUserId = decryptedOwner.Value;
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (!decryptedTeam.HasValue || decryptedTeam.Value == Guid.Empty)
            {
                return Core.Application.Common.Error.Validation(
                    "CRM_INVALID_TEAM_ID",
                    "The specified owner team ID is invalid."
                );
            }

            if (_referenceGuard != null)
            {
                var teamErr = await _referenceGuard.VerifyActiveTeamAsync(
                    tenantId,
                    decryptedTeam.Value,
                    ct
                );
                if (teamErr != null)
                {
                    return teamErr;
                }
            }
            ownerTeamId = decryptedTeam.Value;
        }
        else if (_teamMembershipReader != null)
        {
            var memberTeams = await _teamMembershipReader.GetMemberTeamIdsAsync(
                tenantId,
                ownerUserId,
                ct
            );
            var primaryTeamId = memberTeams.FirstOrDefault();
            if (primaryTeamId != Guid.Empty)
            {
                ownerTeamId = primaryTeamId;
            }
        }

        return (partyId, accountId, leadId, ownerUserId, ownerTeamId);
    }

    private static (
        CrmOpportunity Opportunity,
        CrmOpportunityStageHistory History
    ) BuildOpportunityAndHistory(
        CreateOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        Guid? partyId,
        Guid? accountId,
        Guid? leadId,
        Guid ownerUserId,
        Guid? ownerTeamId
    )
    {
        var opportunityId = Guid.NewGuid();
        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId,
            Title = request.Title.Trim(),
            LeadId = leadId,
            AccountId = accountId,
            PartyId = partyId,
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = 1,
            OwnerUserId = ownerUserId,
            OwnerTeamId = ownerTeamId,
            DealKind = request.DealKind,
            EstimatedAmount = request.EstimatedAmount,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetCloseDate = request.TargetCloseDate,
            Status = OpportunityStatus.Open,
            DirectCreateSource = request.DirectCreateSource?.Trim() ?? "ManualDirect",
            DirectCreateRationale = request.DirectCreateRationale?.Trim(),
            RowVersion = Guid.NewGuid().ToByteArray(),
        };

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opportunityId,
            PipelineId = pipeline.Id,
            PipelineVersion = 1,
            FromStageKey = null,
            ToStageKey = stage.StageKey,
            FromStageLabelEnSnapshot = null,
            FromStageLabelArSnapshot = null,
            ToStageLabelEnSnapshot = stage.LabelEn,
            ToStageLabelArSnapshot = stage.LabelAr,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            UsedStageOverride = false,
            ActorUserId = callerUserId,
            OccurredAtUtc = DateTime.UtcNow,
        };

        return (opportunity, history);
    }
}
