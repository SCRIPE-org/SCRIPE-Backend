using CRM.Application.DTOs.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Opportunity instantiation and conversion persistence helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task<CrmOpportunity> CreateAndPersistConvertedOpportunityAsync(
        CrmLead lead,
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        ConvertLeadToOpportunityCommand request,
        Guid tenantId,
        Guid callerUserId,
        CancellationToken ct
    )
    {
        var partyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId;
        var opportunityId = Guid.NewGuid();

        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId,
            Title = request.OpportunityTitle.Trim(),
            LeadId = lead.Id,
            AccountId = lead.AccountId,
            PartyId = partyId,
            PipelineId = pipeline.Id,
            StageId = stage.Id,
            StageKey = stage.StageKey,
            StageLabelEnSnapshot = stage.LabelEn,
            StageLabelArSnapshot = stage.LabelAr,
            PipelineVersionSnapshot = 1,
            OwnerUserId = lead.OwnerUserId ?? callerUserId,
            OwnerTeamId = lead.OwnerTeamId,
            DealKind = request.DealKind,
            EstimatedAmount = request.EstimatedAmount,
            CurrencyCode = string.IsNullOrWhiteSpace(request.CurrencyCode)
                ? "SAR"
                : request.CurrencyCode.Trim().ToUpperInvariant(),
            TargetCloseDate = request.TargetCloseDate,
            Status = OpportunityStatus.Open,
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

        if (partyId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                partyId.Value,
                "OpportunityPartyLink",
                ct
            );

            if (!hasOppCorrelation)
            {
                var oppCorrelation = new CrmPartyOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunity.Id,
                    PartyId = partyId.Value,
                    CorrelationKind = "OpportunityPartyLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        lead.Convert(opportunityId, lead.AccountId, lead.ConvertedContactId);
        await CRM.Application.Common.CrmLeadPipelineStageSyncHelper.TrySynchronizeFromPipelineAsync(
            lead,
            _pipelineRepository,
            ct
        );

        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);

        if (lead.PersonPartyId.HasValue && lead.PersonPartyId.Value != Guid.Empty)
        {
            opportunity.PrimaryContactRole = "DecisionMaker";
            var primaryRole = new CrmDealContactRole
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opportunityId,
                ContactPartyId = lead.PersonPartyId.Value,
                StakeholderRole = "DecisionMaker",
                IsPrimary = true,
                Notes = "Auto-linked from lead conversion.",
            };
            await _opportunityRepository.AddContactRoleAsync(primaryRole, ct);
        }

        return opportunity;
    }
}
