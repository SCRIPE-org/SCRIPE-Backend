using System.Text.Json;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Crm;
using Core.Application.Common;
using Core.Application.Idempotency;
using CRM.Application.Abstractions;
using CRM.Application.Authorization;
using CRM.Application.Commands.Opportunities;
using CRM.Application.Common;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Workflows;
using CRM.Application.Mapping;
using CRM.Application.Services;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using CRM.Domain.Interfaces;
using FluentValidation;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Handler for <see cref="MoveLeadStageCommand"/> powered by <see cref="IWorkflowEngine"/> and <see cref="CrmLead.MoveWorkflowStage"/>.
/// </summary>
public sealed partial class MoveLeadStageCommandHandler
    : IRequestHandler<MoveLeadStageCommand, Result<CrmLeadDto>>
{
    private readonly ICrmLeadRepository _leadRepository;
    private readonly ICrmOpportunityRepository? _opportunityRepository;
    private readonly ICrmPipelineRepository _pipelineRepository;
    private readonly ICRMUnitOfWork _unitOfWork;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly IWorkflowEngine _workflowEngine;
    private readonly ICrmAccountPartyRefRepository? _accountPartyRefRepository;
    private readonly ICrmPartyReadService? _partyReadService;
    private readonly ICrmRecordVisibilityPolicy? _visibilityPolicy;

    public MoveLeadStageCommandHandler(
        ICrmLeadRepository leadRepository,
        ICrmPipelineRepository pipelineRepository,
        ICRMUnitOfWork unitOfWork,
        ICurrentUser currentUser,
        IIdEncryptionService idEncryption,
        IRestrictedFieldsResolver restrictedFieldsResolver,
        IWorkflowEngine? workflowEngine = null,
        ICrmOpportunityRepository? opportunityRepository = null,
        ICrmAccountPartyRefRepository? accountPartyRefRepository = null,
        ICrmPartyReadService? partyReadService = null,
        ICrmRecordVisibilityPolicy? visibilityPolicy = null
    )
    {
        _leadRepository = leadRepository;
        _pipelineRepository = pipelineRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _idEncryption = idEncryption;
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _workflowEngine = workflowEngine ?? new UniversalWorkflowEngine();
        _opportunityRepository = opportunityRepository;
        _accountPartyRefRepository = accountPartyRefRepository;
        _partyReadService = partyReadService;
        _visibilityPolicy = visibilityPolicy;
    }

    public async Task<Result<CrmLeadDto>> Handle(MoveLeadStageCommand request, CancellationToken ct)
    {
        var tenantId = _currentUser.EffectiveTenantId;
        if (!tenantId.HasValue || tenantId.Value == Guid.Empty)
            return Error.Forbidden(
                "CRM_TENANT_CONTEXT_REQUIRED",
                "A valid tenant context is required."
            );

        if (
            !_currentUser.IsSystemProtectedAdmin
            && !_currentUser.HasPermission("crm.leads.update")
            && !_currentUser.HasPermission("crm.leads.qualify")
            && !_currentUser.HasPermission("crm.leads.convert")
        )
        {
            return Error.Forbidden(
                "CRM_FORBIDDEN",
                "Missing required permission to move lead stages."
            );
        }

        Guid leadGuid;
        var decrypted = _idEncryption.TryDecrypt(request.LeadId);
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            leadGuid = decrypted.Value;
        }
        else if (!Guid.TryParse(request.LeadId, out leadGuid))
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        var lead = await _leadRepository.GetByIdAsync(leadGuid, ct);
        if (lead is null || lead.IsDeleted || lead.TenantId != tenantId.Value)
        {
            return Error.NotFound("NotFound", "Lead was not found.");
        }

        if (_visibilityPolicy is not null && _currentUser.Id.HasValue)
        {
            var canView = await _visibilityPolicy.CanViewRecordAsync(
                lead,
                tenantId.Value,
                _currentUser.Id.Value,
                Array.Empty<Guid>(),
                DateTime.UtcNow,
                CrmGrantEntityType.Lead,
                ct
            );
            if (!canView)
            {
                return Error.NotFound("NotFound", "Lead was not found.");
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ExpectedRowVersion))
        {
            var expectedVersion = request.ExpectedRowVersion.Trim();
            var currentVersion =
                lead.RowVersion != null ? Convert.ToBase64String(lead.RowVersion) : string.Empty;
            if (!string.Equals(expectedVersion, currentVersion, StringComparison.Ordinal))
            {
                return Error.Conflict(
                    "CRM_CONCURRENCY_CONFLICT",
                    "The lead was modified by another operation."
                );
            }
        }

        // Apply dynamic inputs & tenant isolation checks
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
                    if (accountRef is null || accountRef.TenantId != tenantId.Value)
                    {
                        return Error.Validation(
                            "CRM_ACCOUNT_INVALID",
                            "The specified account was not found in the current tenant."
                        );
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
                        return Error.Validation(
                            "CRM_PARTY_INVALID",
                            "The specified party was not found in the current tenant."
                        );
                    }
                }
                lead.VerifiedPartyId = partyGuid.Value;
            }
        }

        if (request.EstimatedValue.HasValue && request.EstimatedValue.Value >= 0)
        {
            lead.EstimatedValue = request.EstimatedValue.Value;
        }

        if (!string.IsNullOrWhiteSpace(request.Currency))
        {
            lead.Currency = request.Currency.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.Reason))
        {
            lead.Notes = request.Reason.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.QualificationNotes))
        {
            lead.QualificationNotes = request.QualificationNotes.Trim();
        }
        if (!string.IsNullOrWhiteSpace(request.DisqualificationReasonCode))
        {
            lead.DisqualificationReasonCode = request.DisqualificationReasonCode.Trim();
            lead.DisqualificationReason =
                request.Reason?.Trim() ?? request.DisqualificationReasonCode.Trim();
        }

        var pipeline = lead.PipelineId.HasValue
            ? await _pipelineRepository.GetByIdWithStagesAsync(lead.PipelineId.Value, ct)
            : null;
        pipeline ??= await _pipelineRepository.GetActivePipelineAsync("lead", ct);
        var stages =
            pipeline?.Stages.OrderBy(s => s.SortOrder).ToList() ?? new List<CrmPipelineStage>();

        var currentStageKey = !string.IsNullOrWhiteSpace(lead.StageKey)
            ? lead.StageKey
            : MapStatusToStageKey(lead.Status);

        var currentStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, currentStageKey, StringComparison.OrdinalIgnoreCase)
        );

        var targetStageKey = request.TargetStageKey.Trim();
        var targetStage = stages.FirstOrDefault(s =>
            string.Equals(s.StageKey, targetStageKey, StringComparison.OrdinalIgnoreCase)
        );

        if (targetStage is null && stages.Count > 0)
        {
            if (string.Equals(targetStageKey, "lead.disqualified", StringComparison.OrdinalIgnoreCase)
                || string.Equals(targetStageKey, "disqualified", StringComparison.OrdinalIgnoreCase))
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".disqualified", StringComparison.OrdinalIgnoreCase)
                );
            }
            else if (string.Equals(targetStageKey, "lead.converted", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(targetStageKey, "converted", StringComparison.OrdinalIgnoreCase))
            {
                targetStage = stages.FirstOrDefault(s =>
                    string.Equals(s.StatusCategory, "done", StringComparison.OrdinalIgnoreCase)
                    || s.StageKey.EndsWith(".converted", StringComparison.OrdinalIgnoreCase)
                );
            }
        }

        if (targetStage is null && stages.Count > 0)
        {
            return Error.Validation(
                "CRM_WORKFLOW_TARGET_NOT_FOUND",
                $"Target stage '{request.TargetStageKey}' does not exist in active Lead workflow."
            );
        }

        // Validate exit gates on currentStage when advancing forward to a non-lost stage
        var isTargetLost = targetStage != null && string.Equals(targetStage.StatusCategory, "lost", StringComparison.OrdinalIgnoreCase);
        if (
            currentStage is not null
            && targetStage is not null
            && !isTargetLost
            && targetStage.SortOrder > currentStage.SortOrder
        )
        {
            var exitErr = ValidateLeadExitGates(lead, currentStage, request.CustomFields);
            if (exitErr is not null)
            {
                return exitErr;
            }
        }

        var triggersDealConversion = targetStage?.TriggerDealConversion ?? false;

        if (
            pipeline is not null
            && targetStage is not null
            && WorkflowPipelineMapper.HasConfiguredTransitions(pipeline)
        )
        {
            var spec = WorkflowPipelineMapper.BuildSpec(pipeline, stages, out var referencedPerms);
            var grantedPerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var perm in referencedPerms)
            {
                if (_currentUser.IsSystemProtectedAdmin || _currentUser.HasPermission(perm))
                {
                    grantedPerms.Add(perm);
                }
            }

            var hasVerifiedParty =
                lead.VerifiedPartyId.HasValue
                || lead.OrganizationPartyId.HasValue
                || lead.PersonPartyId.HasValue
                || lead.AccountId.HasValue;

            var effectiveReason = !string.IsNullOrWhiteSpace(request.Reason)
                ? request.Reason.Trim()
                : request.AuditNote?.Trim();

            var recordFields = BuildLeadRecordFields(lead, request.CustomFields);

            var userRoles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_currentUser.Roles != null)
            {
                foreach (var r in _currentUser.Roles)
                {
                    if (!string.IsNullOrWhiteSpace(r))
                        userRoles.Add(r.Trim());
                }
            }

            var visitedStageKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                currentStageKey,
            };
            if (
                recordFields.TryGetValue("visitedStageKeys", out var rawVisited)
                && !string.IsNullOrWhiteSpace(rawVisited)
            )
            {
                foreach (
                    var k in rawVisited.Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
                    )
                )
                {
                    visitedStageKeys.Add(k);
                }
            }

            var hasManagerApproval =
                _currentUser.IsSystemProtectedAdmin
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
                if (
                    code
                    is "CRM_WORKFLOW_TRANSITION_LOCKED"
                        or "CRM_STAGE_OVERRIDE_FORBIDDEN"
                        or "CRM_TRANSITION_API_ONLY"
                        or "CRM_SEPARATION_OF_DUTIES"
                )
                {
                    return Error.Forbidden(code, msg);
                }
                return Error.Validation(code, msg);
            }

            triggersDealConversion = evalResult.TriggersDealConversion || (targetStage?.TriggerDealConversion ?? false);
        }

        // Atomic Lead-to-Deal Conversion if triggered and not yet converted
        if (triggersDealConversion && !lead.ConvertedOpportunityId.HasValue && _opportunityRepository != null)
        {
            CrmPipeline? dealPipeline = null;
            if (!string.IsNullOrWhiteSpace(request.TargetDealPipelineId))
            {
                var decPipe = _idEncryption.TryDecrypt(request.TargetDealPipelineId)
                    ?? (Guid.TryParse(request.TargetDealPipelineId, out var gp) ? gp : null);
                if (decPipe.HasValue)
                {
                    dealPipeline = await _pipelineRepository.GetByIdWithStagesAsync(decPipe.Value, ct);
                    if (dealPipeline is null || dealPipeline.TenantId != tenantId.Value)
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
                TenantId = tenantId.Value,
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
                TenantId = tenantId.Value,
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
        }

        lead.MoveWorkflowStage(
            stageKey: targetStage?.StageKey ?? request.TargetStageKey.Trim(),
            statusCategory: targetStage?.StatusCategory ?? "in_progress",
            labelEn: targetStage?.LabelEn ?? request.TargetStageKey.Trim(),
            labelAr: targetStage?.LabelAr,
            pipelineId: pipeline?.Id,
            stageId: targetStage?.Id,
            triggersDealConversion: triggersDealConversion
        );

        lead.ModifiedBy = _currentUser.Id;
        lead.ModifiedAt = DateTime.UtcNow;

        await _unitOfWork.SaveChangesAsync(ct);

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            "crm.leads",
            ct
        );
        var dto = CrmLeadDtoMapper.MapToDto(lead, restrictedFields, _idEncryption, isReplay: false);
        return dto with
        {
            TriggerDealConversion = triggersDealConversion,
            ConvertedOpportunityId = lead.ConvertedOpportunityId.HasValue
                ? _idEncryption.Encrypt(lead.ConvertedOpportunityId.Value)
                : null
        };
    }
}
