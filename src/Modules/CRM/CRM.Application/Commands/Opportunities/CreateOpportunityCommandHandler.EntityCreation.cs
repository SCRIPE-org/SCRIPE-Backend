using CRM.Application.DTOs.Opportunities;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Opportunities;

/// <summary>
/// Entity construction and reference resolution helpers for <see cref="CreateOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class CreateOpportunityCommandHandler
{
    private async Task<(Guid? PartyId, Guid? AccountId, Guid? LeadId, Guid OwnerUserId, Guid? OwnerTeamId)> ResolveOpportunityReferencesAsync(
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
            if (decryptedParty.HasValue && decryptedParty.Value != Guid.Empty)
            {
                partyId = decryptedParty.Value;
            }
        }

        Guid? accountId = null;
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decryptedAcc = _idEncryption.TryDecrypt(request.AccountId);
            if (decryptedAcc.HasValue && decryptedAcc.Value != Guid.Empty)
            {
                accountId = decryptedAcc.Value;
                var accountRef = await _accountPartyRefRepository.GetByIdAsync(accountId.Value, ct);
                if (
                    accountRef != null
                    && accountRef.TenantId == tenantId
                    && !partyId.HasValue
                )
                {
                    partyId = accountRef.PartyId;
                }
            }
        }

        Guid? leadId = null;
        if (!string.IsNullOrWhiteSpace(request.LeadId))
        {
            var decryptedLead = _idEncryption.TryDecrypt(request.LeadId);
            if (decryptedLead.HasValue && decryptedLead.Value != Guid.Empty)
            {
                leadId = decryptedLead.Value;
            }
        }

        var ownerUserId = callerUserId;
        if (!string.IsNullOrWhiteSpace(request.OwnerUserId))
        {
            var decryptedOwner = _idEncryption.TryDecrypt(request.OwnerUserId);
            if (decryptedOwner.HasValue && decryptedOwner.Value != Guid.Empty)
            {
                ownerUserId = decryptedOwner.Value;
            }
        }

        Guid? ownerTeamId = null;
        if (!string.IsNullOrWhiteSpace(request.OwnerTeamId))
        {
            var decryptedTeam = _idEncryption.TryDecrypt(request.OwnerTeamId);
            if (decryptedTeam.HasValue && decryptedTeam.Value != Guid.Empty)
            {
                ownerTeamId = decryptedTeam.Value;
            }
        }

        return (partyId, accountId, leadId, ownerUserId, ownerTeamId);
    }

    private static (CrmOpportunity Opportunity, CrmOpportunityStageHistory History) BuildOpportunityAndHistory(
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
            CurrencyCode = request.CurrencyCode.Trim().ToUpperInvariant(),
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
