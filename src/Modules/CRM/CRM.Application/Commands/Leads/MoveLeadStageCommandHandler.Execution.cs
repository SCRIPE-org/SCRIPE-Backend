using Core.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Domain.Entities;
using CRM.Domain.Enums;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Dynamic inputs, workflow evaluation, and deal conversion execution helpers for <see cref="MoveLeadStageCommandHandler"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
{
    private async Task<Error?> ApplyDynamicInputsAndVerifyPartiesAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(request.AccountId))
        {
            var decAcc = _idEncryption.TryDecrypt(request.AccountId);
            Guid? accGuid = (decAcc.HasValue && decAcc.Value != Guid.Empty)
                ? decAcc.Value
                : (Guid.TryParse(request.AccountId, out var gAcc) ? gAcc : null);

            if (accGuid.HasValue)
            {
                if (_accountPartyRefRepository != null)
                {
                    var accountRef = await _accountPartyRefRepository.GetByIdAsync(accGuid.Value, ct);
                    if (accountRef is null || accountRef.TenantId != tenantId)
                    {
                        return Error.Validation("CRM_ACCOUNT_INVALID", "The specified account was not found in the current tenant.");
                    }
                    if (!lead.VerifiedPartyId.HasValue && accountRef.PartyId != Guid.Empty)
                    {
                        lead.VerifiedPartyId = accountRef.PartyId;
                    }
                }
                lead.AccountId = accGuid.Value;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PartyId))
        {
            var decParty = _idEncryption.TryDecrypt(request.PartyId);
            Guid? partyGuid = (decParty.HasValue && decParty.Value != Guid.Empty)
                ? decParty.Value
                : (Guid.TryParse(request.PartyId, out var gParty) ? gParty : null);

            if (partyGuid.HasValue)
            {
                if (_partyReadService != null)
                {
                    var partySummary = await _partyReadService.GetPartySummaryAsync(partyGuid.Value, ct);
                    if (partySummary is null)
                    {
                        return Error.Validation("CRM_PARTY_INVALID", "The specified party was not found in the current tenant.");
                    }
                }
                lead.VerifiedPartyId = partyGuid.Value;
            }
        }

        if (request.EstimatedValue is >= 0) lead.EstimatedValue = request.EstimatedValue.Value;
        if (!string.IsNullOrWhiteSpace(request.Currency)) lead.Currency = request.Currency.Trim();
        if (!string.IsNullOrWhiteSpace(request.Reason)) lead.Notes = request.Reason.Trim();
        if (!string.IsNullOrWhiteSpace(request.QualificationNotes)) lead.QualificationNotes = request.QualificationNotes.Trim();
        if (!string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
        {
            lead.DisqualificationReasonCode = request.DisqualificationReasonCode.Trim();
            lead.DisqualificationReason = request.Reason?.Trim() ?? request.DisqualificationReasonCode.Trim();
        }

        return null;
    }

    private Result<bool> EvaluateLeadWorkflowTransition(
        CrmLead lead,
        CrmPipeline? pipeline,
        List<CrmPipelineStage> stages,
        string currentStageKey,
        CrmPipelineStage? targetStage,
        MoveLeadStageCommand request,
        string? effectiveReason
    )
    {
        var triggersDealConversion = targetStage?.TriggerDealConversion ?? false;

        if (pipeline is null || targetStage is null || !WorkflowPipelineMapper.HasConfiguredTransitions(pipeline))
        {
            return triggersDealConversion;
        }

        var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
        var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var perm in referencedPerms)
        {
            if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                grantedPerms.Add(perm);
        }

        var hasVerifiedParty = lead.VerifiedPartyId.HasValue
            || lead.OrganizationPartyId.HasValue
            || lead.PersonPartyId.HasValue
            || lead.AccountId.HasValue;

        var recordFields = BuildLeadRecordFields(lead, request.CustomFields);

        var userRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (_currentUser.Roles != null)
        {
            foreach (var r in _currentUser.Roles)
            {
                if (!string.IsNullOrWhiteSpace(r)) userRoles.Add(r.Trim());
            }
        }

        var visitedStageKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { currentStageKey };
        if (recordFields.TryGetValue("visitedStageKeys", out var rawVisited) && !string.IsNullOrWhiteSpace(rawVisited))
        {
            foreach (var k in rawVisited.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                visitedStageKeys.Add(k);
        }

        var hasManagerApproval = _currentUser.IsSystemProtectedAdmin
            || _currentUser.HasPermission("crm.opportunities.stage.override")
            || _currentUser.HasPermission("crm.leads.approve");

        var lastActorUserId = lead.ModifiedBy ?? lead.QualifiedByUserId;

        var evalContext = new WorkflowEvaluationContext(
            CurrentStageKey: currentStageKey,
            TargetStageKey: targetStage.StageKey,
            ActorUserId: _currentUser.Id,
            LastTransitionActorUserId: lastActorUserId,
            UserPermissions: grantedPerms,
            UserRoles: userRoles,
            VisitedStageKeys: visitedStageKeys,
            HasVerifiedParty: hasVerifiedParty,
            EstimatedAmount: lead.EstimatedValue,
            AllActivitiesCompleted: true,
            HasManagerApproval: hasManagerApproval,
            HasActiveQuote: false,
            Reason: effectiveReason,
            AuditNote: request.AuditNote ?? effectiveReason,
            RecordFields: recordFields,
            RecordOwnerUserId: lead.OwnerUserId,
            RecordCreatorUserId: lead.CreatedBy,
            ApprovedByRoles: userRoles,
            ValidateInputProvided: true,
            TransitionId: request.TransitionId
        );

        var evalResult = _workflowEngine.EvaluateTransition(spec, evalContext);
        if (!evalResult.IsAllowed)
        {
            var code = evalResult.ErrorCode ?? "CRM_WORKFLOW_TRANSITION_NOT_ALLOWED";
            var msg = evalResult.ErrorMessage ?? "Lead workflow transition is not allowed.";
            if (code is "CRM_WORKFLOW_TRANSITION_LOCKED" or "CRM_STAGE_OVERRIDE_FORBIDDEN" or "CRM_TRANSITION_API_ONLY" or "CRM_SEPARATION_OF_DUTIES")
            {
                return Error.Forbidden(code, msg);
            }
            return Error.Validation(code, msg);
        }

        triggersDealConversion = evalResult.TriggersDealConversion || (targetStage?.TriggerDealConversion ?? false);
        return triggersDealConversion;
    }

    private async Task<Error?> ExecuteAtomicDealConversionAsync(
        CrmLead lead,
        MoveLeadStageCommand request,
        Guid tenantId,
        CancellationToken ct
    )
    {
        if (_opportunityRepository == null) return null;

        CrmPipeline? dealPipeline = null;
        if (!string.IsNullOrWhiteSpace(request.TargetDealPipelineId))
        {
            var decPipe = _idEncryption.TryDecrypt(request.TargetDealPipelineId)
                ?? (Guid.TryParse(request.TargetDealPipelineId, out var gp) ? gp : null);
            if (decPipe.HasValue)
            {
                dealPipeline = await _pipelineRepository.GetByIdWithStagesAsync(decPipe.Value, ct);
                if (dealPipeline is null || dealPipeline.TenantId != tenantId)
                {
                    return Error.Validation("CRM_PIPELINE_INVALID", "Target deal pipeline does not belong to the current tenant.");
                }
            }
            else
            {
                return Error.Validation("CRM_PIPELINE_INVALID", "Target deal pipeline does not belong to the current tenant.");
            }
        }

        dealPipeline ??= await _pipelineRepository.EnsureDefaultPipelineAsync(ct);
        var firstDealStage = dealPipeline?.Stages.OrderBy(s => s.SortOrder).FirstOrDefault();
        var dealTitle = !string.IsNullOrWhiteSpace(request.ConvertDealTitle)
            ? request.ConvertDealTitle.Trim()
            : (!string.IsNullOrWhiteSpace(lead.Title)
                ? $"{lead.Title} - Deal"
                : (!string.IsNullOrWhiteSpace(lead.ContactName)
                    ? $"{lead.ContactName} - Deal"
                    : "Lead Conversion Deal"));

        var callerUserId = _currentUser.Id ?? Guid.Empty;
        var opp = new CrmOpportunity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Title = dealTitle,
            PipelineId = dealPipeline?.Id ?? Guid.Empty,
            StageId = firstDealStage?.Id ?? Guid.Empty,
            StageKey = firstDealStage?.StageKey ?? "default.discovery",
            StageLabelEnSnapshot = firstDealStage?.LabelEn ?? "Discovery",
            StageLabelArSnapshot = firstDealStage?.LabelAr ?? "الاستكشاف",
            PipelineVersionSnapshot = dealPipeline?.Version > 0 ? dealPipeline.Version : 1,
            Status = OpportunityStatus.Open,
            EstimatedAmount = request.EstimatedValue ?? lead.EstimatedValue ?? 0m,
            CurrencyCode = !string.IsNullOrWhiteSpace(request.Currency) ? request.Currency.Trim() : (lead.Currency ?? "SAR"),
            PartyId = lead.VerifiedPartyId ?? lead.OrganizationPartyId ?? lead.PersonPartyId,
            AccountId = lead.AccountId,
            OwnerUserId = lead.OwnerUserId ?? callerUserId,
            CreatedBy = callerUserId,
            CreatedAt = DateTime.UtcNow,
        };

        await _opportunityRepository.AddAsync(opp, ct);

        var history = new CrmOpportunityStageHistory
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            OpportunityId = opp.Id,
            PipelineId = dealPipeline?.Id ?? Guid.Empty,
            PipelineVersion = dealPipeline?.Version > 0 ? dealPipeline.Version : 1,
            FromStageKey = null,
            ToStageKey = opp.StageKey,
            FromStageLabelEnSnapshot = null,
            FromStageLabelArSnapshot = null,
            ToStageLabelEnSnapshot = opp.StageLabelEnSnapshot,
            ToStageLabelArSnapshot = opp.StageLabelArSnapshot,
            FromStatus = OpportunityStatus.Open,
            ToStatus = OpportunityStatus.Open,
            TransitionKind = OpportunityStageTransitionKind.Created,
            UsedStageOverride = false,
            ActorUserId = callerUserId,
            OccurredAtUtc = DateTime.UtcNow,
        };
        _opportunityRepository.AddStageHistory(history);

        if (!lead.IsTerminal)
        {
            lead.Convert(opp.Id, lead.AccountId, lead.ConvertedContactId);
        }
        else
        {
            lead.ConvertedOpportunityId = opp.Id;
        }

        return null;
    }
}
