using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Authorization;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Opportunity instantiation and conversion persistence helpers for <see cref="ConvertLeadToOpportunityCommandHandler"/>.
/// </summary>
public sealed partial class ConvertLeadToOpportunityCommandHandler
{
    private async Task<Result<ConvertLeadResultDto>> FinalizeAndPersistConversionAsync(
        ConvertLeadToOpportunityCommand request,
        CrmLead lead,
        CrmPipeline pipeline,
        CrmPipelineStage stage,
        Guid leadId,
        Guid tenantId,
        Guid callerUserId,
        string idempotencyKeyHash,
        string payloadHash,
        bool wasCountedBeforeConversion,
        CancellationToken ct
    )
    {
        if (
            await CrmWriteFlsGuard.EnsureSuppliedFieldsAllowedAsync(
                _restrictedFieldsResolver,
                _currentUser,
                "crm.opportunities",
                ct,
                ("title", !string.IsNullOrWhiteSpace(request.OpportunityTitle)),
                ("opportunityTitle", !string.IsNullOrWhiteSpace(request.OpportunityTitle)),
                (
                    "estimatedAmount",
                    request.IsEstimatedAmountProvided || request.EstimatedAmount != 0m
                ),
                ("currencyCode", request.CurrencyCode is not null),
                ("targetStageKey", request.TargetStageKey is not null),
                ("targetCloseDate", request.TargetCloseDate.HasValue),
                ("expectedCloseDate", request.TargetCloseDate.HasValue),
                ("dealKind", request.DealKind != DealKind.NewBusiness),
                ("directCreateRationale", request.DirectCreateRationale is not null),
                ("rationale", request.DirectCreateRationale is not null)
            ) is
            { } oppFlsErr
        )
        {
            return oppFlsErr;
        }

        if (lead.Status is LeadStatus.New or LeadStatus.Working)
        {
            lead.Qualify(callerUserId, "Qualified upon conversion to opportunity.");
        }

        await AutoProvisionContactsForLeadAsync(lead, ct);

        var effectiveContactId = lead.VerifiedContactId
            ?? lead.OrganizationContactId
            ?? lead.PersonContactId;
        var gateError = ValidateConversionStageGates(pipeline, stage, effectiveContactId, request);
        if (gateError is not null)
        {
            return gateError;
        }

        await EnsureAccountAndPersonContactRefsAsync(lead, tenantId, callerUserId, ct);

        var opportunity = await CreateAndPersistConvertedOpportunityAsync(
            lead,
            pipeline,
            stage,
            request,
            tenantId,
            callerUserId,
            ct
        );

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var oppRestrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.opportunities",
            ct
        );

        var resultLeadDto = CrmLeadDtoMapper.MapToDto(
            lead,
            restrictedFields,
            _idEncryption,
            isReplay: false
        );
        var resultOppDto = CrmOpportunityDtoMapper.MapToDto(
            opportunity,
            oppRestrictedFields,
            _idEncryption,
            isReplay: false
        );
        var responseDto = new ConvertLeadResultDto(resultLeadDto, resultOppDto);

        var receipt = new CrmIdempotencyReceipt
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OperationKey = "crm.leads.convert",
            IdempotencyKeyHash = idempotencyKeyHash,
            PayloadHash = payloadHash,
            TargetEntityId = lead.Id,
            StatusCode = 201,
            ResponsePayloadJson = CrmIdempotencyHelper.SerializeSnapshot(responseDto),
            ExpiresAtUtc = DateTime.UtcNow.AddDays(30),
        };

        _idempotencyStore.AddReceipt(receipt);

        var (savedPrimary, winningReceipt, raceError) =
            await CrmIdempotencyHelper.SaveWithRaceRecoveryAsync(
                _unitOfWork,
                _idempotencyStore,
                tenantId,
                "crm.leads.convert",
                idempotencyKeyHash,
                payloadHash,
                ct
            );

        if (!savedPrimary)
        {
            if (raceError is not null)
                return raceError;

            if (winningReceipt is not null)
                return await BuildReplayResponseAsync(
                    winningReceipt,
                    leadId,
                    tenantId,
                    callerUserId,
                    ct
                );
        }

        if (wasCountedBeforeConversion)
        {
            await CrmLeadQuotaSettlementHelper.SettleAfterCommitAsync(
                _governanceDependencies?.QuotaCounterService,
                _leadRepository,
                tenantId,
                wasCounted: true,
                isNowCounted: false,
                reservation: default,
                outboxEventId: lead.LastQuotaTransitionEventId,
                throwOnFailure: false,
                ct: ct
            );
        }

        return responseDto;
    }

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
        var canonicalContactId = lead.VerifiedContactId ?? lead.OrganizationContactId ?? lead.PersonContactId;
        var opportunityId = Guid.NewGuid();

        var opportunity = new CrmOpportunity
        {
            Id = opportunityId,
            TenantId = tenantId,
            Title = request.OpportunityTitle.Trim(),
            LeadId = lead.Id,
            AccountId = lead.AccountId,
            CanonicalContactId = canonicalContactId,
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

        if (canonicalContactId.HasValue)
        {
            var hasOppCorrelation = await _correlationRepository.ExistsAsync(
                "crm.opportunity",
                opportunity.Id,
                canonicalContactId.Value,
                "OpportunityContactLink",
                ct
            );

            if (!hasOppCorrelation)
            {
                var oppCorrelation = new CrmContactOperationCorrelation
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    CrmEntityType = "crm.opportunity",
                    CrmEntityId = opportunity.Id,
                    CanonicalContactId = canonicalContactId.Value,
                    CorrelationKind = "OpportunityContactLink",
                    CorrelatedAtUtc = DateTime.UtcNow,
                };
                await _correlationRepository.AddAsync(oppCorrelation, ct);
            }
        }

        lead.Convert(opportunityId, lead.AccountId, lead.ConvertedContactId);
        lead.RaiseQuotaTransitionEvent(wasCounted: true, isCounted: false, DateTime.UtcNow);
        await CRM.Application.Common.CrmLeadPipelineStageSyncHelper.TrySynchronizeFromPipelineAsync(
            lead,
            _pipelineRepository,
            ct
        );

        await _opportunityRepository.AddAsync(opportunity, ct);
        _opportunityRepository.AddStageHistory(history);

        if (lead.PersonContactId.HasValue && lead.PersonContactId.Value != Guid.Empty)
        {
            opportunity.PrimaryContactRole = "DecisionMaker";
            var primaryRole = new CrmDealContactRole
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                OpportunityId = opportunityId,
                CanonicalContactId = lead.PersonContactId.Value,
                StakeholderRole = "DecisionMaker",
                IsPrimary = true,
                Notes = "Auto-linked from lead conversion.",
            };
            await _opportunityRepository.AddContactRoleAsync(primaryRole, ct);
        }

        return opportunity;
    }
}
